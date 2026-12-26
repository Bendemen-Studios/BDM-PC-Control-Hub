using System.IO;
using System.Buffers.Binary;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 bool rgbCompareBusy;
 async void CompareRgbProtocol(object sender,RoutedEventArgs e){
  if(rgbCompareBusy)return;
  var dialog=new Microsoft.Win32.OpenFileDialog{Title="Select baseline capture, then changed-color capture",Filter="USBPcap (*.pcapng)|*.pcapng"};
  if(dialog.ShowDialog()!=true)return; string baseline=dialog.FileName;
  dialog.Title="Select changed-color capture (same USB connection)";if(dialog.ShowDialog()!=true)return;string changed=dialog.FileName;
  rgbCompareBusy=true;RgbProtocolStatus.Text="Comparing offline...";
  try{RgbProtocolStatus.Text=await Task.Run(()=>CompareRgbFiles(baseline,changed));}catch(Exception ex){RgbProtocolStatus.Text=ex.Message;}finally{rgbCompareBusy=false;}
 }
 static Dictionary<string,HashSet<string>> RgbControlReports(string path){
  using var f=File.OpenRead(path);using var r=new BinaryReader(f);var links=new List<ushort>();var result=new Dictionary<string,HashSet<string>>();int total=0,section=0;
  while(f.Position<f.Length){uint type=r.ReadUInt32(),len=r.ReadUInt32();if(len<12||len>16*1024*1024||len%4!=0||len-8>f.Length-f.Position)throw new InvalidDataException("Invalid block length.");var b=r.ReadBytes((int)len-8);if(BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(b.Length-4))!=len)throw new InvalidDataException("Block trailer mismatch.");
   if(type==0x0a0d0d0a){if(b.Length<16||BinaryPrimitives.ReadUInt32LittleEndian(b)!=0x1a2b3c4d)throw new InvalidDataException("Little-endian captures only.");links.Clear();section++;continue;}
   if(type==1){if(b.Length<12)throw new InvalidDataException("Invalid interface.");links.Add(BinaryPrimitives.ReadUInt16LittleEndian(b));continue;}
   if(type!=6||b.Length<24)continue;uint id=BinaryPrimitives.ReadUInt32LittleEndian(b),cap=BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(12));if(id>=links.Count||links[(int)id]!=249||cap<28||cap>b.Length-24)continue;
   var q=b.AsSpan(20,(int)cap);int h=BinaryPrimitives.ReadUInt16LittleEndian(q);if(h<28||h>q.Length||q[22]!=2||q[27]!=0)continue;uint dl=BinaryPrimitives.ReadUInt32LittleEndian(q.Slice(23));if(dl<9||dl>q.Length-h||dl>520)continue;var data=q.Slice(h,(int)dl);if(data[0]!=0x21||data[1]!=9||data[3]!=3||BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(6))!=data.Length-8)continue;
   string key=$"Section {section}, bus {BinaryPrimitives.ReadUInt16LittleEndian(q.Slice(17))}, address {BinaryPrimitives.ReadUInt16LittleEndian(q.Slice(19))}, interface {BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4))}, report {data[2]:X2}, length {data.Length-8}";
   if(!result.TryGetValue(key,out var set)){set=new HashSet<string>();result.Add(key,set);}if(set.Add(Convert.ToHexString(data.Slice(8)))&&++total>50000)throw new InvalidDataException("Too many unique reports; use shorter captures.");
  }return result;
 }
 static string CompareRgbFiles(string baseline,string changed){var a=RgbControlReports(baseline);var b=RgbControlReports(changed);var lines=new List<string>{"Offline SET_FEATURE comparison; USB address is not device identity. No commands sent."};foreach(var key in a.Keys.Union(b.Keys).OrderBy(x=>x)){a.TryGetValue(key,out var old);b.TryGetValue(key,out var next);old??=new();next??=new();var added=next.Except(old).ToArray();var removed=old.Except(next).ToArray();if(added.Length==0&&removed.Length==0)continue;lines.Add($"{key}: {removed.Length} baseline-only, {added.Length} changed-only");if(removed.Length==1&&added.Length==1&&removed[0].Length==added[0].Length){var x=Convert.FromHexString(removed[0]);var y=Convert.FromHexString(added[0]);lines.Add("Changed byte offsets: "+string.Join(", ",Enumerable.Range(0,x.Length).Where(i=>x[i]!=y[i]).Select(i=>$"{i}: {x[i]:X2}->{y[i]:X2}")));}if(lines.Count>200){lines.Add("Output truncated.");break;}}if(lines.Count==1)lines.Add("No differing matching reports found.");return string.Join("\n",lines);}
}
