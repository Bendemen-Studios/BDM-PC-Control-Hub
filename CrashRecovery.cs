using System.Diagnostics;
using System.IO;
using System.Threading;
namespace Bdm;
internal static class CrashRecovery {
 static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Bendemen","BDM-Diagnostics","recovery");
 static string? marker;
 static Process? watcher;
 static int attempts;
 static bool clean;
 internal static void StartSession(){
  var args=Environment.GetCommandLineArgs();
  var i=Array.IndexOf(args,"--recovery-attempt");
  if(i>=0&&i+1<args.Length&&int.TryParse(args[i+1],out var n)) attempts=Math.Clamp(n,0,3);
 }
 internal static void Configure(bool enabled){
  if(clean)return;
  if(!enabled){CancelWatch();return;}
  if(watcher!=null)return;
  try{
   var exe=Environment.ProcessPath;
   if(exe==null||Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))return;
   Directory.CreateDirectory(Root);
   marker=Path.Combine(Root,Guid.NewGuid().ToString("N")+".watch");
   File.WriteAllText(marker,"armed");
   using var current=Process.GetCurrentProcess();
   var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true};
   foreach(var a in new[]{"--watchdog",current.Id.ToString(),current.StartTime.ToUniversalTime().Ticks.ToString(),Path.GetFileName(marker),attempts.ToString()})info.ArgumentList.Add(a);
   watcher=Process.Start(info);
   if(watcher==null)CancelWatch();
  }catch{CancelWatch();}
 }
 static void CancelWatch(){try{if(marker!=null)File.Delete(marker);}catch{} watcher?.Dispose();watcher=null;marker=null;}
 internal static void MarkClean(){clean=true;CancelWatch();}
 internal static bool TryRunWatchdog(string[] args){
  if(args.Length==0||args[0]!="--watchdog")return false;
  try{
   if(args.Length!=5||!int.TryParse(args[1],out var pid)||!long.TryParse(args[2],out var ticks)||!int.TryParse(args[4],out var count)||count<0||count>3||!args[3].EndsWith(".watch",StringComparison.Ordinal)||!Guid.TryParseExact(Path.GetFileNameWithoutExtension(args[3]),"N",out _)||Path.GetFileName(args[3])!=args[3])return true;
   var path=Path.Combine(Root,args[3]);
   using var parent=Process.GetProcessById(pid);
   if(parent.StartTime.ToUniversalTime().Ticks!=ticks||parent.SessionId!=Process.GetCurrentProcess().SessionId||!string.Equals(parent.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))return true;
   while(!parent.WaitForExit(1000)){if(!File.Exists(path))return true;}
   if(!File.Exists(path))return true;
   if(parent.ExitCode==0){File.Delete(path);return true;}
   if(DateTime.UtcNow-new DateTime(ticks,DateTimeKind.Utc)>TimeSpan.FromMinutes(10))count=0;
   if(count>=3){File.Delete(path);return true;}
   Thread.Sleep(5000);
   if(!File.Exists(path))return true;
   File.Delete(path);
   var exe=Environment.ProcessPath;if(exe==null)return true;
   // Do not automatically resume audio or hardware writes after a crash.
   var info=new ProcessStartInfo(exe){UseShellExecute=false};
   info.ArgumentList.Add("--recovery-attempt");info.ArgumentList.Add((count+1).ToString());
   Process.Start(info)?.Dispose();
  }catch{}return true;
 }
}
