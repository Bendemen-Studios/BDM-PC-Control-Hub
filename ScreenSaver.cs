using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
namespace Bdm;
public partial class MainWindow {
 readonly DispatcherTimer screenSaverIdleTimer=new(){Interval=TimeSpan.FromMilliseconds(250)};
 readonly DispatcherTimer screenSaverAnimationTimer=new(){Interval=TimeSpan.FromMilliseconds(33)};
 readonly List<Window> screenSaverWindows=new();
 readonly List<SakuraDesktop> screenSaverFrames=new();
 bool screenSaverReady,screenSaverActive,screenSaverClosing;
 volatile bool saverBlackout;
 uint saverInput;uint? lastAutoInput;
 readonly ScreenSaverActivation screenSaverActivation=new();
 string ScreenSaverPath=>Path.Combine(Path.GetDirectoryName(settings)!,"screensaver.json");
 [StructLayout(LayoutKind.Sequential)] struct LastInputInfo {internal uint Size,Time;}
 [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] static extern bool GetLastInputInfo(ref LastInputInfo info);
 [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
 static bool ReadLastInput(out uint time){
  var info=new LastInputInfo{Size=(uint)Marshal.SizeOf<LastInputInfo>()};
  bool valid=GetLastInputInfo(ref info);time=info.Time;return valid;
 }
 void InitializeScreenSaver(){
  try{
   var p=File.Exists(ScreenSaverPath)?JsonSerializer.Deserialize<ScreenSaverSettings>(File.ReadAllText(ScreenSaverPath))??new():new ScreenSaverSettings();
   ScreenSaverEnabled.IsChecked=p.Enabled;ScreenSaverDelay.SelectedIndex=Math.Clamp(p.IdleIndex,0,ScreenSaverDelay.Items.Count-1);ScreenSaverMode.SelectedIndex=Math.Clamp(p.Mode,0,ScreenSaverMode.Items.Count-1);ScreenSaverBlackout.IsChecked=p.Blackout;
  }catch(Exception ex){ScreenSaverStatus.Text="Saved screensaver settings unavailable: "+ex.Message;}
  screenSaverReady=true;
  screenSaverIdleTimer.Tick+=ScreenSaverIdleTick;screenSaverIdleTimer.Start();
  screenSaverAnimationTimer.Tick+=(_,_)=>{foreach(var frame in screenSaverFrames)frame.Advance(100,100);};
 }
 void ScreenSaverOptionsChanged(object sender,RoutedEventArgs e){
  if(!screenSaverReady)return;
  screenSaverActivation.RestartIdle(GetTickCount64());lastAutoInput=null;
  if(screenSaverActive)StopScreenSaverCore("Screensaver options changed.");
  try{
   SettingsFile.Write(ScreenSaverPath,new ScreenSaverSettings(ScreenSaverEnabled.IsChecked==true,ScreenSaverDelay.SelectedIndex,ScreenSaverMode.SelectedIndex,ScreenSaverBlackout.IsChecked==true));
   ScreenSaverStatus.Text=ScreenSaverEnabled.IsChecked==true?$"Enabled · {ScreenSaverPolicy.Minutes(ScreenSaverDelay.SelectedIndex)} minute(s) inactivity.":"Automatic screensaver disabled.";
  }catch(Exception ex){ScreenSaverStatus.Text="Could not save settings: "+ex.Message;}
 }
 static bool FullscreenForeground(){
  var fg=GetForegroundWindow();
  if(fg==IntPtr.Zero||WindowClass(fg) is "Progman" or "WorkerW" or "Shell_TrayWnd"||!GetWindowRect(fg,out var r))return false;
  return Forms.Screen.AllScreens.Any(s=>r.Left<=s.Bounds.Left&&r.Top<=s.Bounds.Top&&r.Right>=s.Bounds.Right&&r.Bottom>=s.Bounds.Bottom);
 }
 void ScreenSaverIdleTick(object? sender,EventArgs e){
  if(lifecycleClosing||hardwareClosed||!ReadLastInput(out uint last))return;
  if(screenSaverActive){if(last!=saverInput)StopScreenSaverCore("Input detected · previous live RGB resumed.");return;}
  if(!screenSaverActivation.CanStart||ScreenSaverEnabled.IsChecked!=true)return;
  if(screenSaverActivation.CanAutoStart(true,FullscreenForeground(),lastAutoInput,GetTickCount64(),last,ScreenSaverDelay.SelectedIndex))
   {lastAutoInput=last;StartScreenSaverCore();}
 }
 void StartScreenSaverNow(object sender,RoutedEventArgs e)=>StartScreenSaverCore();
 void StopScreenSaverNow(object sender,RoutedEventArgs e){screenSaverActivation.RestartIdle(GetTickCount64());lastAutoInput=null;StopScreenSaverCore("Screensaver stopped · idle countdown restarted.");}
 void ScreenSaverSessionChanged(bool locked){
  screenSaverActivation.SetLocked(locked,GetTickCount64());lastAutoInput=null;
  StopScreenSaverCore(locked?"Windows session locked.":"Windows session unlocked · idle countdown restarted.");
 }
 void ScreenSaverPowerChanged(bool suspended){
  screenSaverActivation.SetSuspended(suspended,GetTickCount64());lastAutoInput=null;
  StopScreenSaverCore(suspended?"Windows suspended.":"Windows resumed · idle countdown restarted.");
 }
 void ScreenSaverDisplayChanged(object? sender,EventArgs e){
  Dispatcher.BeginInvoke(new Action(()=>{
   if(lifecycleClosing||hardwareClosed)return;
   screenSaverActivation.RestartIdle(GetTickCount64());lastAutoInput=null;
   StopScreenSaverCore("Display configuration changed · idle countdown restarted.");
  }));
 }
 void StartScreenSaverCore(){
  if(screenSaverActive||screenSaverClosing||lifecycleClosing||hardwareClosed)return;
  if(!screenSaverActivation.CanStart){ScreenSaverStatus.Text="Screensaver unavailable while Windows is locked or suspended.";return;}
  try{
   if(!ReadLastInput(out uint initialInput))throw new InvalidOperationException("Windows idle input unavailable.");
   foreach(var screen in Forms.Screen.AllScreens){
    var window=new Window{Title="BDM Screensaver",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.Manual,Background=Brushes.Black,Topmost=true,ShowInTaskbar=false,ShowActivated=false,Left=-10000,Top=-10000,Width=1,Height=1};
    if(ScreenSaverMode.SelectedIndex==0){var frame=new SakuraDesktop();screenSaverFrames.Add(frame);window.Content=frame;}
    else window.Content=new Border{Background=Brushes.Black};
    window.PreviewKeyDown+=(_,key)=>{key.Handled=true;StopScreenSaverCore("Keyboard input detected · live RGB resumed.");};
    window.PreviewMouseDown+=(_,mouse)=>{mouse.Handled=true;StopScreenSaverCore("Mouse input detected · live RGB resumed.");};
    window.Closed+=(_,_)=>{if(!screenSaverClosing&&screenSaverActive)StopScreenSaverCore("Screensaver closed.");};
    screenSaverWindows.Add(window);window.Show();
    var b=screen.Bounds;var hwnd=new WindowInteropHelper(window).Handle;
    if(!SetWindowPos(hwnd,new IntPtr(-1),b.X,b.Y,b.Width,b.Height,0x0010|0x0040))throw new InvalidOperationException("Could not position screensaver on "+screen.DeviceName);
   }
   if(screenSaverWindows.Count==0||!ReadLastInput(out saverInput))throw new InvalidOperationException("No screen or input available.");
   if(initialInput!=saverInput){StopScreenSaverCore("Input detected during activation.");return;}
   screenSaverActive=true;saverBlackout=ScreenSaverBlackout.IsChecked==true;
   screenSaverAnimationTimer.Start();SignalScreenSaverChanged();
   bool live=signalSession||openRgbStreaming||directLampStop!=null||hyperXRgbStop!=null||nollieStop!=null||studioVendorRgbActive||universalStop!=null||liveRgbStop!=null||chromaSession!=null;
   ScreenSaverStatus.Text=saverBlackout?(live?"Screensaver active · live RGB blackout requested.":"Screensaver active · no live RGB sessions detected."):"Screensaver active.";
  }catch(Exception ex){StopScreenSaverCore("Screensaver failed: "+ex.Message);}
 }
 void StopScreenSaverCore(string status){
  if(screenSaverClosing)return;
  screenSaverClosing=true;saverBlackout=false;screenSaverActive=false;screenSaverAnimationTimer.Stop();SignalScreenSaverChanged();
  try{foreach(var window in screenSaverWindows.ToArray())try{window.Close();}catch{}screenSaverWindows.Clear();screenSaverFrames.Clear();}
  finally{screenSaverClosing=false;if(ScreenSaverStatus!=null)ScreenSaverStatus.Text=status;}
 }
 void ShutdownScreenSaver(){screenSaverIdleTimer.Stop();StopScreenSaverCore("Screensaver stopped.");}
 string ScreenSaverFrameColor(string hex)=>ScreenSaverPolicy.Color(hex,saverBlackout);
 LightingProfile ReadLiveLighting()=>saverBlackout?new LightingProfile("#000000",0,100,25):ReadLighting();
}
