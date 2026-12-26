using System;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Threading.Tasks;
namespace Bdm;
public partial class MainWindow {
 static async Task<(double Max,string Report)> ReadNvidiaCooling(){
  var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"nvidia-smi.exe");
  if(!File.Exists(path)) path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"NVIDIA Corporation","NVSMI","nvidia-smi.exe");
  if(!File.Exists(path)) return (double.NegativeInfinity,"NVIDIA sensor utility unavailable.");
  try {
   using var p=new Process{StartInfo=new ProcessStartInfo(path,"--query-gpu=index,temperature.gpu,fan.speed --format=csv,noheader,nounits"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true}};
   if(!p.Start()) return (double.NegativeInfinity,"NVIDIA query failed.");
   var output=p.StandardOutput.ReadToEndAsync(); var errors=p.StandardError.ReadToEndAsync();
   using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(4));
   try {await p.WaitForExitAsync(timeout.Token);} catch(OperationCanceledException){try{p.Kill();}catch{} return (double.NegativeInfinity,"NVIDIA query timed out.");}
   var text=await output; await errors;
   if(p.ExitCode!=0)return (double.NegativeInfinity,"NVIDIA query failed.");
   double max=double.NegativeInfinity;var report=new System.Text.StringBuilder();
   foreach(var line in text.Split('\n',StringSplitOptions.RemoveEmptyEntries)){
    var a=line.Split(',');if(a.Length!=3||!int.TryParse(a[0].Trim(),out int index))continue;
    if(!double.TryParse(a[1].Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out double temp)||!double.IsFinite(temp)||temp<0||temp>150)continue;
    max=Math.Max(max,temp);string fan=double.TryParse(a[2].Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out double f)&&double.IsFinite(f)&&f>=0&&f<=100?$"{f:F0}% (not RPM)":"unavailable";
    report.AppendLine($"NVIDIA GPU {index}: {temp:F1} C; reported fan speed {fan}");
   }
   return (max,report.Length==0?"No usable NVIDIA readings.":report.ToString());
  }catch{return (double.NegativeInfinity,"NVIDIA sensors unavailable.");}
 }
}
