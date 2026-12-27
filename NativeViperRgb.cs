using System.Windows;
namespace Bdm;
public partial class MainWindow {
 bool nativeViperRgbBusy;
 bool ViperRgbConflict()=>VendorProcesses().Any(n=>new[]{"razer","synapse","signalrgb","openrgb","chroma"}.Any(x=>n.Contains(x,StringComparison.OrdinalIgnoreCase)));
 async void ApplyNativeViperRgb(object sender,RoutedEventArgs e){
  if(viperBusy||nativeViperRgbBusy||rgbBusy||chromaBusy||chromaSession!=null||universalStop!=null||wledBusy){NativeViperRgbStatus.Text="Stop active lighting / mouse operation first.";return;}
  bool attempted=false;
  try{
   var profile=ReadLighting();
   if(profile.Effect!=0)throw new InvalidOperationException("Native Viper supports Static only. Choose Static first.");
   if(ViperRgbConflict())throw new InvalidOperationException("Close competing Razer / RGB software first.");
   if(MessageBox.Show("Apply static logo color to Viper 8KHz? This may persist in device memory. Existing hardware brightness is unchanged.","Native RGB (experimental)",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   viperBusy=true;nativeViperRgbBusy=true;rgbBusy=true;
   NativeViperRgbStatus.Text="Sending static logo color…";
   await Task.Run(()=>{
    if(ViperRgbConflict())throw new InvalidOperationException("Competing RGB process detected.");
    using var h=OpenViper();
    var packet=ViperRgbPackets.StaticLogo(profile.Hex,profile.Brightness);
    attempted=true;
    if(!HidD_SetFeature(h,packet,packet.Length))throw new InvalidOperationException("HID write failed.");
    System.Threading.Thread.Sleep(35);
    var response=new byte[91];
    if(!HidD_GetFeature(h,response,response.Length)||!ViperRgbPackets.Accepted(response))throw new InvalidOperationException("Device did not acknowledge the command.");
   });
   NativeViperRgbStatus.Text="Command acknowledged. Verify logo color on mouse.";
  }catch(Exception ex){NativeViperRgbStatus.Text=ex.Message+(attempted?" No automatic retry; verify mouse.":"");}
  finally{if(nativeViperRgbBusy){nativeViperRgbBusy=false;viperBusy=false;rgbBusy=false;}}
 }
 void ChooseRgbColor(object sender,RoutedEventArgs e){
  using var dialog=new System.Windows.Forms.ColorDialog{FullOpen=true};
  try{var rgb=LightingColor.Rgb(RgbHex.Text.Trim());dialog.Color=System.Drawing.Color.FromArgb(rgb[0],rgb[1],rgb[2]);}catch(FormatException){}
  if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
  RgbHex.Text=$"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
  PreviewRgb(sender,e);
 }
 void ScanAllRgb(object sender,RoutedEventArgs e){
  ScanHyperXRgb(sender,e);ScanDirectLamps(sender,e);ScanNollie(sender,e);ScanVendorFans(sender,e);ScanNativeLighting(sender,e);ScanRgbBrands(sender,e);
 }
 void BlackPreset(object sender,RoutedEventArgs e)=>SelectSolidColor("#000000");
 void LoadSavedLightingAtStartup(){
  if(System.IO.File.Exists(RgbProfilePath)){LoadLightingProfile(this,new RoutedEventArgs());PreviewRgb(this,new RoutedEventArgs());}
 }
}
