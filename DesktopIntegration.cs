using System.Windows;
using Microsoft.Win32;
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
  try{using var key=Registry.CurrentUser.OpenSubKey(RunKey);Startup.IsChecked=key?.GetValue("BDMAudioMixer")!=null;}catch{}
  PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){StopClick(this,new RoutedEventArgs());e.Handled=true;}};
 }
 void ShowMixer(){Show();WindowState=WindowState.Normal;Activate();}
 void HideToTray(object sender,RoutedEventArgs e)=>Hide();
 void StartupChanged(object sender,RoutedEventArgs e){if(!ready)return;try{using var key=Registry.CurrentUser.CreateSubKey(RunKey);if(Startup.IsChecked==true){var exe=Environment.ProcessPath??throw new InvalidOperationException("Executable unavailable");if(System.IO.Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Use published executable");key.SetValue("BDMAudioMixer","\""+exe+"\" --startup");}else key.DeleteValue("BDMAudioMixer",false);}catch(Exception ex){Status.Text=ex.Message;}}
 void DisposeDesktop(){if(hotkeySource!=null){for(int i=0;i<4;i++)UnregisterHotKey(hotkeySource.Handle,8101+i);hotkeySource.RemoveHook(HotkeyMessage);hotkeySource=null;}if(tray!=null){tray.Visible=false;tray.ContextMenuStrip?.Dispose();tray.Dispose();tray=null;}}
}
