using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
namespace Bdm;
public partial class MainWindow {
 string? lightingAddress;
 void HubSettings(object sender,RoutedEventArgs e) => OpenHubUri("ms-settings:personalization-lighting");
 void HubTaskManager(object sender,RoutedEventArgs e) => OpenHubUri("taskmgr.exe");
 void OpenHubUri(string uri){try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch(Exception ex){RgbStatus.Text=ex.Message;}}
 async void DiscoverRgb(object sender,RoutedEventArgs e){if(rgbBusy||universalStop!=null)return;rgbBusy=true;RgbDiscover.IsEnabled=false;RgbApply.IsEnabled=false;try{DisarmReservation();lightingAddress=WledAddress.Text.Trim();RgbDevices.Text=await RunLightingCommand("--list-devices");RgbStatus.Text="Discovery completed. No hardware writes requested.";}catch(Exception ex){RgbDevices.Clear();RgbStatus.Text="Discovery failed: "+ex.Message;}finally{rgbBusy=false;RgbDiscover.IsEnabled=true;RgbApply.IsEnabled=true;}}
 void PreviewRgb(object sender,RoutedEventArgs e){try{var value=RgbHex.Text.Trim();if(value.Length!=7||value[0]!='#'||!uint.TryParse(value.AsSpan(1),System.Globalization.NumberStyles.HexNumber,null,out var rgb))throw new FormatException("Use #RRGGBB.");RgbPreview.Background=new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));RgbStatus.Text="Preview only. No hardware settings changed.";}catch(Exception ex){RgbStatus.Text=ex.Message;}}
}
