using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
namespace Bdm;
public partial class MainWindow {
 Window? lcdWindow;
 DispatcherTimer? lcdTimer;
 sealed record LcdDisplay(string Name,System.Drawing.Rectangle Bounds,bool Primary){
  public override string ToString()=>Name+$" · {Bounds.Width}×{Bounds.Height}"+(Primary?" (primary)":"");
 }
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
 void ScanLcd(object sender,RoutedEventArgs e){
  var displays=Forms.Screen.AllScreens.Select(s=>new LcdDisplay(s.DeviceName,s.Bounds,s.Primary)).ToArray();
  LcdDisplays.ItemsSource=displays;LcdDisplays.SelectedItem=displays.FirstOrDefault(x=>!x.Primary);LcdStatus.Text=$"{displays.Length} Windows displays.";
 }
 void OpenLcd(object sender,RoutedEventArgs e){
  if(LcdDisplays.SelectedItem is not LcdDisplay selected){LcdStatus.Text="Select a display.";return;}
  if(!Forms.Screen.AllScreens.Any(s=>s.DeviceName==selected.Name&&s.Bounds==selected.Bounds)){LcdStatus.Text="Display changed; scan again.";return;}
  if(selected.Primary&&System.Windows.MessageBox.Show("Use your main display? Press Esc to close.","LCD",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  CloseLcd();
  var panel=new StackPanel{Margin=new Thickness(24),VerticalAlignment=VerticalAlignment.Center};
  var heading=new TextBlock{Text="BDM",Foreground=Brushes.IndianRed,FontSize=40,FontWeight=FontWeights.Bold};
  var readout=new TextBlock{Foreground=Brushes.White,FontSize=22,TextWrapping=TextWrapping.Wrap};
  var time=new TextBlock{Foreground=Brushes.Gray,FontSize=18};
  panel.Children.Add(heading);panel.Children.Add(readout);panel.Children.Add(time);
  var window=new Window{Title="BDM LCD",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.Manual,Background=Brushes.Black,ShowInTaskbar=false,Topmost=true,Content=new Viewbox{Stretch=Stretch.Uniform,Child=panel}};
  lcdWindow=window;window.PreviewKeyDown+=(_,key)=>{if(key.Key==System.Windows.Input.Key.Escape)window.Close();};
  window.Closed+=(_,_)=>{lcdTimer?.Stop();lcdTimer=null;lcdWindow=null;LcdStatus.Text="LCD closed.";};

  lcdTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  void Refresh(){if(!Forms.Screen.AllScreens.Any(s=>s.DeviceName==selected.Name&&s.Bounds==selected.Bounds)){window.Close();return;}readout.Text=string.IsNullOrWhiteSpace(CoolingHardwareReadings.Text)?"Cooling sensors not running":CoolingHardwareReadings.Text;time.Text=DateTime.Now.ToString("HH:mm:ss");}
  lcdTimer.Tick+=(_,_)=>Refresh();
  window.Show();var b=selected.Bounds;var hwnd=new System.Windows.Interop.WindowInteropHelper(window).Handle;if(!SetWindowPos(hwnd,new IntPtr(-1),b.X,b.Y,b.Width,b.Height,0x0010)){window.Close();LcdStatus.Text="Could not position LCD window.";return;}if(lcdWindow==window){Refresh();lcdTimer?.Start();LcdStatus.Text="LCD active · Esc to close.";}
 }
 void StopLcd(object sender,RoutedEventArgs e)=>CloseLcd();
 void CloseLcd(){lcdWindow?.Close();}
}
