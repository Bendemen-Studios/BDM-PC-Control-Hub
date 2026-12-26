using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 bool resourceSampleBusy;
 void ApplyWorkloadMode(object sender,RoutedEventArgs e) {
  int mode=WorkloadMode.SelectedIndex;
  hardwareTimer.Interval=TimeSpan.FromSeconds(mode==2?30:mode==1?15:3);
  gameTimer.Interval=TimeSpan.FromSeconds(mode==2?10:mode==1?3:2);
  ResourceUsage.Text=$"Hardware refresh: {hardwareTimer.Interval.TotalSeconds}s; game detection: {gameTimer.Interval.TotalSeconds}s. Cooling and audio timing unchanged.";
 }
 async void SampleResourceUsage(object sender,RoutedEventArgs e) {
  if(resourceSampleBusy||hardwareClosed)return;
  resourceSampleBusy=true;
  try {
   using var proc=Process.GetCurrentProcess();
   var start=proc.TotalProcessorTime;var clock=Stopwatch.StartNew();
   await Task.Delay(1000);
   if(hardwareClosed)return;
   proc.Refresh();
   double cpu=100*(proc.TotalProcessorTime-start).TotalSeconds/clock.Elapsed.TotalSeconds/Environment.ProcessorCount;
   ResourceUsage.Text=$"BDM CPU: {Math.Clamp(cpu,0,100):F2}% of logical CPU capacity; working set: {proc.WorkingSet64/1048576.0:F1} MiB; private memory: {proc.PrivateMemorySize64/1048576.0:F1} MiB. One-second sample.";
  }catch(Exception ex){if(!hardwareClosed)ResourceUsage.Text=ex.Message;}
  finally{resourceSampleBusy=false;}
 }
}
