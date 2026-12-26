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
 void WhitePreset(object sender,RoutedEventArgs e)=>SelectSolidColor("#FFFFFF");
 void SelectSolidColor(string hex){
  liveRgbStop?.Cancel();universalStop?.Cancel();
  RgbHex.Text=hex;RgbEffect.SelectedIndex=0;
  if(hex.Equals("#FFFFFF",StringComparison.OrdinalIgnoreCase))RgbBrightness.Value=100;
  PreviewRgb(this,new RoutedEventArgs());
  RgbStatus.Text="Static "+hex+" selected. Apply to WLED or Razer below; preview does not write hardware. Stop any previous sync first.";
 }
 void PreviewRgb(object sender,RoutedEventArgs e){try{var p=ReadLighting();var rgb=LightingColor.Rgb(LightingColor.Static(p.Hex,p.Brightness));RgbPreview.Background=new SolidColorBrush(Color.FromRgb((byte)rgb[0],(byte)rgb[1],(byte)rgb[2]));RgbStatus.Text="Preview only. Apply to a supported hardware output to change lighting.";}catch(Exception ex){RgbStatus.Text=ex.Message;}}
}
