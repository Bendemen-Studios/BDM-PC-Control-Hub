using System.Windows;
using Microsoft.Win32;
using System.Security.Principal;
using System.IO;
using Forms = System.Windows.Forms;
namespace Bdm;
public partial class MainWindow {
 Forms.NotifyIcon? tray;
 System.Windows.Interop.HwndSource? hotkeySource;
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 IntPtr HotkeyMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){if(msg!=0x0312)return IntPtr.Zero;switch(w.ToInt32()){case 8101:StopClick(this,new RoutedEventArgs());break;case 8102:MasterMute.IsChecked=MasterMute.IsChecked!=true;break;case 8103:Master.Value=Math.Min(100,Master.Value+2);break;case 8104:Master.Value=Math.Max(0,Master.Value-2);break;default:return IntPtr.Zero;}handled=true;return IntPtr.Zero;}

 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 void InitializeDesktop(){
  SourceInitialized+=(_,_)=>{hotkeySource=System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle);if(hotkeySource==null)return;hotkeySource.AddHook(HotkeyMessage);for(int i=0;i<4;i++)if(!RegisterHotKey(hotkeySource.Handle,8101+i,0x4003,(uint)(0x75+i)))System.Diagnostics.Debug.WriteLine("Hotkey unavailable: "+i);};
  tray=new Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Application,Text="BDM PC Control Hub",Visible=true};
  var menu=new Forms.ContextMenuStrip();
  menu.Items.Add("Open control hub",null,(_,_)=>Dispatcher.Invoke(ShowMixer));
  menu.Items.Add("Emergency stop",null,(_,_)=>Dispatcher.Invoke(()=>StopClick(this,new RoutedEventArgs())));
  menu.Items.Add("Exit",null,(_,_)=>Dispatcher.Invoke(()=>{explicitExit=true;Close();}));
  tray.ContextMenuStrip=menu;tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(ShowMixer);
  try{
   dynamic folder=StartupFolder();try{var task=folder.GetTask(StartupTaskName());Startup.IsChecked=task.Enabled;
    string old=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Bendemen","BDM Audio Mixer","BdmAudioMixer.exe");
    string current=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Bendemen","BDM PC Control Hub","BDM PC Control Hub.exe");
    if(Startup.IsChecked==true&&string.Equals(Environment.ProcessPath,current,StringComparison.OrdinalIgnoreCase)&&task.Definition.Actions.Count==1&&string.Equals((string)task.Definition.Actions.Item(1).Path,old,StringComparison.OrdinalIgnoreCase))
     Dispatcher.BeginInvoke(new Action(()=>StartupChanged(this,new RoutedEventArgs())));
   }catch{Startup.IsChecked=false;}
   using var key=Registry.CurrentUser.OpenSubKey(RunKey);if(key?.GetValue("BDMAudioMixer")!=null&&Startup.IsChecked!=true)Startup.ToolTip="Legacy startup cannot elevate. Enable this option again to create an administrator task.";
  }catch{Startup.IsChecked=false;}
  Loaded+=OfferAdministratorStartup;
  PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){StopClick(this,new RoutedEventArgs());e.Handled=true;}};
 }
 void OfferAdministratorStartup(object sender,RoutedEventArgs e){
  Loaded-=OfferAdministratorStartup;
  if(Environment.GetCommandLineArgs().Contains("--startup",StringComparer.OrdinalIgnoreCase))return;
  try{
   string expected=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Bendemen","BDM PC Control Hub","BDM PC Control Hub.exe");
   if(!string.Equals(Environment.ProcessPath,expected,StringComparison.OrdinalIgnoreCase))return;
   string marker=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BDM PC Control Hub","administrator-startup-choice.txt");
   if(File.Exists(marker)||Startup.IsChecked==true)return;
   // An existing disabled task represents a deliberate choice; respect it.
   dynamic folder=StartupFolder();bool existing;
   try{var task=folder.GetTask(StartupTaskName());existing=task!=null;}catch(System.Runtime.InteropServices.COMException ex) when((uint)ex.HResult==0x80070002){existing=false;}
   if(existing)return;
   var result=MessageBox.Show(this,"Start BDM PC Control Hub automatically when you sign in, with administrator rights? Windows Task Scheduler will remember this choice without disabling UAC. You can turn it off at any time using Start with Windows.","Administrator startup",MessageBoxButton.YesNo,MessageBoxImage.Question);
   if(result==MessageBoxResult.Yes)Startup.IsChecked=true;
   Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
   File.WriteAllText(marker,result==MessageBoxResult.Yes?"Enabled requested":"Declined");
  }catch(Exception ex){Status.Text="Administrator startup: "+ex.Message;}
 }
 void ShowMixer(){Show();WindowState=WindowState.Normal;Activate();}
 void HideToTray(object sender,RoutedEventArgs e)=>Hide();
 static string StartupTaskName(){using var identity=WindowsIdentity.GetCurrent();return "BDM PC Control Hub - "+identity.User!.Value;}
 static dynamic StartupFolder(){
  dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
  service.Connect();return service.GetFolder(@"\");
 }
 void StartupChanged(object sender,RoutedEventArgs e){
  if(!ready)return;
  try{
   dynamic folder=StartupFolder();string name=StartupTaskName();
   if(Startup.IsChecked==true){
    string exe=Environment.ProcessPath??throw new InvalidOperationException("Executable unavailable.");
    string expected=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Bendemen","BDM PC Control Hub","BDM PC Control Hub.exe");
    if(!string.Equals(Path.GetFullPath(exe),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Administrator startup requires the standard Program Files installation.");
    if((File.GetAttributes(exe)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Redirected executable not supported.");
    for(var d=new DirectoryInfo(Path.GetDirectoryName(exe)!);d!=null;d=d.Parent)if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Redirected install path not supported.");
    using var identity=WindowsIdentity.GetCurrent();string sid=identity.User!.Value;
    dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;service.Connect();dynamic task=service.NewTask(0);
    task.RegistrationInfo.Description="Start BDM at sign-in as administrator.";
    task.Principal.UserId=sid;task.Principal.LogonType=3;task.Principal.RunLevel=1;
    task.Settings.StartWhenAvailable=true;task.Settings.DisallowStartIfOnBatteries=false;task.Settings.StopIfGoingOnBatteries=false;task.Settings.ExecutionTimeLimit="PT0S";task.Settings.MultipleInstances=2;
    dynamic trigger=task.Triggers.Create(9);trigger.UserId=sid;
    dynamic action=task.Actions.Create(0);action.Path=exe;action.Arguments="--startup";action.WorkingDirectory=Path.GetDirectoryName(exe);
    folder.RegisterTaskDefinition(name,task,6,sid,null,3,null);
   }else{try{folder.DeleteTask(name,0);}catch(System.Runtime.InteropServices.COMException ex) when((uint)ex.HResult==0x80070002){}}
   using var key=Registry.CurrentUser.CreateSubKey(RunKey);key.DeleteValue("BDMAudioMixer",false);
   Status.Text=Startup.IsChecked==true?"Administrator startup enabled.":"Startup disabled.";
  }catch(Exception ex){Status.Text="Startup: "+ex.Message;bool wasReady=ready;ready=false;try{dynamic folder=StartupFolder();Startup.IsChecked=folder.GetTask(StartupTaskName()).Enabled;}catch{Startup.IsChecked=false;}finally{ready=wasReady;}}
 }
 void DisposeDesktop(){if(hotkeySource!=null){for(int i=0;i<4;i++)UnregisterHotKey(hotkeySource.Handle,8101+i);hotkeySource.RemoveHook(HotkeyMessage);hotkeySource=null;}if(tray!=null){tray.Visible=false;tray.ContextMenuStrip?.Dispose();tray.Dispose();tray=null;}}
}
