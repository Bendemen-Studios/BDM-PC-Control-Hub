using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Management;
namespace Bdm;
public partial class MainWindow {
 bool nativeLightingBusy;
 async void ScanNativeLighting(object sender, RoutedEventArgs e) {
  if(nativeLightingBusy)return;
  nativeLightingBusy=true; NativeLightingStatus.Text="Scanning Windows device inventory...";
  try {
   var result=await Task.Run(()=>{
    var ids=PresentHidIds();
    string board="";
    try { using var q=new ManagementObjectSearcher("SELECT Product FROM Win32_BaseBoard"); using var rows=q.Get(); foreach(ManagementObject row in rows){using(row){board+=row["Product"]?.ToString()+" ";}} } catch(ManagementException) {} catch(UnauthorizedAccessException) {}
    return new[]{(Name:"Razer Viper 8KHz",Present:ids.Any(x=>x.StartsWith(@"HID\VID_1532&PID_0091",StringComparison.OrdinalIgnoreCase))), (Name:"HyperX Alloy Origins",Present:ids.Any(x=>x.StartsWith(@"HID\VID_03F0&PID_0591",StringComparison.OrdinalIgnoreCase)||x.StartsWith(@"HID\VID_0951&PID_16E5",StringComparison.OrdinalIgnoreCase))), (Name:"MSI A520M PRO",Present:board.Contains("7D14",StringComparison.OrdinalIgnoreCase)||board.Contains("A520M PRO",StringComparison.OrdinalIgnoreCase))};
   });
   NativeLightingCards.Children.Clear();
   foreach(var d in result){var panel=new StackPanel();panel.Children.Add(new TextBlock{Text=d.Name,FontSize=17,FontWeight=FontWeights.SemiBold});panel.Children.Add(new TextBlock{Text=d.Present?"Detected":"Not detected",Foreground=new SolidColorBrush(d.Present?Color.FromRgb(110,210,150):Color.FromRgb(160,160,170))});panel.Children.Add(new TextBlock{Text=d.Name.StartsWith("Razer")?"Native static (experimental) / Chroma":d.Name.StartsWith("HyperX")?"HP 03F0:0591 native experimental; Kingston detection only":"Windows RGB if supported; USB writes unverified",FontSize=12});NativeLightingCards.Children.Add(new Border{Width=235,Padding=new Thickness(14),Margin=new Thickness(0,8,10,8),CornerRadius=new CornerRadius(10),Background=new SolidColorBrush(Color.FromRgb(32,32,38)),Child=panel});}
   NativeLightingStatus.Text="Scan complete. No device writes performed. Discovery and previews are independent.";
  }catch(Exception ex){NativeLightingStatus.Text="Scan failed: "+ex.Message;}finally{nativeLightingBusy=false;}
 }
}
