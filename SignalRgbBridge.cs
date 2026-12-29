using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
namespace Bdm;
public partial class MainWindow {
 readonly DispatcherTimer signalRgbTimer=new(){Interval=TimeSpan.FromSeconds(3)};
 readonly HttpClient signalRgbHttp=new(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(3),MaxResponseContentBufferSize=4*1024*1024};
 SignalRgbApi SignalApi=>new(signalRgbHttp);
 bool signalSession,signalOperation,signalMasked,signalWasEnabled,signalPro,signalDisconnected;
 string? signalEffect;
 static bool SignalProcess(string name)=>name.Contains("signalrgb",StringComparison.OrdinalIgnoreCase);
 static bool SignalRunning(){
  bool found=false;foreach(var p in Process.GetProcesses())using(p){try{if(SignalProcess(p.ProcessName))found=true;}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
  return found;
 }
 static bool SignalInstalled(){try{using var key=Registry.ClassesRoot.OpenSubKey(@"signalrgb\shell\open\command");return key!=null;}catch{return false;}}
 bool OtherRgbBusy()=>vendorBusy||rgbBusy||chromaBusy||chromaSession!=null||universalStop!=null||wledBusy||openRgbStop!=null||liveRgbStop!=null;
 bool SignalConflict()=>StudioConflicts().Any(n=>!SignalProcess(n));
 void InitializeSignalRgb(){
  signalRgbTimer.Tick+=async (_,_)=>{
   if(StudioBackend.SelectedIndex==10)UpdateStudioBackend();
   if(signalSession&&!signalOperation){
    if(!SignalRunning()){signalDisconnected=true;SignalStatus.Text="SignalRGB disconnected; BDM RGB ownership remains reserved. Restart SignalRGB or stop the bridge.";}
    else if(signalDisconnected){
     signalDisconnected=false;
     if(signalMasked&&!saverBlackout)await SignalMask(false);
     else if(saverBlackout){signalMasked=false;await SignalMask(true);}
     else SignalStatus.Text="SignalRGB reconnected; lighting left as configured in SignalRGB.";
    }else await SignalMask(saverBlackout);
   }else if(!signalSession&&!signalOperation)DetectSignalRgb(this,new RoutedEventArgs());
  };
  signalRgbTimer.Start();DetectSignalRgb(this,new RoutedEventArgs());
 }
 void DetectSignalRgb(object sender,RoutedEventArgs e){
  if(signalOperation||signalSession)return;
  SignalStatus.Text=SignalRunning()?"SignalRGB running. Select and apply an installed effect.":SignalInstalled()?"SignalRGB installed, not running. Start it before applying.":"SignalRGB not detected (application URL not registered).";
 }
 static void SignalUrl(string effect){
  if(!SignalInstalled())throw new InvalidOperationException("SignalRGB application URL is not registered.");
  using var p=Process.Start(new ProcessStartInfo(SignalRgbApi.EffectUrl(effect)){UseShellExecute=true});
 }
 async void StartSignalRgb(object sender,RoutedEventArgs e){
  if(lifecycleClosing||signalOperation)return;
  if(signalSession){SignalStatus.Text="Stop the existing SignalRGB session before applying a different effect.";return;}
  if(OtherRgbBusy()||SignalConflict()){SignalStatus.Text="Stop other BDM RGB sessions and competing RGB software first.";return;}
  if(!SignalRunning()){SignalStatus.Text="Start SignalRGB first.";return;}
  string effect=RgbEffect.SelectedIndex==6?SignalRgbApi.Sakura:SignalEffectName.Text.Trim();
  try{SignalRgbApi.EffectUrl(effect);}catch(Exception ex){SignalStatus.Text=ex.Message;return;}
  if(MessageBox.Show("Allow SignalRGB to control lighting globally? Disable competing Windows/vendor RGB controls first. The selected effect must already exist in SignalRGB.","SignalRGB",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  if(OtherRgbBusy()||SignalConflict()||!SignalRunning())return;
  signalOperation=true;signalSession=true;signalDisconnected=false;rgbBusy=true;DisarmReservation();signalEffect=effect;signalPro=SignalPro.IsChecked==true;
  try{
   if(signalPro){
    try{await SignalApi.Apply(effect);await SignalApi.Brightness((int)RgbBrightness.Value);SignalStatus.Text="SignalRGB Pro API acknowledged effect and brightness; verify LEDs.";}
    catch(SignalRgbApi.ProRequired){signalPro=false;SignalUrl(effect);SignalStatus.Text="Pro unavailable. Effect URL submitted; verify in SignalRGB.";}
   }else{SignalUrl(effect);SignalStatus.Text="Effect URL submitted (no readback); verify in SignalRGB.";}
  }catch(Exception ex){SignalStatus.Text="SignalRGB: "+ex.Message;signalSession=false;rgbBusy=false;signalEffect=null;}
  finally{signalOperation=false;}
  if(signalSession&&saverBlackout)await SignalMask(true);
 }
 async Task SignalMask(bool black){
  if(!signalSession||signalOperation||signalMasked==black||!SignalRunning()||signalEffect==null)return;
  if(black&&SignalConflict()){SignalStatus.Text="Competing RGB controller detected; no new blackout write.";return;}
  signalOperation=true;
  try{
   if(signalPro){
    if(black){var current=await SignalApi.Current();signalWasEnabled=current.Enabled;await SignalApi.Enable(false);}
    else if(signalWasEnabled)await SignalApi.Enable(true);
   }else SignalUrl(black?SignalRgbApi.Blackout:signalEffect);
   signalMasked=black;
   SignalStatus.Text=signalPro?(black?"SignalRGB blackout acknowledged.":"SignalRGB canvas restored."):(black?"Blackout effect URL submitted; verify lights.":"Previous selected effect URL submitted.");
  }catch(Exception ex){SignalStatus.Text="SignalRGB blackout/restore unavailable: "+ex.Message;}
  finally{signalOperation=false;}
 }
 async Task StopSignalRgbSession(){
  for(int i=0;i<100&&signalOperation;i++)await Task.Delay(100);
  if(signalOperation){SignalStatus.Text="SignalRGB operation still pending; retry Stop.";return;}
  if(!signalSession)return;
  if(signalMasked)await SignalMask(false);
  if(signalMasked){SignalStatus.Text="Restore failed; reconnect SignalRGB and retry Stop, or restore manually in SignalRGB.";return;}
  signalSession=false;signalEffect=null;signalDisconnected=false;rgbBusy=false;
  SignalStatus.Text="Bridge stopped. SignalRGB retains its lighting ownership until you close it.";
 }
 async void StopSignalRgb(object sender,RoutedEventArgs e)=>await StopSignalRgbSession();
 async void SignalScreenSaverChanged(){await SignalMask(saverBlackout);}
 async Task CloseSignalRgb(){signalRgbTimer.Stop();await StopSignalRgbSession();}
 void ShutdownSignalRgb(){signalRgbTimer.Stop();signalRgbHttp.Dispose();}
 void OpenSignalEffects(object sender,RoutedEventArgs e){
  try{string dir=Path.Combine(AppContext.BaseDirectory,"SignalRgbEffects");if(!Directory.Exists(dir))throw new DirectoryNotFoundException("Bundled effects are missing.");using var p=Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});}
  catch(Exception ex){SignalStatus.Text=ex.Message;}
 }
}
