using System.Management;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Bdm;
public partial class MainWindow {
 static readonly Dictionary<string,string> CompatibilityVendors=new(StringComparer.OrdinalIgnoreCase){
 ["1532"]="Razer",["03F0"]="HP / HyperX candidate",["0951"]="Kingston / HyperX candidate",["1462"]="MSI",["1038"]="SteelSeries",["1B1C"]="Corsair",["046D"]="Logitech",["0B05"]="ASUS",["1458"]="Gigabyte",["1849"]="ASRock",["1E71"]="NZXT",["2516"]="Cooler Master",["1002"]="AMD",["10DE"]="NVIDIA"};
 static string CompatibilityCapability(string id)=>id.ToUpperInvariant() switch {
 "1532:0091"=>"Viper 8KHz: experimental DPI read and polling control; RGB unvalidated",
 "03F0:0591"=>"Alloy Origins: HID diagnostics; RGB and remapping unvalidated",
 "1462:7D14"=>"MSI board: inventory only; no cooling writes",
 "1532:0524" or "1532:0F1B"=>"Seiren Emote: detection only",
 _=>"Detection only; no model-specific hardware control established"};
 bool compatibilityBusy; CompatibilityDevice[] compatibilityDevices=[]; string[] compatibilityConflicts=[]; bool compatibilityReady;
 async void ScanCompatibility(object sender,RoutedEventArgs e){
 if(compatibilityBusy)return;compatibilityBusy=true;compatibilityReady=false;CompatibilitySummary.Text="Scanning…";CompatibilityCards.Children.Clear();CompatibilityReport.Text="";
 try{var result=await Task.Run(()=>{
 var list=new List<CompatibilityDevice>();
 using var q=new ManagementObjectSearcher(new ManagementScope(@"root\cimv2"),new ObjectQuery("SELECT Name,PNPDeviceID,Status,Present FROM Win32_PnPEntity WHERE Present = TRUE"),new System.Management.EnumerationOptions{Timeout=TimeSpan.FromSeconds(15),ReturnImmediately=false});
 using var rows=q.Get();foreach(ManagementObject row in rows){using(row){var raw=row["PNPDeviceID"]?.ToString()??"";var m=Regex.Match(raw,@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})|VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})",RegexOptions.IgnoreCase);if(!m.Success)continue;var vendor=m.Groups[1].Success?m.Groups[1].Value:m.Groups[3].Value;var product=m.Groups[2].Success?m.Groups[2].Value:m.Groups[4].Value;if(!CompatibilityVendors.TryGetValue(vendor,out var brand))continue;var id=vendor+":"+product;list.Add(new(row["Name"]?.ToString()??"Unnamed device",id,brand,CompatibilityCapability(id),row["Status"]?.ToString()??"Unknown"));}}
 return (list.Distinct().OrderBy(x=>x.Vendor).ThenBy(x=>x.Name).ToArray(),VendorProcesses());});
 compatibilityDevices=result.Item1;compatibilityConflicts=result.Item2;compatibilityReady=true;RenderCompatibility();
 CompatibilityReport.Text=$"{compatibilityDevices.Length} distinct inventory entries (not physical device count).\n"+string.Join("\n",compatibilityDevices.Select(x=>$"{x.Vendor} | {x.Name} | {x.Id} | {x.Status}\n{x.Capability}"))+"\n\nPotential competing processes: "+(compatibilityConflicts.Length==0?"None detected":string.Join(", ",compatibilityConflicts))+"\nDetection does not establish exclusive access. No hardware writes performed.";
 }catch(Exception ex){compatibilityReady=false;CompatibilitySummary.Text="Scan failed";CompatibilityReport.Text=ex.Message;}finally{compatibilityBusy=false;}}
 void RenderCompatibility(){
  var models=DeviceInventory.Summarize(compatibilityDevices);
  CompatibilitySummary.Text=models.Length+" device models"+(compatibilityConflicts.Length>0?" · "+compatibilityConflicts.Length+" possible RGB conflicts":"");
  CompatibilityCards.Children.Clear();
  foreach(var model in models){
   var stack=new StackPanel();
   stack.Children.Add(new TextBlock{Text=model.Name,FontSize=15,FontWeight=FontWeights.SemiBold});
   stack.Children.Add(new TextBlock{Text=(model.Healthy?"Detected":"Check status")+" · "+model.Capability,FontSize=12,Foreground=new SolidColorBrush(model.Healthy?Color.FromRgb(170,190,170):Color.FromRgb(255,185,90))});
   CompatibilityCards.Children.Add(new Border{Width=252,MinHeight=68,Margin=new Thickness(0,0,8,8),Padding=new Thickness(12,8,12,8),CornerRadius=new CornerRadius(8),Background=new SolidColorBrush(Color.FromRgb(34,34,41)),Child=stack,ToolTip=model.Id+" · "+model.Entries+" inventory entries"});
  }
 }
 void ExportCompatibility(object sender,RoutedEventArgs e){if(!compatibilityReady){CompatibilitySummary.Text="Scan first.";return;}try{var d=new Microsoft.Win32.SaveFileDialog{Filter="JSON report|*.json",FileName="BDM-compatibility.json"};if(d.ShowDialog()!=true)return;File.WriteAllText(d.FileName,JsonSerializer.Serialize(new{Version="1.0.0-rc.25.0.2",Devices=compatibilityDevices,PotentialConflicts=compatibilityConflicts},new JsonSerializerOptions{WriteIndented=true}));}catch(Exception ex){CompatibilitySummary.Text="Export failed";CompatibilityReport.Text=ex.Message;}}
}
