using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
namespace Bdm;
internal static class CoolingWorker {
 internal static bool CompetingFanControl(){foreach(var p in Process.GetProcesses()){using(p){try{if(new[]{"signalrgb","fancontrol","fan control","msicenter","icue","fanxpert","afterburner","precisionx","gpu tweak","gputweak","firestorm","adrenalin","ttrgb","lconnect"}.Any(n=>p.ProcessName.Contains(n,StringComparison.OrdinalIgnoreCase)))return true;}catch{}}}return false;}
 internal static bool TryRun(string[] args,out int code) {
  code=1;if(args.Length==0||args[0]!="--cooling-live")return false;
  if(args.Length!=3||!AdminLaunch.Elevated)return true;
  using var input=new StreamReader(Console.OpenStandardInput());
  using var output=new StreamWriter(Console.OpenStandardOutput()){AutoFlush=true};
  long heartbeat=Stopwatch.GetTimestamp();int stop=0;
  _=Task.Run(async()=>{try{while(await input.ReadLineAsync() is { } line){if(line!="heartbeat")break;Interlocked.Exchange(ref heartbeat,Stopwatch.GetTimestamp());}}catch{}finally{Interlocked.Exchange(ref stop,1);}});
  CoolingHardware? hw=null;
  try {
   var curve=CoolingPolicy.ParseCurve(args[2]);
   if(CompetingFanControl())throw new InvalidOperationException("Competing fan control detected.");
   hw=new CoolingHardware();hw.Open();
   bool automatic=args[1] is "auto" or "auto-gpu" or "auto-case";
   var h=automatic?null:(hw.Headers.SingleOrDefault(x=>x.Pwm.Identifier.ToString()==args[1])??throw new InvalidOperationException("Header not found."));
   if(Volatile.Read(ref stop)!=0||Stopwatch.GetElapsedTime(Interlocked.Read(ref heartbeat)).TotalSeconds>=6)throw new InvalidOperationException("Parent unavailable.");
   if(automatic)hw.StartAuto(args[1]);else hw.StartCurve(h!);
   while(Volatile.Read(ref stop)==0&&Stopwatch.GetElapsedTime(Interlocked.Read(ref heartbeat)).TotalSeconds<6){
    if(CompetingFanControl())throw new InvalidOperationException("Competing fan control detected.");
    var status=hw.ApplyCurve(curve);output.WriteLine(status);Thread.Sleep(1000);
   }
   code=0;
  }catch(Exception ex){try{output.WriteLine("ERROR: "+ex.Message);}catch{}}
  finally {
   bool changed=hw?.HasActive==true;
   try{hw?.Dispose();}
   catch{code=2;}
   try{if(code==2)output.WriteLine("RESTORE FAILED: reboot and check hardware control.");else if(changed)output.WriteLine(code==0?"STOPPED: hardware automatic requested.":"ERROR: control stopped; hardware automatic requested. See previous status.");else if(code==0)output.WriteLine("STOPPED.");}catch{}
  }
  return true;
 }
}
public partial class MainWindow {
 Process? fanWorker;
 readonly DispatcherTimer fanHeartbeat=new(){Interval=TimeSpan.FromSeconds(1.5)};
 async void StartCoolingCurve(object sender,RoutedEventArgs e)=>await StartFanMode(false);
 async void StartAutoCooling(object sender,RoutedEventArgs e)=>await StartFanMode(true);
 async void StartFixedCooling(object sender,RoutedEventArgs e)=>await StartFanMode(false,(int)FixedFanDuty.Value);
 async Task StartFanMode(bool auto,int? fixedDuty=null,bool startupApproved=false){
  if(fanWorker!=null||fanHardware is not { } hw||hw.HasActive||(!auto&&CoolingHeaders.SelectedItem is not CoolingHardware.Header)){CoolingHardwareStatus.Text="Scan fans first; restore active control.";return;}
  try{
   var curve=auto?CoolingPolicy.AutoCurve:fixedDuty is int d?$"30:{d},65:{d},75:100":CoolingCurve.Text;CoolingPolicy.ParseCurve(curve);
   var h=CoolingHeaders.SelectedItem as CoolingHardware.Header;string id=auto?(CoolingAutoScope.SelectedIndex switch{1=>"auto-gpu",2=>"auto-case",_=>"auto"}):h!.Pwm.Identifier.ToString();
   if(startupApproved){if(!auto||fixedDuty.HasValue||!CurrentStartupOptions().CanStartFanControl(false,AdminLaunch.Elevated,CoolingWorker.CompetingFanControl()))throw new InvalidOperationException("Startup fan control not approved or a competing controller is active.");}
   else if(System.Windows.MessageBox.Show((auto?"Control all eligible running case and GPU fans":"Control "+h!.Label)+" using live temperatures? 70–100%, at least starting duty; excludes pumps/CPU fans. Confirm no competing controller owns them.","Live cooling",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   ShutdownCoolingHardware();
   var exe=Environment.ProcessPath??throw new InvalidOperationException("Executable unavailable.");
   var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true};
   foreach(var a in new[]{"--cooling-live",id,curve})info.ArgumentList.Add(a);
   var worker=Process.Start(info)??throw new InvalidOperationException("Worker failed to start.");
   fanWorker=worker;worker.StandardInput.AutoFlush=true;
   fanHeartbeat.Tick-=SendFanHeartbeat;fanHeartbeat.Tick+=SendFanHeartbeat;fanHeartbeat.Start();
   CoolingHardwareStatus.Text="Starting live cooling…";
   try{
    string? lastError=null;
    while(await worker.StandardOutput.ReadLineAsync() is { } line){if(!hardwareClosed){if(line.StartsWith("ERROR:")&&lastError==null)lastError=line;CoolingHardwareStatus.Text=line;if(lastError!=null)CoolingHardwareReadings.Text=lastError;else CoolingHardwareReadings.Text=line;}}
    await worker.WaitForExitAsync();
    if(!hardwareClosed&&worker.ExitCode!=0)CoolingHardwareStatus.Text+=" · Worker failed; verify BIOS control.";
   }finally{StopFanWorker();fanWorker=null;worker.Dispose();}
  }catch(Exception ex){CoolingHardwareStatus.Text="Live cooling failed: "+ex.Message;}
 }
 void SendFanHeartbeat(object? s,EventArgs e){try{fanWorker?.StandardInput.WriteLine("heartbeat");}catch{StopFanWorker();}}
 void StopFanWorker(){fanHeartbeat.Stop();try{fanWorker?.StandardInput.Close();}catch{}}
}
