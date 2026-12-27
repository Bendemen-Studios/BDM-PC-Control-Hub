using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
namespace Bdm;
internal static class CoolingWorker {
 static bool CompetingFanControl(){foreach(var p in Process.GetProcesses()){using(p){try{if(new[]{"signalrgb","fancontrol","fan control","msicenter","icue","fanxpert"}.Any(n=>p.ProcessName.Contains(n,StringComparison.OrdinalIgnoreCase)))return true;}catch{}}}return false;}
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
   hw=new CoolingHardware();hw.Open();
   var h=hw.Headers.SingleOrDefault(x=>x.Pwm.Identifier.ToString()==args[1])??throw new InvalidOperationException("Header not found.");
   if(Volatile.Read(ref stop)!=0||Stopwatch.GetElapsedTime(Interlocked.Read(ref heartbeat)).TotalSeconds>=6)throw new InvalidOperationException("Parent unavailable.");
   hw.StartCurve(h);
   while(Volatile.Read(ref stop)==0&&Stopwatch.GetElapsedTime(Interlocked.Read(ref heartbeat)).TotalSeconds<6){
    if(CompetingFanControl())throw new InvalidOperationException("Competing fan control detected.");
    var status=hw.ApplyCurve(curve);output.WriteLine(status);Thread.Sleep(1000);
   }
   code=0;
  }catch(Exception ex){try{output.WriteLine("ERROR: "+ex.Message);}catch{}}
  finally {
   bool changed=hw?.Active!=null;
   try{hw?.Dispose();}
   catch{code=2;}
   try{if(code==2)output.WriteLine("RESTORE FAILED: reboot and check BIOS.");else if(changed)output.WriteLine("STOPPED: BIOS automatic requested.");else if(code==0)output.WriteLine("STOPPED.");}catch{}
  }
  return true;
 }
}
public partial class MainWindow {
 Process? fanWorker;
 readonly DispatcherTimer fanHeartbeat=new(){Interval=TimeSpan.FromSeconds(1.5)};
 async void StartCoolingCurve(object sender,RoutedEventArgs e){
  if(fanWorker!=null||fanHardware is not { } hw||CoolingHeaders.SelectedItem is not CoolingHardware.Header h||hw.Active!=null){CoolingHardwareStatus.Text="Scan and select an idle case fan.";return;}
  try{
   var curve=CoolingCurve.Text;CoolingPolicy.ParseCurve(curve);
   string id=h.Pwm.Identifier.ToString();
   if(System.Windows.MessageBox.Show($"Control {h.Label} using live CPU/GPU temperatures? Case fans only; 70–100%, at least starting duty. Close competing fan software.","Live cooling",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   ShutdownCoolingHardware();
   var exe=Environment.ProcessPath??throw new InvalidOperationException("Executable unavailable.");
   var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true};
   foreach(var a in new[]{"--cooling-live",id,curve})info.ArgumentList.Add(a);
   var worker=Process.Start(info)??throw new InvalidOperationException("Worker failed to start.");
   fanWorker=worker;worker.StandardInput.AutoFlush=true;
   fanHeartbeat.Tick-=SendFanHeartbeat;fanHeartbeat.Tick+=SendFanHeartbeat;fanHeartbeat.Start();
   CoolingHardwareStatus.Text="Starting live cooling…";
   try{
    while(await worker.StandardOutput.ReadLineAsync() is { } line){if(!hardwareClosed){CoolingHardwareStatus.Text=line;CoolingHardwareReadings.Text=line;}}
    await worker.WaitForExitAsync();
    if(!hardwareClosed&&worker.ExitCode!=0)CoolingHardwareStatus.Text+=" · Worker failed; verify BIOS control.";
   }finally{StopFanWorker();fanWorker=null;worker.Dispose();}
  }catch(Exception ex){CoolingHardwareStatus.Text="Live cooling failed: "+ex.Message;}
 }
 void SendFanHeartbeat(object? s,EventArgs e){try{fanWorker?.StandardInput.WriteLine("heartbeat");}catch{StopFanWorker();}}
 void StopFanWorker(){fanHeartbeat.Stop();try{fanWorker?.StandardInput.Close();}catch{}}
}
