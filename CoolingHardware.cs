using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using LibreHardwareMonitor.Hardware;
namespace Bdm;
internal sealed class CoolingHardware : IDisposable {
 internal sealed record Header(IHardware Hardware,ISensor Rpm,ISensor Pwm) {
  internal bool Gpu=>Hardware.HardwareType.ToString().StartsWith("Gpu",StringComparison.Ordinal);
  internal string Label => $"{(Gpu?"GPU":"Case")} · {Hardware.Name} / {Pwm.Name}";
  public override string ToString()=>Label;
 }
 readonly Mutex ownership=new(false,@"Global\Bendemen.BDM.CoolingHardware");
 bool owns,opened;
 readonly Computer computer=new(){IsMotherboardEnabled=true,IsCpuEnabled=true,IsGpuEnabled=true};
 internal readonly List<Header> Headers=new();
 internal Header? Active {get;private set;}
 long boostStarted;
 readonly Dictionary<Header,float> curveActive=new();
 readonly Dictionary<Header,float> lastDuty=new();
 internal bool HasActive=>Active!=null||curveActive.Count>0;
 internal bool Expired=>Active!=null&&Stopwatch.GetElapsedTime(boostStarted).TotalSeconds>=CoolingPolicy.BoostSeconds;
 internal void Open() {
  try{owns=ownership.WaitOne(0);}catch(AbandonedMutexException){owns=true;}
  if(!owns)throw new InvalidOperationException("Another BDM cooling session is active.");
  opened=true;computer.Open(); Refresh();
  foreach(var board in computer.Hardware.Where(h=>h.HardwareType==HardwareType.Motherboard))
   foreach(var hw in Descendants(board))
    foreach(var pwm in hw.Sensors.Where(s=>s.SensorType==SensorType.Control&&s.Control!=null&&CoolingPolicy.CaseHeader(s.Name))){
     var matches=hw.Sensors.Where(s=>s.SensorType==SensorType.Fan&&string.Equals(s.Name,pwm.Name,StringComparison.OrdinalIgnoreCase)).ToArray();
     if(matches.Length==1)Headers.Add(new Header(hw,matches[0],pwm));
    }
  foreach(var gpu in computer.Hardware.Where(h=>h.HardwareType.ToString().StartsWith("Gpu",StringComparison.Ordinal))){
   var controls=gpu.Sensors.Where(s=>s.SensorType==SensorType.Control&&s.Control!=null&&CoolingPolicy.GpuHeader(s.Name)).ToArray();
   var fans=gpu.Sensors.Where(s=>s.SensorType==SensorType.Fan&&CoolingPolicy.GpuHeader(s.Name)).ToArray();
   foreach(var pwm in controls){
    var matches=fans.Where(s=>string.Equals(s.Name,pwm.Name,StringComparison.OrdinalIgnoreCase)).ToArray();
    if(matches.Length==1)Headers.Add(new Header(gpu,matches[0],pwm));
    else if(controls.Length==1&&fans.Length==1)Headers.Add(new Header(gpu,fans[0],pwm));
   }
  }
 }
 static IEnumerable<IHardware> Descendants(IHardware root){yield return root;foreach(var child in root.SubHardware)foreach(var h in Descendants(child))yield return h;}
 internal void Refresh(){foreach(var root in computer.Hardware)foreach(var hw in Descendants(root))hw.Update();}
 internal string Telemetry(){
  var all=computer.Hardware.SelectMany(Descendants).ToArray();
  var result=new List<string>();
  foreach(var root in computer.Hardware.Where(x=>x.HardwareType!=HardwareType.Motherboard)){
   var temps=Descendants(root).SelectMany(h=>h.Sensors).Where(s=>s.SensorType==SensorType.Temperature&&s.Value is >0 and <150).Select(s=>s.Value!.Value).ToArray();
   if(temps.Length>0)result.Add($"{root.Name}: {temps.Max():F0} °C");
  }
  foreach(var hw in all)
   foreach(var fan in hw.Sensors.Where(s=>s.SensorType==SensorType.Fan))
    result.Add($"{hw.Name} / {fan.Name}: {(fan.Value is float v&&float.IsFinite(v)&&v>=0?$"{v:F0} RPM":"—")}");
  return result.Count==0?"No hardware sensor data.":string.Join(Environment.NewLine,result);
 }
 internal void Boost(Header h){
  if(HasActive)throw new InvalidOperationException("Restore automatic control first.");
  if(!Headers.Contains(h))throw new InvalidOperationException("Scan again.");
  Refresh();var c=h.Pwm.Control!;
  if(!Eligible(h))
   throw new InvalidOperationException("Header not eligible: RPM/PWM missing, external software mode, or 100% unavailable.");
  Active=h;boostStarted=Stopwatch.GetTimestamp();
  try{c.SetSoftware(100);}catch{Restore();throw;}
 }
 internal bool Eligible(Header h){
  var c=h.Pwm.Control!;
  return Headers.Contains(h)&&(h.Gpu?CoolingPolicy.CanGpuBoost(h.Pwm.Name,h.Rpm.Value,h.Pwm.Value,c.MinSoftwareValue,c.MaxSoftwareValue,c.ControlMode!=ControlMode.Default):CoolingPolicy.CanBoost(h.Pwm.Name,h.Rpm.Value,h.Pwm.Value,c.MinSoftwareValue,c.MaxSoftwareValue,c.ControlMode==ControlMode.Software));
 }
 internal void StartCurve(Header h){Refresh();if(HasActive||!Eligible(h))throw new InvalidOperationException("Fan not eligible; missing RPM/PWM or automatic mode.");curveActive.Add(h,h.Pwm.Value!.Value);}
 internal void StartAuto(string scope){
  Refresh();if(HasActive)throw new InvalidOperationException("Restore first.");
  foreach(var h in Headers.Where(h=>CoolingPolicy.MatchesAutoScope(scope,h.Gpu)&&Eligible(h)))curveActive.Add(h,h.Pwm.Value!.Value);
  if(curveActive.Count==0)throw new InvalidOperationException("No eligible running case/GPU fans.");
 }
 float MaxTemp(IHardware root){var temps=Descendants(root).SelectMany(x=>x.Sensors).Where(s=>s.SensorType==SensorType.Temperature&&s.Value is >0 and <150).Select(s=>s.Value!.Value).Where(float.IsFinite).ToArray();if(temps.Length==0)throw new InvalidOperationException("Temperature missing: "+root.Name);return temps.Max();}
 internal string ApplyCurve((int T,int D)[] points){
  if(curveActive.Count==0)throw new InvalidOperationException("No active fans.");Refresh();
  var cpu=computer.Hardware.Where(x=>x.HardwareType==HardwareType.Cpu).ToArray();
  var gpu=computer.Hardware.Where(x=>x.HardwareType.ToString().StartsWith("Gpu",StringComparison.Ordinal)).ToArray();
  var values=new List<(Header H,float Duty,float Temp,float Rpm)>();
  foreach(var pair in curveActive){
   var h=pair.Key;
   if(h.Rpm.Value is not float rpm||!float.IsFinite(rpm)||rpm<=0)throw new InvalidOperationException("Fan RPM unavailable: "+h.Label);
   if(!h.Gpu&&cpu.Length==0)throw new InvalidOperationException("CPU sensor unavailable.");
   float t=h.Gpu?MaxTemp(h.Hardware):cpu.Concat(gpu).Max(MaxTemp);var c=h.Pwm.Control!;
   if(lastDuty.ContainsKey(h)&&c.ControlMode!=ControlMode.Software)throw new InvalidOperationException("Fan control ownership changed: "+h.Label);
   var duty=CoolingPolicy.LiveDuty(points,t,pair.Value,c.MinSoftwareValue);
   if(lastDuty.TryGetValue(h,out float prior))duty=CoolingPolicy.SmoothDuty(duty,prior);
   values.Add((h,duty,t,rpm));
  }
  foreach(var v in values){
   var c=v.H.Pwm.Control!;
   if(!lastDuty.TryGetValue(v.H,out float last)||last!=v.Duty){lastDuty[v.H]=v.Duty;c.SetSoftware(v.Duty);}
   if(c.ControlMode!=ControlMode.Software)throw new InvalidOperationException("Software PWM mode not acknowledged.");
  }
  return string.Join(" | ",values.Select(v=>$"{v.H.Label} · {v.Temp:F0} °C · {v.Duty:F0}% · {v.Rpm:F0} RPM"));
 }
 internal void Restore(){
  var targets=lastDuty.Keys.Concat(Active is { } h?new[]{h}:Array.Empty<Header>()).Distinct().ToArray();
  var errors=new List<string>();
  foreach(var target in targets){try{var c=target.Pwm.Control!;c.SetDefault();if(c.ControlMode!=ControlMode.Default)throw new InvalidOperationException();curveActive.Remove(target);lastDuty.Remove(target);if(Active==target)Active=null;}catch{errors.Add(target.Label);}}
  if(errors.Count>0)throw new InvalidOperationException("Automatic restore failed: "+string.Join(", ",errors));
  curveActive.Clear();
 }
 public void Dispose(){try{Restore();}finally{try{if(opened)computer.Close();}finally{if(owns){ownership.ReleaseMutex();owns=false;}ownership.Dispose();}}}
}
public partial class MainWindow {
 CoolingHardware? fanHardware;
 readonly DispatcherTimer fanTimer=new(){Interval=TimeSpan.FromSeconds(2)};
 void ScanCoolingHardware(object sender,RoutedEventArgs e)=>ScanCoolingHardwareCore(false);
 bool ScanCoolingHardwareCore(bool startup){
  if(fanWorker!=null||fanHardware!=null){CoolingHardwareStatus.Text="Stop the existing scan first.";return false;}
  if(!AdminLaunch.Elevated){CoolingHardwareStatus.Text="Administrator required. Reopen BDM.";return false;}
  if(startup){
   if(CoolingWorker.CompetingFanControl()){CoolingHardwareStatus.Text="Startup scan skipped: competing fan control.";return false;}
  }else if(System.Windows.MessageBox.Show("Close SignalRGB, Fan Control and other fan-control software first. Scan motherboard and GPU sensors?","Cooling",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return false;
  var hw=new CoolingHardware();
  try{hw.Open();fanHardware=hw;CoolingHeaders.ItemsSource=hw.Headers;CoolingHeaders.SelectedIndex=hw.Headers.Count>0?0:-1;CoolingHardwareStatus.Text=hw.Headers.Count>0?$"{hw.Headers.Count} candidate case/GPU fans.": "No controllable case/GPU fans. Check PawnIO, BIOS and fan connection.";fanTimer.Tick-=FanHardwareTick;fanTimer.Tick+=FanHardwareTick;fanTimer.Start();FanHardwareTick(null,EventArgs.Empty);return true;}
  catch(Exception ex){try{hw.Dispose();}catch{}fanHardware=null;CoolingHardwareStatus.Text="Sensor scan failed: "+ex.Message;return false;}
 }
 void FanHardwareTick(object? sender,EventArgs e){
  if(fanHardware is not { } hw)return;
  try{
   if(hw.Expired){hw.Restore();CoolingHardwareStatus.Text="Automatic mode requested.";}
   hw.Refresh();
   if(hw.Active is { } a && !(a.Rpm.Value is >0)){hw.Restore();CoolingHardwareStatus.Text="RPM lost; automatic mode requested.";}
   CoolingHardwareReadings.Text=hw.Telemetry();
  }catch(Exception ex){
   try{hw.Restore();CoolingHardwareStatus.Text="Sensor error; automatic mode requested: "+ex.Message;}
   catch{CoolingHardwareStatus.Text="Restore failed. Reboot and check BIOS fan control.";}
  }
 }
 void BoostCoolingHardware(object sender,RoutedEventArgs e){
  if(fanHardware is not { } hw||CoolingHeaders.SelectedItem is not CoolingHardware.Header h){CoolingHardwareStatus.Text="Scan and select a fan first.";return;}
  if(System.Windows.MessageBox.Show($"Boost {h.Label} to 100% for {CoolingPolicy.BoostSeconds} seconds? Confirm this is a case or GPU fan (not a pump) and no competing controller owns it.","Cooling",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
  try{hw.Boost(h);CoolingHardwareStatus.Text="100% requested · 30 seconds · monitor actual RPM.";}
  catch(Exception ex){CoolingHardwareStatus.Text="Boost failed: "+ex.Message+(hw.Active!=null?" · Restore automatic or reboot.":"");}
 }
 void RestoreCoolingHardware(object sender,RoutedEventArgs e){
  if(fanWorker!=null){StopFanWorker();CoolingHardwareStatus.Text="Restoring BIOS control…";return;}
  try{fanHardware?.Restore();CoolingHardwareStatus.Text="Automatic mode requested for BDM-controlled fans.";}
  catch{CoolingHardwareStatus.Text="Restore failed. Reboot and check BIOS fan control.";}
 }
 void StopCoolingHardware(object sender,RoutedEventArgs e)=>ShutdownCoolingHardware();
 void ShutdownCoolingHardware(){
  StopFanWorker();fanTimer.Stop();var hw=fanHardware;fanHardware=null;CoolingHeaders.ItemsSource=null;CoolingHardwareReadings.Text="";
  try{hw?.Dispose();CoolingHardwareStatus.Text="Scan stopped.";}
  catch{CoolingHardwareStatus.Text="Restore failed. Reboot and check BIOS fan control.";System.Windows.MessageBox.Show(CoolingHardwareStatus.Text,"Cooling",MessageBoxButton.OK,MessageBoxImage.Warning);}
 }
}
