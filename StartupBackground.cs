using System.IO;
using System.Text.Json;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 string BackgroundPath=>Path.Combine(Path.GetDirectoryName(settings)!,"background.json");
 bool explicitExit,loadingStartupOptions;
 void InitializeBackground(){
  loadingStartupOptions=true;
  try{
   var p=File.Exists(BackgroundPath)?JsonSerializer.Deserialize<StartupServicesOptions>(File.ReadAllText(BackgroundPath))??new():new StartupServicesOptions();
   BootMinimized.IsChecked=p.Minimized;BootAudio.IsChecked=p.AutoAudio;CloseTray.IsChecked=p.CloseToTray;RecoverCrash.IsChecked=p.Recover;
   BootMonitoring.IsChecked=p.MonitorHardware;BootCooling.IsChecked=p.MonitorCooling;BootFanScan.IsChecked=p.ScanFanSensors;
   BootFanScope.SelectedIndex=p.SafeFanScope;BootAutoCooling.IsChecked=p.AutoFanControl&&p.FanScope is >=0 and <=2;
  }catch(Exception ex){Status.Text=ex.Message;}
  finally{loadingStartupOptions=false;}
  Loaded+=OnBackgroundLoaded;
 }
 StartupServicesOptions CurrentStartupOptions()=>new(BootMinimized.IsChecked==true,BootAudio.IsChecked==true,CloseTray.IsChecked==true,RecoverCrash.IsChecked==true,BootMonitoring.IsChecked==true,BootCooling.IsChecked==true,BootFanScan.IsChecked==true,BootAutoCooling.IsChecked==true,Math.Clamp(BootFanScope.SelectedIndex,0,2));
 void SaveBackground(object sender,RoutedEventArgs e){
  if(!ready||loadingStartupOptions)return;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(BackgroundPath)!);
   File.WriteAllText(BackgroundPath+".tmp",JsonSerializer.Serialize(CurrentStartupOptions()));
   File.Move(BackgroundPath+".tmp",BackgroundPath,true);
   CrashRecovery.Configure(RecoverCrash.IsChecked==true);
  }catch(Exception ex){Status.Text=ex.Message;}
 }
 void StartupFanControlChanged(object sender,RoutedEventArgs e){
  if(!ready||loadingStartupOptions)return;
  if(BootAutoCooling.IsChecked==true&&MessageBox.Show(this,"Enable automatic fan control at normal BDM startup? The conservative 70–100% Auto curve applies only to positively identified running case/GPU fans in the selected scope. Keep other fan controllers closed. This never resumes after crash recovery. Disable this option to prevent future automatic writes.","Startup fan control",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes){
   loadingStartupOptions=true;BootAutoCooling.IsChecked=false;loadingStartupOptions=false;
  }
  SaveBackground(sender,e);
 }
 async void OnBackgroundLoaded(object sender,RoutedEventArgs e){
  Loaded-=OnBackgroundLoaded;CrashRecovery.Configure(RecoverCrash.IsChecked==true);
  var args=Environment.GetCommandLineArgs();bool windowsStartup=args.Contains("--startup",StringComparer.OrdinalIgnoreCase);
  bool recovery=args.Contains("--recovery-attempt",StringComparer.OrdinalIgnoreCase);
  if(windowsStartup&&BootMinimized.IsChecked==true)Hide();
  // Read-only monitoring works on normal/manual launches, sign-in and crash recovery.
  if(BootMonitoring.IsChecked==true&&!hardwareTimer.IsEnabled)HardwareStart(sender,e);
  if(BootCooling.IsChecked==true&&!coolingTimer.IsEnabled)CoolingStart(sender,e);
  await Task.Delay(3000);
  if(explicitExit||lifecycleClosing||hardwareClosed)return;
  var options=CurrentStartupOptions();
  // No low-level probe or automatic writes after crash recovery.
  if(!recovery&&(options.ScanFanSensors||options.AutoFanControl)){
   if(CoolingWorker.CompetingFanControl())CoolingHardwareStatus.Text="Startup fan scan skipped: another fan controller is running.";
   else if(fanHardware==null&&fanWorker==null&&ScanCoolingHardwareCore(true)){
    if(options.CanStartFanControl(recovery,AdminLaunch.Elevated,CoolingWorker.CompetingFanControl())){
     CoolingAutoScope.SelectedIndex=options.SafeFanScope;
     _=StartFanMode(true,startupApproved:true);
    }
   }
  }
  if(!windowsStartup||!options.AutoAudio||output!=null)return;
  try{
   var c=JsonSerializer.Deserialize<Config>(File.ReadAllText(settings));
   if(c?.Output==null||Outputs.SelectedItem is not NAudio.CoreAudioApi.MMDevice d||d.ID!=c.Output)throw new InvalidOperationException("Saved physical output unavailable; automatic audio start skipped.");
   StartMixer(false);
  }catch(Exception ex){Status.Text=ex.Message;}
  if(output==null)tray?.ShowBalloonTip(5000,"BDM audio","Automatic audio start skipped or failed. Open BDM to inspect status.",System.Windows.Forms.ToolTipIcon.Warning);
 }
}
