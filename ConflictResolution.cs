using System.Diagnostics;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 // Only explicitly approved interactive processes; never services or process trees.
 readonly HashSet<string> approvedRgbApps=new(StringComparer.OrdinalIgnoreCase);
 bool resolvingConflict;
 readonly HashSet<int> attemptedConflictPids=new();
 void ApproveConflictApps(object sender,RoutedEventArgs e){
  approvedRgbApps.Clear(); attemptedConflictPids.Clear();
  var allowed=new[]{"SignalRgb","Razer Synapse","RazerSynapse","RazerAppEngine","NGenuity","HyperX NGENUITY","HyperXNGENUITY"}; // Interactive windows only; never MSI cooling or background services.
  var requested=ConflictApps.Text.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
  if(requested.Length==0||requested.Any(n=>!allowed.Contains(n,StringComparer.OrdinalIgnoreCase))){ConflictStatus.Text="Only explicitly listed interactive SignalRGB, Synapse and NGENUITY processes are supported. MSI and background services are excluded.";return;}
  if(System.Windows.MessageBox.Show("Allow BDM to request graceful closure of the requested RGB applications during a conflict this session? Unsaved settings may be lost.","BDM priority",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  foreach(var n in requested)approvedRgbApps.Add(n);
  ConflictStatus.Text="Session approval active. No forced termination or service changes.";
 }
 async Task<bool> ResolveRgbConflict(){
  if(resolvingConflict||ConflictAuto.IsChecked!=true||approvedRgbApps.Count==0||liveRgbClosing)return false;
  resolvingConflict=true;
  try{
   bool closed=false; using var self=Process.GetCurrentProcess();
   foreach(var name in approvedRgbApps.ToArray())foreach(var p in Process.GetProcessesByName(name)){using(p){
    if(p.SessionId!=self.SessionId||p.Id==self.Id||p.MainWindowHandle==IntPtr.Zero)continue;
    if(!attemptedConflictPids.Add(p.Id))continue;
    if(!p.CloseMainWindow())continue;
    using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(8));
    try{await p.WaitForExitAsync(timeout.Token);closed=true;}catch(OperationCanceledException){ConflictStatus.Text="Application did not close; BDM will not force termination.";return false;}
   }}
   ConflictStatus.Text=closed?"Approved RGB application closed. Verify remaining controllers before writing.":"No approved interactive RGB conflict could be closed.";
   return closed;
  }catch(Exception ex){ConflictStatus.Text=ex.Message;return false;}finally{resolvingConflict=false;}
 }
}
