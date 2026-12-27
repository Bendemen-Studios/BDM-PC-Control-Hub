using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows;
namespace Bdm;
internal static class AdminLaunch {
 static string Flag => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BDM Audio Mixer","admin-launch.flag");
 internal static bool Elevated {
  get { try { using var identity=WindowsIdentity.GetCurrent(); return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator); } catch { return false; } }
 }
 internal static bool Preferred { get { try {return File.Exists(Flag);}catch{return false;} } }
 internal static void Save(bool enabled) {
  if(enabled){Directory.CreateDirectory(Path.GetDirectoryName(Flag)!);File.WriteAllText(Flag,"1");}
  else File.Delete(Flag);
 }
 internal static bool TryStartElevated() {
  if(!Preferred || Elevated) return false;
  try {
   var exe=Environment.ProcessPath;
   if(exe==null || !Path.GetFileName(exe).Equals("BdmAudioMixer.exe",StringComparison.OrdinalIgnoreCase))return false;
   using var child=Process.Start(new ProcessStartInfo(exe){UseShellExecute=true,Verb="runas",WorkingDirectory=Path.GetDirectoryName(exe)!});
   return child!=null;
  }catch{return false;} // A denied UAC prompt leaves normal operation available.
 }
}
public partial class MainWindow {
 void InitializeAdminLaunch(){
  CoolingAdminDefault.IsChecked=AdminLaunch.Preferred;
  CoolingAdminState.Text=AdminLaunch.Elevated?"Administrator active":"Normal permissions";
 }
 void SaveAdminLaunch(object sender,RoutedEventArgs e){
  if(!ready)return;
  try{AdminLaunch.Save(CoolingAdminDefault.IsChecked==true);CoolingAdminState.Text=(AdminLaunch.Elevated?"Administrator active":"Normal permissions")+" · applies on next manual launch";}
  catch(Exception ex){CoolingAdminState.Text="Could not save preference: "+ex.Message;}
 }
}
