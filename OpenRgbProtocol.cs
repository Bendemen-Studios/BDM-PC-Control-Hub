using System.Buffers.Binary;
using System.IO;
using System.Text;
namespace Bdm;
internal sealed record OpenRgbZone(string Name,int Count);
internal sealed record OpenRgbMode(int Index,string Name,uint Flags,uint BrightnessMax,uint Brightness,uint ColorMode,byte[] Data){
 internal bool PerLed=>(Flags&32)!=0;
 internal bool AdjustableBrightness=>(Flags&16)!=0;
 internal bool Streamable=>PerLed&&(Flags&512)==0;
}
internal sealed record OpenRgbDevice(uint Id,string Name,string Vendor,string Serial,string Location,int Leds,bool Direct,OpenRgbZone[] Zones){
 internal int ActiveMode {get;init;}=-1;
 internal OpenRgbMode[] Modes {get;init;}=Array.Empty<OpenRgbMode>();
 internal uint[] CurrentColors {get;init;}=Array.Empty<uint>();
 internal OpenRgbMode? StreamingMode=>OpenRgbProtocol.SelectMode(Modes);
 public override string ToString()=> $"{Vendor} {Name} · {Leds} LEDs · {Zones.Length} zones"+(Direct?$" · {StreamingMode?.Name??"per-LED"}":" · detection only");
 internal bool SameDevice(OpenRgbDevice other)=>Id==other.Id&&Name==other.Name&&Vendor==other.Vendor&&Serial==other.Serial&&Location==other.Location&&Leds==other.Leds&&Direct==other.Direct&&Zones.SequenceEqual(other.Zones);
}
internal static class OpenRgbProtocol {
 internal const uint Version=6,Count=0,DeviceData=1,Ack=10,Negotiate=40,ClientName=50,ClientFlags=52,ServerFlags=53,ListChanged=100,UpdateLeds=1050,UpdateZone=1051,UpdateSingle=1052,CustomMode=1100,UpdateMode=1101;
 internal const int MaxPayload=4*1024*1024;
 internal static byte[] UInt(uint value){var bytes=new byte[4];BinaryPrimitives.WriteUInt32LittleEndian(bytes,value);return bytes;}
 internal static byte[] Packet(uint device,uint command,byte[] payload){
  if(payload.Length>MaxPayload)throw new InvalidDataException("SDK payload too large.");
  var bytes=new byte[16+payload.Length];"ORGB"u8.CopyTo(bytes);
  BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4),device);BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8),command);BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12),(uint)payload.Length);payload.CopyTo(bytes,16);return bytes;
 }
 internal static (uint Device,uint Command,byte[] Payload) Read(Stream stream){
  var h=new byte[16];stream.ReadExactly(h);if(!h.AsSpan(0,4).SequenceEqual("ORGB"u8))throw new InvalidDataException("Unexpected SDK server header.");
  uint size=BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(12));if(size>MaxPayload)throw new InvalidDataException("SDK response too large.");
  var payload=new byte[(int)size];stream.ReadExactly(payload);return (BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(4)),BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(8)),payload);
 }
 internal static byte[] ReadReply(Stream stream,uint device,uint command,bool ackOnly,Action listChanged,uint? responseCommand=null){
  bool acked=false;byte[]? result=null;
  for(int i=0;i<128;i++){
   var response=Read(stream);
   if(response.Command==ListChanged){listChanged();continue;}
   if(response.Command==Ack){
    if(response.Payload.Length!=8)throw new InvalidDataException("Invalid SDK acknowledgement.");
    uint acknowledged=BinaryPrimitives.ReadUInt32LittleEndian(response.Payload);uint status=BinaryPrimitives.ReadUInt32LittleEndian(response.Payload.AsSpan(4));
    if(acknowledged!=command||response.Device!=device)continue;
    if(status!=0)throw new InvalidOperationException($"SDK command {command} rejected for device {device} ({status}).");
    acked=true;
   }else if(!ackOnly&&response.Command==(responseCommand??command)&&response.Device==device)result=response.Payload;
   if(acked&&(ackOnly||result!=null))return result??Array.Empty<byte>();
  }
  throw new InvalidDataException("No matching SDK reply.");
 }
 internal static uint[] Ids(byte[] payload){
  if(payload.Length<4)throw new InvalidDataException("Invalid device list.");uint count=BinaryPrimitives.ReadUInt32LittleEndian(payload);
  if(count>128||payload.Length!=4+4*count)throw new InvalidDataException("Invalid SDK 6 device list.");
  var result=new uint[(int)count];for(int i=0;i<result.Length;i++)result[i]=BinaryPrimitives.ReadUInt32LittleEndian(payload.AsSpan(4+4*i));
  if(result.Distinct().Count()!=result.Length)throw new InvalidDataException("Duplicate device IDs.");return result;
 }
 sealed class Reader(byte[] data){
  int offset;
  internal int Remaining=>data.Length-offset;
  internal ReadOnlySpan<byte> Take(int n){if(n<0||n>Remaining)throw new InvalidDataException("Truncated SDK device data.");var b=data.AsSpan(offset,n);offset+=n;return b;}
  internal uint U32()=>BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
  internal int U16()=>BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
  internal int Bounded(int max){int n=U16();if(n>max)throw new InvalidDataException("SDK count exceeds safety limit.");return n;}
  internal string String16(){int n=U16();if(n==0||n>8192)throw new InvalidDataException("Invalid SDK string.");var b=Take(n);if(b[^1]!=0)throw new InvalidDataException("Unterminated SDK string.");return Encoding.UTF8.GetString(b[..^1]);}
  internal void Matrix()=>Take(U16());
  internal OpenRgbMode[] Modes(int count){
   var modes=new OpenRgbMode[count];
   for(int i=0;i<count;i++){
    int start=offset;var name=String16();var fields=Take(44);
    uint flags=BinaryPrimitives.ReadUInt32LittleEndian(fields);
    uint max=BinaryPrimitives.ReadUInt32LittleEndian(fields.Slice(16,4));
    uint brightness=BinaryPrimitives.ReadUInt32LittleEndian(fields.Slice(32,4));
    uint colorMode=BinaryPrimitives.ReadUInt32LittleEndian(fields.Slice(40,4));
    Take(4*Bounded(4096));modes[i]=new(i,name,flags,max,brightness,colorMode,data.AsSpan(start,offset-start).ToArray());
   }
   return modes;
  }
 }
 internal static OpenRgbDevice Describe(uint id,byte[] bytes){
  var r=new Reader(bytes);if(r.U32()!=bytes.Length)throw new InvalidDataException("SDK device size mismatch.");r.U32();
  var name=r.String16();var vendor=r.String16();r.String16();r.String16();var serial=r.String16();var location=r.String16();
  int modes=r.Bounded(512);int active=unchecked((int)r.U32());var modeList=r.Modes(modes);
  var zones=new OpenRgbZone[r.Bounded(256)];
  for(int z=0;z<zones.Length;z++){
   string zn=r.String16();r.Take(12);uint count=r.U32();if(count>4096)throw new InvalidDataException("Zone too large.");r.Matrix();
   int segments=r.Bounded(512);for(int i=0;i<segments;i++){r.String16();r.Take(12);r.Matrix();r.Take(4);}
   r.Take(8);r.Modes(r.Bounded(512));r.String16();zones[z]=new(zn,(int)count);
  }
  int leds=r.Bounded(4096);for(int i=0;i<leds;i++)r.String16();
  int colors=r.Bounded(4096);var currentColors=new uint[colors];for(int i=0;i<colors;i++)currentColors[i]=r.U32();
  int alternate=r.Bounded(4096);for(int i=0;i<alternate;i++)r.String16();r.Take(4);r.String16();
  uint config=r.U32();if(config>MaxPayload)throw new InvalidDataException("Configuration too large.");r.Take((int)config);
  if(r.Remaining!=0)throw new InvalidDataException("Unexpected SDK device data.");
  return new(id,name,vendor,serial,location,leds,SelectMode(modeList)!=null&&leds>0&&colors==leds,zones){ActiveMode=active,Modes=modeList,CurrentColors=currentColors};
 }
 internal static OpenRgbMode? SelectMode(IEnumerable<OpenRgbMode> modes){
  foreach(string name in new[]{"Direct","Custom","Static"}){
   var mode=modes.FirstOrDefault(m=>m.Streamable&&m.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
   if(mode!=null)return mode;
  }
  return null;
 }
 internal static byte[] ModePayload(OpenRgbMode mode){
  if(!mode.Streamable)throw new InvalidOperationException("Mode does not support safe per-LED updates.");
  var data=new byte[8+mode.Data.Length];BinaryPrimitives.WriteUInt32LittleEndian(data,(uint)data.Length);
  BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4),mode.Index);mode.Data.CopyTo(data,8);
  int fields=10+BinaryPrimitives.ReadUInt16LittleEndian(mode.Data);
  if(mode.AdjustableBrightness)BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(fields+32),mode.BrightnessMax);
  BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(fields+40),1);
  return data;
 }
 internal static bool ModeReady(OpenRgbDevice device,OpenRgbMode desired)=>device.ActiveMode==desired.Index&&device.Modes.Any(m=>m.Index==desired.Index&&m.Name==desired.Name&&m.Streamable&&m.ColorMode==1&&(!m.AdjustableBrightness||m.Brightness==m.BrightnessMax));
 internal static bool ColorReadback(OpenRgbDevice device,byte[] payload,int? led){
  int start=led.HasValue?4:6,offset=led??0,count=led.HasValue?1:device.Leds;
  if(offset<0||count<1||offset+count>device.CurrentColors.Length||payload.Length!=start+count*4)return false;
  for(int i=0;i<count;i++)if((device.CurrentColors[offset+i]&0xFFFFFF)!=(BinaryPrimitives.ReadUInt32LittleEndian(payload.AsSpan(start+4*i))&0xFFFFFF))return false;
  return true;
 }
 internal static byte[] Colors(int count,Func<int,string> color,int? zone=null){
  if(count<1||count>4096||zone<0)throw new ArgumentOutOfRangeException(nameof(count));
  int start=zone.HasValue?10:6;var data=new byte[start+4*count];BinaryPrimitives.WriteUInt32LittleEndian(data,(uint)data.Length);
  if(zone.HasValue)BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4),(uint)zone.Value);
  BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(start-2),(ushort)count);
  for(int i=0;i<count;i++){var rgb=LightingColor.Rgb(color(i));for(int c=0;c<3;c++)data[start+4*i+c]=(byte)rgb[c];}
  return data;
 }
 internal static byte[] Single(int index,string color){if(index<0||index>=4096)throw new ArgumentOutOfRangeException(nameof(index));var data=new byte[8];BinaryPrimitives.WriteInt32LittleEndian(data,index);var rgb=LightingColor.Rgb(color);for(int c=0;c<3;c++)data[4+c]=(byte)rgb[c];return data;}
}
