using System;
using System.Linq;
using System.IO;
using System.Management;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
namespace Bdm;
public partial class MainWindow {
 readonly DispatcherTimer hardwareTimer = new() { Interval = TimeSpan.FromSeconds(3) };
 bool hardwareBusy, hardwareClosed;
 static string? hardwareInventoryCache;
 static DateTime hardwareInventoryAt;
 void HardwareStart(object sender, RoutedEventArgs e) {
  hardwareTimer.Tick -= HardwareTick; hardwareTimer.Tick += HardwareTick;
  hardwareTimer.Start(); HardwareTick(sender, EventArgs.Empty);
 }
 void HardwareStop(object sender, RoutedEventArgs e) { hardwareTimer.Stop(); HardwareState.Text = "Monitoring paused."; }
 async void HardwareTick(object? sender, EventArgs e) {
  if(hardwareBusy || hardwareClosed) return;
  hardwareBusy = true;
  try { var report = await Task.Run(ReadHardware); if(!hardwareClosed && hardwareTimer.IsEnabled) { HardwareReport.Text = report; HardwareState.Text = "Updated " + DateTime.Now.ToString("HH:mm:ss"); } }
  catch(Exception ex) { if(!hardwareClosed) HardwareState.Text = ex.Message; }
  finally { hardwareBusy = false; }
 }
 static string ReadHardware() {
  var b = new StringBuilder();
  void Query(string title, string scope, string query, Func<ManagementBaseObject,string> format) {
   b.AppendLine(title);
   try {
    using var search = new ManagementObjectSearcher(new ManagementScope(scope), new ObjectQuery(query), new System.Management.EnumerationOptions { Timeout = TimeSpan.FromSeconds(2), ReturnImmediately = true });
    using var rows = search.Get(); bool any = false;
    foreach(ManagementObject row in rows) { using(row) { b.AppendLine("  " + format(row)); any = true; } }
    if(!any) b.AppendLine("  Not exposed by Windows/provider.");
   } catch(Exception) { b.AppendLine("  Unavailable (provider or permissions)."); }
   b.AppendLine();
  }
  string Val(ManagementBaseObject r,string k) => r[k]?.ToString() ?? "N/A";
  string Gib(object? v) => v == null ? "N/A" : $"{Convert.ToDouble(v)/1073741824:F1} GiB";
  const string cim = @"root\cimv2";
  Query("CPU",cim,"SELECT Name,LoadPercentage,CurrentClockSpeed FROM Win32_Processor",r=>$"{Val(r,"Name")} | load {Val(r,"LoadPercentage")}% | {Val(r,"CurrentClockSpeed")} MHz");
  Query("RAM",cim,"SELECT TotalVisibleMemorySize,FreePhysicalMemory FROM Win32_OperatingSystem",r=>{double total=Convert.ToDouble(r["TotalVisibleMemorySize"]), free=Convert.ToDouble(r["FreePhysicalMemory"]);return $"{(total-free)/1048576:F1} / {total/1048576:F1} GiB used";});
  var dynamicReport=b.ToString(); b.Clear();
  if(hardwareInventoryCache==null || DateTime.UtcNow-hardwareInventoryAt>TimeSpan.FromMinutes(2)) {
  Query("GPU adapters",cim,"SELECT Name,DriverVersion FROM Win32_VideoController",r=>$"{Val(r,"Name")} | driver {Val(r,"DriverVersion")}");
  Query("Motherboard",cim,"SELECT Manufacturer,Product FROM Win32_BaseBoard",r=>$"{Val(r,"Manufacturer")} {Val(r,"Product")}");
  b.AppendLine("Storage (local fixed volumes)");
  foreach(var d in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed)) {try {if(d.IsReady)b.AppendLine($"  {d.Name} {Gib(d.TotalSize-d.AvailableFreeSpace)} used / {Gib(d.TotalSize)}");}catch{}}
  b.AppendLine();
  hardwareInventoryCache=b.ToString();hardwareInventoryAt=DateTime.UtcNow;
  }
  b.Clear();b.Append(dynamicReport);b.Append(hardwareInventoryCache);
  Query("GPU engine utilization (per engine, not total)",cim,"SELECT Name,UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine WHERE UtilizationPercentage > 0",r=>$"{Val(r,"Name")}: {Val(r,"UtilizationPercentage")}%");
  Query("ACPI thermal zones (not necessarily CPU temperature)",@"root\wmi","SELECT InstanceName,CurrentTemperature FROM MSAcpi_ThermalZoneTemperature",r=>$"{Val(r,"InstanceName")}: {(Convert.ToDouble(r["CurrentTemperature"])/10-273.15):F1} C");
  Query("Fans (firmware-reported desired speed, not measured RPM)",cim,"SELECT Name,DesiredSpeed FROM Win32_Fan",r=>$"{Val(r,"Name")}: {Val(r,"DesiredSpeed")}");
  b.AppendLine("Dedicated CPU/GPU temperatures and measured fan/pump RPM require a supported sensor provider. No hardware writes are performed.");
  return b.ToString();
 }
}
