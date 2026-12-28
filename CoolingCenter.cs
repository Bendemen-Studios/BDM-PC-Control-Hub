using System;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
namespace Bdm;
public partial class MainWindow {
 readonly DispatcherTimer coolingTimer = new() { Interval = TimeSpan.FromSeconds(5) };
 bool coolingBusy;
 double coolingLimit = 80;
 int coolingGeneration;
 void CoolingPreset(object sender, RoutedEventArgs e) {
  if(CoolingProfile.SelectedIndex==3){CoolingPreview(sender,e);return;}
  CoolingCurve.Text = CoolingProfile.SelectedIndex switch {0 => "30:20,50:30,70:60,85:100",2 => "30:45,50:65,70:90,80:100",_ => "30:30,50:45,70:75,85:100"};
  CoolingPreview(sender,e);
 }
 void CoolingPreview(object sender,RoutedEventArgs e) {
  try {
   var points = CoolingCurve.Text.Split(',').Select(s=> {var a=s.Split(':'); if(a.Length!=2) throw new FormatException(); return (T:int.Parse(a[0]),D:int.Parse(a[1]));}).ToArray();
   if(points.Length<2 || points.Length>12 || points.Any(x=>x.T<30||x.T>100||x.D<20||x.D>100) || points.Last().D!=100 || points.Last().T>85) throw new FormatException();
   for(int i=1;i<points.Length;i++) if(points[i].T<=points[i-1].T||points[i].D<points[i-1].D) throw new FormatException();
   double t=CoolingTemp.Value,d=points[0].D;
   for(int i=1;i<points.Length;i++) {var a=points[i-1];var b=points[i]; if(t>=b.T){d=b.D;continue;} if(t>a.T)d=a.D+(b.D-a.D)*(t-a.T)/(b.T-a.T);break;}
   CoolingDuty.Value=d; CoolingResult.Text=$"Simulation: {t:F0} C -> {d:F0}% duty. No hardware command sent.";
  } catch {CoolingDuty.Value=0;CoolingResult.Text="Invalid curve. Use increasing temperatures, nondecreasing duty and 100% by 85 C.";}
 }
 void CoolingStart(object sender,RoutedEventArgs e) {
  if(!double.TryParse(CoolingThreshold.Text,out var limit)||!double.IsFinite(limit)||limit<40||limit>95){CoolingStatus.Text="Enter a threshold from 40 to 95 C.";return;}
  coolingGeneration++;coolingLimit=limit;coolingTimer.Tick-=CoolingTick;coolingTimer.Tick+=CoolingTick;coolingTimer.Start();CoolingTick(sender,EventArgs.Empty);
 }
 void CoolingStop(object sender,RoutedEventArgs e){coolingGeneration++;coolingTimer.Stop();CoolingTelemetry.Text="Monitoring stopped; readings cleared.";CoolingStatus.Text="Monitoring stopped.";}
 async void CoolingTick(object? sender,EventArgs e){
  if(coolingBusy||hardwareClosed)return;coolingBusy=true;int generation=coolingGeneration;
  try {
   var values=await Task.Run(()=>{try{using var q=new ManagementObjectSearcher(@"root\wmi","SELECT InstanceName,CurrentTemperature FROM MSAcpi_ThermalZoneTemperature",new System.Management.EnumerationOptions{Timeout=TimeSpan.FromSeconds(2),ReturnImmediately=true});using var rows=q.Get();var list=new System.Collections.Generic.List<string>();double max=double.NegativeInfinity;foreach(ManagementObject r in rows){using(r){if(r["CurrentTemperature"]==null)continue;double t=Convert.ToDouble(r["CurrentTemperature"])/10-273.15;if(!double.IsFinite(t)||t<0||t>150)continue;max=Math.Max(max,t);list.Add($"{r["InstanceName"]}: {t:F1} C");}}return (max: max,Report:string.Join(Environment.NewLine,list));}catch(System.Management.ManagementException){return (max: double.NegativeInfinity,Report:"ACPI provider unavailable");}catch(UnauthorizedAccessException){return (max: double.NegativeInfinity,Report:"ACPI provider unavailable");}});
   if(!hardwareClosed&&coolingTimer.IsEnabled&&generation==coolingGeneration) CoolingStatus.Text=double.IsNegativeInfinity(values.max)?"No usable ACPI thermal zones. CPU/GPU temperatures unknown.":(values.max>=coolingLimit?"WARNING: ACPI zone threshold exceeded. Check vendor monitoring.\n":"ACPI zones (not CPU/GPU readings):\n")+values.Item2;
    var fans=await Task.Run(ReadCoolingInventory);
   var gpu=await ReadNvidiaCooling();
   if(!hardwareClosed&&coolingTimer.IsEnabled&&generation==coolingGeneration){
    CoolingTelemetry.Text=fans+Environment.NewLine+gpu.Report;
    if(gpu.Max>=coolingLimit)CoolingStatus.Text+=$"\nWARNING: NVIDIA GPU temperature {gpu.Max:F1} C exceeds threshold.";
    double source=CoolingSource.SelectedIndex==1?gpu.Max:values.max;
    if(!double.IsNegativeInfinity(source)&&CoolingFollow.IsChecked==true){CoolingTemp.Value=Math.Clamp(source,30,100);CoolingPreview(this,new RoutedEventArgs());}
   }
  }catch{if(!hardwareClosed&&coolingTimer.IsEnabled&&generation==coolingGeneration){CoolingTelemetry.Text="Sensor data unavailable; previous readings cleared.";CoolingStatus.Text="Thermal zones unavailable. Cooling safety cannot be assessed.";}}finally{coolingBusy=false;}
 }
}
