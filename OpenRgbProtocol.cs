using System.Buffers.Binary;
using System.IO;
using System.Text;
namespace Bdm;
internal sealed record OpenRgbZone(string Name,int Count);
internal sealed record OpenRgbDevice(uint Id,string Name,string Vendor,string Serial,string Location,int Leds,bool Direct,OpenRgbZone[] Zones){
 public override string ToString()=> $"{Vendor} {Name} · {Leds} LEDs · {Zones.Length} zones"+(Direct?"":" · detection only");
 internal bool SameDevice(OpenRgbDevice other)=>Id==other.Id&&Name==other.Name&&Vendor==other.Vendor&&Serial==other.Serial&&Location==other.Location&&Leds==other.Leds&&Direct==other.Direct&&Zones.SequenceEqual(other.Zones);
}
internal static class OpenRgbProtocol {
 internal const uint Version=6,Count=0,DeviceData=1,Ack=10,Negotiate=40,ListChanged=100,UpdateLeds=1050,UpdateZone=1051,UpdateSingle=1052,CustomMode=1100;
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
  internal bool Modes(int count){
   bool direct=false;
   for(int i=0;i<count;i++){var name=String16();Take(44);Take(4*Bounded(4096));if(name.Equals("Direct",StringComparison.OrdinalIgnoreCase))direct=true;}
   return direct;
  }
 }
 internal static OpenRgbDevice Describe(uint id,byte[] bytes){
  var r=new Reader(bytes);if(r.U32()!=bytes.Length)throw new InvalidDataException("SDK device size mismatch.");r.U32();
  var name=r.String16();var vendor=r.String16();r.String16();r.String16();var serial=r.String16();var location=r.String16();
  int modes=r.Bounded(512);r.U32();bool direct=r.Modes(modes);
  var zones=new OpenRgbZone[r.Bounded(256)];
  for(int z=0;z<zones.Length;z++){
   string zn=r.String16();r.Take(12);uint count=r.U32();if(count>4096)throw new InvalidDataException("Zone too large.");r.Matrix();
   int segments=r.Bounded(512);for(int i=0;i<segments;i++){r.String16();r.Take(12);r.Matrix();r.Take(4);}
   r.Take(8);r.Modes(r.Bounded(512));r.String16();zones[z]=new(zn,(int)count);
  }
  int leds=r.Bounded(4096);for(int i=0;i<leds;i++)r.String16();
  int colors=r.Bounded(4096);r.Take(4*colors);
  int alternate=r.Bounded(4096);for(int i=0;i<alternate;i++)r.String16();r.Take(4);r.String16();
  uint config=r.U32();if(config>MaxPayload)throw new InvalidDataException("Configuration too large.");r.Take((int)config);
  if(r.Remaining!=0)throw new InvalidDataException("Unexpected SDK device data.");
  return new(id,name,vendor,serial,location,leds,direct&&leds>0&&colors==leds,zones);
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
