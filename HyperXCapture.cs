using System.IO;
using System.Buffers.Binary;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 async void AnalyzeHyperXCapture(object sender,RoutedEventArgs e){
  if(hyperXProbeBusy)return;
  var dialog=new Microsoft.Win32.OpenFileDialog{Filter="USBPcap capture (*.pcapng)|*.pcapng",Multiselect=true};
  if(dialog.ShowDialog()!=true)return;
  hyperXProbeBusy=true;NativeHyperXLightingStatus.Text="Analyzing control reports offline...";
  try{NativeHyperXLightingStatus.Text=await Task.Run(()=>string.Join("\n\n",dialog.FileNames.Select(AnalyzeHyperXFile)));}
  catch(Exception ex){NativeHyperXLightingStatus.Text=ex.Message;}finally{hyperXProbeBusy=false;}
 }
 static string AnalyzeHyperXFile(string path){
  using var stream=File.OpenRead(path);using var reader=new BinaryReader(stream);
  var links=new List<ushort>();var counts=new Dictionary<string,(int Set,int Get)>();
  while(stream.Position<stream.Length){
   uint type=reader.ReadUInt32(),length=reader.ReadUInt32();
   if(length<12||length>16*1024*1024||length%4!=0||length-8>stream.Length-stream.Position)throw new InvalidDataException("Invalid or oversized pcapng block.");
   var b=reader.ReadBytes((int)length-8);if(BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(b.Length-4))!=length)throw new InvalidDataException("Block length mismatch.");
   if(type==0x0a0d0d0a){if(b.Length<16||BinaryPrimitives.ReadUInt32LittleEndian(b)!=0x1a2b3c4d)throw new InvalidDataException("Only little-endian pcapng is supported.");links.Clear();continue;}
   if(type==1){if(b.Length<12)throw new InvalidDataException("Invalid interface block.");links.Add(BinaryPrimitives.ReadUInt16LittleEndian(b));continue;}
   if(type!=6||b.Length<24)continue;
   uint id=BinaryPrimitives.ReadUInt32LittleEndian(b),cap=BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(12));
   if(id>=links.Count||links[(int)id]!=249||cap<28||cap>b.Length-24)continue;
   var q=b.AsSpan(20,(int)cap);int h=BinaryPrimitives.ReadUInt16LittleEndian(q);if(h<28||h>q.Length||q[22]!=2)continue;
   uint dl=BinaryPrimitives.ReadUInt32LittleEndian(q.Slice(23));if(dl>q.Length-h)continue;
   var d=q.Slice(h,(int)dl);bool set=q[21]==0&&d.Length==72&&d[0]==0x21&&d[1]==9&&d[2]==3&&d[3]==3&&d[4]==3&&d[5]==0&&d[6]==64&&d[7]==0&&d[8]==3;
   bool get=q[21]==128&&d.Length==8&&d[0]==0xa1&&d[1]==1&&d[2]==3&&d[3]==3&&d[4]==3&&d[5]==0&&d[6]==64&&d[7]==0;
   if(!set&&!get)continue;
   string key=$"Bus {BinaryPrimitives.ReadUInt16LittleEndian(q.Slice(17))}, address {BinaryPrimitives.ReadUInt16LittleEndian(q.Slice(19))}";
   counts.TryGetValue(key,out var old);counts[key]=(old.Set+(set?1:0),old.Get+(get?1:0));
  }
  return Path.GetFileName(path)+"\n"+(counts.Count==0?"No matching feature requests.":string.Join("\n",counts.Select(x=>$"{x.Key}: {x.Value.Set} SET_FEATURE, {x.Value.Get} GET_FEATURE requests")))+"\nCandidate report ID 3, interface 3, 64 bytes. USB address is not device identity. No payloads retained, no hardware access or replay.";
 }
}
