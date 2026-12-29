using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
namespace Bdm;
public partial class MainWindow {
 sealed record LifecycleConfig(string Startup,string Lock,string Unlock,string Exit);
 string LifecyclePath=>Path.Combine(Path.GetDirectoryName(RgbProfilePath)!,"lifecycle.json");
 bool lifecycleClosing;
 void InitializeLifecycle(){
  try{if(File.Exists(LifecyclePath)){var p=JsonSerializer.Deserialize<LifecycleConfig>(File.ReadAllText(LifecyclePath));if(p!=null){LifeStart.Text=p.Startup;LifeLock.Text=p.Lock;LifeUnlock.Text=p.Unlock;LifeExit.Text=p.Exit;}}}catch(Exception ex){LifeStatus.Text=ex.Message;}
  SystemEvents.SessionSwitch+=LifecycleSwitch;SystemEvents.PowerModeChanged+=HyperXRgbPowerMode;SystemEvents.DisplaySettingsChanged+=ScreenSaverDisplayChanged;
 }
 void LifecycleSwitch(object sender,SessionSwitchEventArgs e){if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.SessionUnlock)Dispatcher.BeginInvoke(new Action(()=>{if(lifecycleClosing)return;bool locked=e.Reason==SessionSwitchReason.SessionLock;ScreenSaverSessionChanged(locked);if(locked){hyperXRgbStop?.Cancel();CancelUniversalRgb();}_=ApplyLifecycle(locked?LifeLock.Text:LifeUnlock.Text);}));}
 void HyperXRgbPowerMode(object sender,PowerModeChangedEventArgs e){if(e.Mode==PowerModes.Suspend||e.Mode==PowerModes.Resume)Dispatcher.BeginInvoke(new Action(()=>{if(lifecycleClosing)return;bool suspended=e.Mode==PowerModes.Suspend;ScreenSaverPowerChanged(suspended);if(suspended){hyperXRgbStop?.Cancel();CancelUniversalRgb();}}));}
 void SaveLifecycle(object sender,RoutedEventArgs e){try{var p=new LifecycleConfig(LifeStart.Text.Trim(),LifeLock.Text.Trim(),LifeUnlock.Text.Trim(),LifeExit.Text.Trim());foreach(var s in new[]{p.Startup,p.Lock,p.Unlock,p.Exit})ValidateLife(s);Directory.CreateDirectory(Path.GetDirectoryName(LifecyclePath)!);File.WriteAllText(LifecyclePath,JsonSerializer.Serialize(p));LifeStatus.Text="Saved. Hardware writes require a verified session reservation.";}catch(Exception ex){LifeStatus.Text=ex.Message;}}
 static void ValidateLife(string s){if(s!="keep"&&!System.Text.RegularExpressions.Regex.IsMatch(s,"^#[0-9a-fA-F]{6}$"))throw new FormatException("Use keep or #RRGGBB (black = off request).");}
 async void TestLifecycle(object sender,RoutedEventArgs e)=>await ApplyLifecycle(LifeStart.Text);
 async Task ApplyLifecycle(string value){try{value=value.Trim();ValidateLife(value);if(value=="keep")return;var ids=reservedIndices.ToArray();if(!AutoReservationValid(ids))throw new InvalidOperationException("Arm a verified BDM reservation first.");liveRgbStop?.Cancel();for(int i=0;rgbBusy&&i<40;i++)await Task.Delay(250);if(rgbBusy||!AutoReservationValid(ids))throw new InvalidOperationException("RGB busy or reservation changed.");rgbBusy=true;try{foreach(var id in ids){if(!AutoReservationValid(ids))break;var listing=await RunLightingCommand("--list-devices");if(listing.Trim()!=reservedListing?.Trim())throw new InvalidOperationException("Device list changed.");if(!AutoReservationValid(ids))break;await RunLightingCommand("--device",id.ToString(System.Globalization.CultureInfo.InvariantCulture),"--mode","static","--color",value[1..]);await Task.Delay(3000);}LifeStatus.Text="Lifecycle color requested.";}finally{rgbBusy=false;}}catch(Exception ex){LifeStatus.Text=ex.Message;}}
 async void LifecycleClose(object? sender,System.ComponentModel.CancelEventArgs e){if(lifecycleClosing)return;e.Cancel=true;CrashRecovery.MarkClean();lifecycleClosing=true;SystemEvents.SessionSwitch-=LifecycleSwitch;SystemEvents.PowerModeChanged-=HyperXRgbPowerMode;SystemEvents.DisplaySettingsChanged-=ScreenSaverDisplayChanged;hyperXRgbStop?.Cancel();try{await ShutdownUniversalRgb();await CloseSignalRgb();await ApplyLifecycle(LifeExit.Text);}finally{Close();}}
}
