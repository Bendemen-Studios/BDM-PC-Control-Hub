using System.IO;
using System.Windows;
namespace Bdm;
public partial class App : System.Windows.Application {
 bool sessionStarted;
 protected override void OnStartup(StartupEventArgs e) {
  if (!AdminLaunch.Elevated) { MessageBox.Show("BDM requires administrator rights. Launch the installed executable.","BDM"); Shutdown(1); return; }
  if (CoolingWorker.TryRun(e.Args, out var result)) { Shutdown(result); return; }
  if (CrashRecovery.TryRunWatchdog(e.Args)) { Shutdown(); return; }
  try {
   var legacy=System.Diagnostics.Process.GetProcessesByName("BdmAudioMixer");bool active=legacy.Length>0;foreach(var process in legacy)process.Dispose();
   if(active)throw new IOException("Close the previous BDM Audio Mixer (including its system tray) before opening the new hub.");
   SettingsMigration.Transfer(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
  }catch(Exception ex){MessageBox.Show("Settings transfer stopped. Original settings were kept. "+ex.Message,"BDM PC Control Hub");Shutdown(1);return;}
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
   File.AppendAllText(path, $"{DateTimeOffset.UtcNow:O} RC25.0.4 {source} {error?.GetType().FullName} HResult={error?.HResult}\n");
  } catch { /* Logging must not mask the original failure. */ }
 }
}
