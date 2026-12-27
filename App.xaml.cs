using System.IO;
using System.Windows;
namespace Bdm;
public partial class App : System.Windows.Application {
 bool sessionStarted;
 protected override void OnStartup(StartupEventArgs e) {
  if (CrashRecovery.TryRunWatchdog(e.Args)) { Shutdown(); return; }
  if (e.Args.Length==0 && AdminLaunch.TryStartElevated()) { Shutdown(); return; }
  CrashRecovery.StartSession();
  sessionStarted=true;
  DispatcherUnhandledException += (_, a) => RecordFailure("UI", a.Exception);
  AppDomain.CurrentDomain.UnhandledException += (_, a) => RecordFailure("Process", a.ExceptionObject as Exception);
  base.OnStartup(e);
  MainWindow = new Bdm.MainWindow();
  MainWindow.Show();
 }
 protected override void OnExit(ExitEventArgs e) { if(sessionStarted) CrashRecovery.MarkClean(); base.OnExit(e); }
 static void RecordFailure(string source, Exception? error) {
  try {
   var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bendemen", "BDM-Diagnostics");
   Directory.CreateDirectory(dir);
   var path = Path.Combine(dir, "crash.log");
   if (File.Exists(path) && new FileInfo(path).Length > 262144) File.Move(path, path + ".previous", true);
   File.AppendAllText(path, $"{DateTimeOffset.UtcNow:O} RC24.0 {source} {error?.GetType().FullName} HResult={error?.HResult}\n");
  } catch { /* Logging must not mask the original failure. */ }
 }
}
