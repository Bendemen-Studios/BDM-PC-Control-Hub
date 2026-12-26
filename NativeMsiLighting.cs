using System.Management;
using System.Windows;
using System.IO;
namespace Bdm;
public partial class MainWindow {
 bool msiProbeBusy;
 string ProbeMsiInventory(){
  var lines=new List<string>{"MSI lighting inventory (read-only)","Motherboard:"};
  using(var q=new ManagementObjectSearcher("SELECT Manufacturer, Product, Version FROM Win32_BaseBoard"))
  using(var rows=q.Get()) foreach(ManagementObject row in rows) using(row) lines.Add($"{row["Manufacturer"]} | {row["Product"]} | {row["Version"]}");
  lines.Add("MSI USB/HID candidates (not confirmed RGB controllers):");
  using(var q=new ManagementObjectSearcher("SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE PNPDeviceID LIKE '%VID_1462%'"))
  using(var rows=q.Get()) foreach(ManagementObject row in rows) using(row) lines.Add($"{row["Name"]} | {row["PNPDeviceID"]}");
  lines.Add(ProbeLightingHid("1462","7d14","MSI MS-7D14 HID candidate"));
  lines.Add("Known competing processes: "+string.Join(", ",VendorProcesses().Where(n=>new[]{"msi","mystic","signalrgb"}.Any(x=>n.Contains(x,StringComparison.OrdinalIgnoreCase)))));
  lines.Add("RGB/ARGB zones, controller protocol and physical color control: unverified. No hardware writes or process termination. Cooling remains untouched.");
  return string.Join("\n",lines);
 }
 async void ProbeNativeMsiLighting(object sender,RoutedEventArgs e){
  if(msiProbeBusy)return;msiProbeBusy=true;NativeMsiLightingStatus.Text="Scanning MSI inventory...";
  try{NativeMsiLightingStatus.Text=await Task.Run(ProbeMsiInventory);}catch(Exception ex){NativeMsiLightingStatus.Text="Scan failed: "+ex.Message;}finally{msiProbeBusy=false;}
 }
 void SaveMsiLightingReport(object sender,RoutedEventArgs e){
  if(msiProbeBusy||string.IsNullOrWhiteSpace(NativeMsiLightingStatus.Text))return;
  try{var d=new Microsoft.Win32.SaveFileDialog{FileName="BDM-MSI-Lighting.txt",Filter="Text report (*.txt)|*.txt"};if(d.ShowDialog()==true)File.WriteAllText(d.FileName,NativeMsiLightingStatus.Text);}catch(Exception ex){NativeMsiLightingStatus.Text=ex.Message;}
 }
}
