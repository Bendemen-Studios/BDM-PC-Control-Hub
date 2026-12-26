using System.IO;
using System.Buffers.Binary;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 async void CompareMsiCaptures(object sender,RoutedEventArgs e){
  if(msiProbeBusy)return;
  var d=new Microsoft.Win32.OpenFileDialog{Title="Select baseline and lighting-change USBPcap captures",Filter="USBPcap (*.pcapng)|*.pcapng",Multiselect=true};
  if(d.ShowDialog()!=true)return;
  msiProbeBusy=true;NativeMsiLightingStatus.Text="Analyzing USB control metadata offline...";
  try{NativeMsiLightingStatus.Text=await Task.Run(()=>string.Join("\n\n",d.FileNames.Select(MsiCaptureSummary)));}
  catch(Exception ex){NativeMsiLightingStatus.Text="Analysis failed: "+ex.Message;}finally{msiProbeBusy=false;}
 }
 static string MsiCaptureSummary(string path){
  using var stream=File.OpenRead(path);using var reader=new BinaryReader(stream);
  var links=new List<ushort>();var counts=new Dictionary<string,long>();int section=0;
  while(stream.Position<stream.Length){
   uint type=reader.ReadUInt32(),length=reader.ReadUInt32();
   if(length<12||length>16*1024*1024||length%4!=0||length-8>stream.Length-stream.Position)throw new InvalidDataException("Invalid pcapng block.");
   var b=reader.ReadBytes((int)length-8);
   if(BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(b.Length-4))!=length)throw new InvalidDataException("Block length mismatch.");
   if(type==0x0a0d0d0a){if(b.Length<16||BinaryPrimitives.ReadUInt32LittleEndian(b)!=0x1a2b3c4d)throw new InvalidDataException("Only little-endian pcapng supported.");links.Clear();section++;continue;}
   if(type==1){if(b.Length<12)throw new InvalidDataException("Invalid interface block.");links.Add(BinaryPrimitives.ReadUInt16LittleEndian(b));continue;}
   if(type!=6||b.Length<24)continue;
   uint id=BinaryPrimitives.ReadUInt32LittleEndian(b),cap=BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(12));
   if(id>=links.Count||links[(int)id]!=249||cap<28||cap>b.Length-24)continue;
   var q=b.AsSpan(20,(int)cap);int h=BinaryPrimitives.ReadUInt16LittleEndian(q);
   if(h<28||h>q.Length||q[22]!=2||q[27]!=0)continue;
   uint dl=BinaryPrimitives.ReadUInt32LittleEndian(q.Slice(23));if(dl<8||dl>q.Length-h)continue;
   var data=q.Slice(h,(int)dl);if((data[0]&0x60)==0)continue;
   string key=$"Section {section}, bus {BinaryPrimitives.ReadUInt16LittleEndian(q.Slice(17))}, address {BinaryPrimitives.ReadUInt16LittleEndian(q.Slice(19))}, request {data[0]:X2}/{data[1]:X2}, value {BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(2)):X4}, index {BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4)):X4}, length {BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(6))}";
   if(!counts.ContainsKey(key)&&counts.Count>=10000)throw new InvalidDataException("Too many distinct control requests; use a shorter capture.");
   counts.TryGetValue(key,out long n);counts[key]=n+1;
  }
  return Path.GetFileName(path)+"\nUnattributed class/vendor control setup metadata; not confirmed MSI. No payloads or keyboard input exported.\n"+string.Join("\n",counts.OrderBy(x=>x.Key).Select(x=>$"{x.Key}: {x.Value}"));
 }
}
