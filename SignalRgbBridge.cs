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
 bool signalStartupPending,signalStartupBlackout;
 long signalStartupWaitUntil,signalStartupEnd;
 bool SignalShouldMask=>SignalRgbApi.NeedsBlackout(signalStartupBlackout,saverBlackout);
 bool signalSession,signalOperation,signalMasked,signalMaskAcknowledged,signalWasEnabled,signalPro,signalDisconnected;
 string? signalEffect;
 string? signalLastDetection;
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
   await AdvanceSignalStartup();
   if(lifecycleClosing)return;
   if(signalSession&&!signalOperation){
    if(!SignalRunning()){signalDisconnected=true;SignalStatus.Text="SignalRGB disconnected; BDM RGB ownership remains reserved. Restart SignalRGB or stop the bridge.";}
    else if(signalDisconnected){
     signalDisconnected=false;
     if(signalMasked&&!SignalShouldMask)await SignalMask(false);
     else if(SignalShouldMask){if(signalMasked&&signalPro){signalOperation=true;try{await SignalApi.Enable(false);SignalStatus.Text="SignalRGB reconnected; blackout restored.";}catch(Exception ex){SignalStatus.Text=ex.Message;}finally{signalOperation=false;}}else{signalMasked=false;await SignalMask(true);}}
     else SignalStatus.Text="SignalRGB reconnected; lighting left as configured in SignalRGB.";
    }else await SignalMask(SignalShouldMask);
   }else if(!signalSession&&!signalOperation)DetectSignalRgb(this,new RoutedEventArgs());
  };
  signalRgbTimer.Start();DetectSignalRgb(this,new RoutedEventArgs());
  SignalStartupStatus.Text=SignalStartup.IsChecked==true?"Enabled for the next Windows sign-in.":"Startup blackout disabled.";
  SignalStartup.Unchecked+=(_,_)=>{signalStartupPending=false;signalStartupBlackout=false;signalRgbTimer.Interval=TimeSpan.FromSeconds(3);SignalStartupStatus.Text="Startup blackout disabled.";SignalScreenSaverChanged();};
  SignalStartup.Checked+=(_,_)=>{SignalStartupStatus.Text="Enabled for the next Windows sign-in; use SignalRGB or Auto.";};
  var args=Environment.GetCommandLineArgs();
  if(SignalRgbApi.StartupAllowed(SignalStartup.IsChecked==true,args.Contains("--startup",StringComparer.OrdinalIgnoreCase),args.Contains("--recovery-attempt",StringComparer.OrdinalIgnoreCase),StudioBackend.SelectedIndex)){
   signalStartupPending=true;signalStartupWaitUntil=Environment.TickCount64+60000;
   SignalStartupStatus.Text="Startup: waiting for SignalRGB (up to 60 seconds).";
   signalRgbTimer.Interval=TimeSpan.FromMilliseconds(500);
   Loaded+=async (_,_)=>await AdvanceSignalStartup();
  }
 }
 async Task AdvanceSignalStartup(){
  if(lifecycleClosing||hardwareClosed||signalOperation)return;
  long now=Environment.TickCount64;
  if(signalStartupBlackout&&now>=signalStartupEnd){
   signalStartupBlackout=false;
   await SignalMask(SignalShouldMask);
   SignalStartupStatus.Text=signalMasked&&!SignalShouldMask?"Startup ended; restoration pending.":"Startup phase complete; SignalRGB controls lighting.";
   signalRgbTimer.Interval=TimeSpan.FromSeconds(3);
  }
  if(!signalStartupPending)return;
  if(!SignalRgbApi.StartupAllowed(SignalStartup.IsChecked==true,true,false,StudioBackend.SelectedIndex)||signalSession||now>=signalStartupWaitUntil){
   signalStartupPending=false;signalRgbTimer.Interval=TimeSpan.FromSeconds(3);
   SignalStartupStatus.Text="Startup blackout skipped (disabled, another session, or SignalRGB unavailable).";return;
  }
  if(!SignalRunning()||OtherRgbBusy()||SignalConflict())return;
  // A saved, explicit startup option authorizes SignalRGB only. No native hardware probes or process termination.
  string effect=RgbEffect.SelectedIndex==6?SignalRgbApi.Sakura:SignalEffectName.Text.Trim();
  try{SignalRgbApi.EffectUrl(effect);if(effect==SignalRgbApi.Blackout)throw new InvalidOperationException("Choose a non-blackout restore effect.");}
  catch(Exception ex){signalStartupPending=false;signalRgbTimer.Interval=TimeSpan.FromSeconds(3);SignalStartupStatus.Text=ex.Message;return;}
  signalStartupPending=false;signalStartupBlackout=true;signalStartupEnd=long.MaxValue;
  signalSession=true;rgbBusy=true;signalDisconnected=false;DisarmReservation();signalEffect=effect;signalPro=SignalPro.IsChecked==true;
  // Keep the existing Pro effect untouched. Free must restore the user's configured effect because its URL interface has no readback.
  await SignalMask(true);
  if(!signalMaskAcknowledged){
   signalStartupBlackout=false;
   // If the request timed out after dispatch, undo a possibly-applied blackout rather than abandoning ownership.
   if(signalMasked)await SignalMask(false);
   if(!signalMasked){signalSession=false;rgbBusy=false;signalEffect=null;}
   signalRgbTimer.Interval=TimeSpan.FromSeconds(3);SignalStartupStatus.Text="Startup blackout could not be activated. Check SignalRGB.";return;
  }
  if(!signalStartupBlackout||lifecycleClosing){await SignalMask(SignalShouldMask);return;}
  int seconds=SignalRgbApi.StartupSeconds(SignalStartupDuration.SelectedIndex);signalStartupEnd=Environment.TickCount64+seconds*1000L;
  SignalStartupStatus.Text=$"LED startup phase: {seconds} seconds black. SignalRGB will resume afterward.";
 }
 void DetectSignalRgb(object sender,RoutedEventArgs e){
  if(signalOperation||signalSession)return;
  var detected=SignalRunning()?"SignalRGB running. Select and apply an installed effect.":SignalInstalled()?"SignalRGB installed, not running. Start it before applying.":"SignalRGB not detected (application URL not registered).";
  if(ReferenceEquals(sender,this)&&detected==signalLastDetection)return;signalLastDetection=detected;SignalStatus.Text=detected;
 }
 static void SignalUrl(string effect){
  if(!SignalInstalled())throw new InvalidOperationException("SignalRGB application URL is not registered.");
  using var p=Process.Start(new ProcessStartInfo(SignalRgbApi.EffectUrl(effect)){UseShellExecute=true});
 }
 async void StartSignalRgb(object sender,RoutedEventArgs e){
  if(lifecycleClosing||signalOperation)return;
  signalStartupPending=false;signalRgbTimer.Interval=TimeSpan.FromSeconds(3);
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
  if(signalSession&&SignalShouldMask)await SignalMask(true);
 }
 async Task SignalMask(bool black){
  if(!signalSession||signalOperation||signalMasked==black||!SignalRunning()||signalEffect==null)return;
  if(black&&SignalConflict()){SignalStatus.Text="Competing RGB controller detected; no new blackout write.";return;}
  signalOperation=true;signalMaskAcknowledged=false;
  try{
   if(signalPro){
    if(black){
     SignalRgbApi.Lighting? current=null;
     try{current=await SignalApi.Current();}
     catch(SignalRgbApi.ProRequired) when(signalStartupBlackout){signalPro=false;SignalUrl(SignalRgbApi.Blackout);}
     if(current!=null){signalWasEnabled=current.Enabled;signalMasked=true;await SignalApi.Enable(false);}
    }
    else if(signalWasEnabled)await SignalApi.Enable(true);
   }else SignalUrl(black?SignalRgbApi.Blackout:signalEffect);
   signalMasked=black;signalMaskAcknowledged=true;
   SignalStatus.Text=signalPro?(black?"SignalRGB blackout acknowledged.":"SignalRGB canvas restored."):(black?"Blackout effect URL submitted; verify lights.":"Previous selected effect URL submitted.");
  }catch(Exception ex){SignalStatus.Text="SignalRGB blackout/restore unavailable: "+ex.Message;}
  finally{signalOperation=false;}
 }
 async Task StopSignalRgbSession(){
  signalStartupPending=false;signalStartupBlackout=false;signalRgbTimer.Interval=TimeSpan.FromSeconds(3);
  for(int i=0;i<100&&signalOperation;i++)await Task.Delay(100);
  if(signalOperation){SignalStatus.Text="SignalRGB operation still pending; retry Stop.";return;}
  if(!signalSession)return;
  if(signalMasked)await SignalMask(false);
  if(signalMasked){SignalStatus.Text="Restore failed; reconnect SignalRGB and retry Stop, or restore manually in SignalRGB.";return;}
  signalSession=false;signalEffect=null;signalDisconnected=false;rgbBusy=false;
  SignalStatus.Text="Bridge stopped. SignalRGB retains its lighting ownership until you close it.";
 }
 async void StopSignalRgb(object sender,RoutedEventArgs e)=>await StopSignalRgbSession();
 async void SignalScreenSaverChanged(){await SignalMask(SignalShouldMask);}
 async Task CloseSignalRgb(){signalRgbTimer.Stop();await StopSignalRgbSession();}
 void ShutdownSignalRgb(){signalRgbTimer.Stop();signalRgbHttp.Dispose();}
 void InstallSignalEffects(object sender,RoutedEventArgs e){
  try{
   var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VortxEngine");
   if(!Directory.Exists(root))throw new DirectoryNotFoundException("SignalRGB development folder unavailable; use Open bundled effects.");
   var folders=Directory.EnumerateDirectories(root,"app-*").Select(d=>(Dir:d, Version:Version.TryParse(Path.GetFileName(d)[4..],out var v)?v:null)).Where(d=>d.Version!=null)
    .Select(d=>(Path:Path.Combine(d.Dir,"Signal-x64","Effects","Dynamic"),d.Version)).Where(d=>Directory.Exists(d.Path)).OrderByDescending(d=>d.Version).ToArray();
   if(folders.Length==0)throw new DirectoryNotFoundException("No documented development Effects/Dynamic folder found. See the SignalRGB guide.");
   var target=folders[0].Path;
   for(DirectoryInfo? d=new(target);d!=null;d=d.Parent)
    if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Linked effect folders are not supported. Copy manually.");
   var names=new[]{SignalRgbApi.Sakura+".html",SignalRgbApi.Blackout+".html"};
   foreach(var name in names){
    var src=Path.Combine(AppContext.BaseDirectory,"SignalRgbEffects",name);var dest=Path.Combine(target,name);
    if(!File.Exists(src))throw new FileNotFoundException("Bundled effect missing.",name);
    if(File.Exists(dest)&&((File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0||!File.ReadAllBytes(src).SequenceEqual(File.ReadAllBytes(dest))))throw new IOException("An existing effect differs; back it up and install manually: "+name);
   }
   if(MessageBox.Show("Copy the two original BDM Lightscripts into the latest installed SignalRGB development Effects/Dynamic folder? Restart SignalRGB afterward. Existing different files will not be overwritten.\n"+target,"Install BDM effects",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   foreach(var name in names){var dest=Path.Combine(target,name);if(!File.Exists(dest))File.Copy(Path.Combine(AppContext.BaseDirectory,"SignalRgbEffects",name),dest,false);}
   SignalStatus.Text="BDM effects copied. Restart SignalRGB, confirm both appear in Installed, then apply.";
  }catch(Exception ex){SignalStatus.Text=ex.Message;}
 }
 void OpenSignalEffects(object sender,RoutedEventArgs e){
  try{string dir=Path.Combine(AppContext.BaseDirectory,"SignalRgbEffects");if(!Directory.Exists(dir))throw new DirectoryNotFoundException("Bundled effects are missing.");using var p=Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});}
  catch(Exception ex){SignalStatus.Text=ex.Message;}
 }
}
