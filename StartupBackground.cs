using System.IO;
using System.Text.Json;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 record BackgroundOptions(bool Minimized=false,bool AutoAudio=false,bool CloseToTray=false,bool Recover=false);
 string BackgroundPath=>Path.Combine(Path.GetDirectoryName(settings)!,"background.json");
 bool explicitExit;
 void InitializeBackground(){
  try{if(File.Exists(BackgroundPath)){var p=JsonSerializer.Deserialize<BackgroundOptions>(File.ReadAllText(BackgroundPath));if(p!=null){BootMinimized.IsChecked=p.Minimized;BootAudio.IsChecked=p.AutoAudio;CloseTray.IsChecked=p.CloseToTray;RecoverCrash.IsChecked=p.Recover;}}}catch(Exception ex){Status.Text=ex.Message;}
  Loaded+=OnBackgroundLoaded;
 }
 void SaveBackground(object sender,RoutedEventArgs e){if(!ready)return;try{Directory.CreateDirectory(Path.GetDirectoryName(BackgroundPath)!);File.WriteAllText(BackgroundPath+".tmp",JsonSerializer.Serialize(new BackgroundOptions(BootMinimized.IsChecked==true,BootAudio.IsChecked==true,CloseTray.IsChecked==true,RecoverCrash.IsChecked==true)));File.Move(BackgroundPath+".tmp",BackgroundPath,true);CrashRecovery.Configure(RecoverCrash.IsChecked==true);}catch(Exception ex){Status.Text=ex.Message;}}
 async void OnBackgroundLoaded(object sender,RoutedEventArgs e){Loaded-=OnBackgroundLoaded;CrashRecovery.Configure(RecoverCrash.IsChecked==true);if(!Environment.GetCommandLineArgs().Contains("--startup"))return;if(BootMinimized.IsChecked==true)Hide();if(BootAudio.IsChecked!=true)return;await Task.Delay(3000);if(explicitExit||lifecycleClosing||output!=null)return;try{var c=JsonSerializer.Deserialize<Config>(File.ReadAllText(settings));if(c?.Output==null||Outputs.SelectedItem is not NAudio.CoreAudioApi.MMDevice d||d.ID!=c.Output)throw new InvalidOperationException("Saved physical output unavailable; automatic audio start skipped.");StartMixer(false);}catch(Exception ex){Status.Text=ex.Message;}if(output==null)tray?.ShowBalloonTip(5000,"BDM audio","Automatic audio start skipped or failed. Open BDM to inspect status.",System.Windows.Forms.ToolTipIcon.Warning);}
}
