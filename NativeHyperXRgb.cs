using HidSharp;
using System.Diagnostics;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 CancellationTokenSource? hyperXRgbStop;
 bool hyperXRgbScan;
 sealed record HyperXRgbDevice(string Path){
  public override string ToString()=> "Alloy Origins (03F0:0591) · "+Path.Split('#').Skip(2).FirstOrDefault();
 }
 static HyperXRgbDevice[] DiscoverHyperXRgb()=>DeviceList.Local.GetHidDevices()
  .Where(d=>d.VendorID==0x03f0&&d.ProductID==0x0591&&HyperXRgbPackets.Matches(d.VendorID,d.ProductID,d.DevicePath,d.GetMaxFeatureReportLength()))
  .Select(d=>new HyperXRgbDevice(d.DevicePath)).Distinct().ToArray();
 bool HyperXRgbConflict()=>VendorProcesses().Any(v=>new[]{"ngenuity","hyperx","signalrgb","openrgb"}.Any(t=>v.Contains(t,StringComparison.OrdinalIgnoreCase)));
 async void ScanHyperXRgb(object sender,RoutedEventArgs e){
  if(hyperXRgbScan||hyperXRgbStop!=null)return;
  hyperXRgbScan=true;HyperXRgbStatus.Text="Scanning exact supported interface...";
  try{
   var devices=await Task.Run(DiscoverHyperXRgb);
   HyperXRgbDevices.ItemsSource=devices;HyperXRgbDevices.SelectedIndex=devices.Length==1?0:-1;
   HyperXRgbStatus.Text=devices.Length==0?"No supported 03F0:0591 MI_00 with 65-byte feature reports. Other models remain diagnostics-only.":$"{devices.Length} matching interface(s). Select your keyboard. Windows may block feature access.";
  }catch(Exception ex){HyperXRgbStatus.Text=ex.Message;}finally{hyperXRgbScan=false;}
 }
 async void StartHyperXRgb(object sender,RoutedEventArgs e){
  if(hyperXRgbStop!=null||hyperXRgbScan||rgbBusy||universalStop!=null||chromaBusy||chromaSession!=null||wledBusy||lifecycleClosing)return;
  if(HyperXRgbDevices.SelectedItem is not HyperXRgbDevice selected){HyperXRgbStatus.Text="Scan and select the supported keyboard first.";return;}
  try{
   ReadLighting();
   if(HyperXRgbConflict())throw new InvalidOperationException("Close NGENUITY and competing RGB software first, and disable competing Windows lighting for this keyboard.");
   if(MessageBox.Show("Start experimental direct-mode RGB on the selected Alloy Origins? This protocol is documented on Linux; Windows access and physical lighting are unverified. Stop releases the handle; if lighting does not recover, unplug/reconnect the keyboard or restore in NGENUITY. No USB reset or onboard save is performed.","HyperX native RGB",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   using var stop=new CancellationTokenSource();hyperXRgbStop=stop;rgbBusy=true;
   HidStream? stream=null;
   HyperXRgbDevices.IsEnabled=false;
   try{
    DisarmReservation();
    stream=await Task.Run(()=>{
     if(HyperXRgbConflict())throw new InvalidOperationException("Competing controller detected.");
     var matches=DeviceList.Local.GetHidDevices().Where(d=>d.DevicePath==selected.Path&&HyperXRgbPackets.Matches(d.VendorID,d.ProductID,d.DevicePath,d.GetMaxFeatureReportLength())).ToArray();
     if(matches.Length!=1||!matches[0].TryOpen(out var handle))throw new InvalidOperationException("Windows denied HID access or device changed. No write sent; use Windows RGB if supported.");
     handle.WriteTimeout=1000;return handle;
    },stop.Token);
    var clock=Stopwatch.StartNew();
    while(!stop.IsCancellationRequested&&!hardwareClosed&&!lifecycleClosing){
     if(HyperXRgbConflict())throw new InvalidOperationException("Competing RGB controller detected.");
     LightingProfile profile;
     try{profile=ReadLiveLighting();}catch(FormatException){HyperXRgbStatus.Text="Enter #RRGGBB; previous frame held.";await Task.Delay(200,stop.Token);continue;}
     var time=clock.Elapsed.TotalSeconds;var level=ReactiveLevel(profile);
     var frame=HyperXRgbPackets.Frame(i=>{
      var phase=profile.Effect==2?i*1000.0/(HyperXRgbPackets.LedCount*Math.Max(1,profile.Speed)):0;
      var hex=profile.Effect is 6 or 7?SakuraPattern.Hex(i,HyperXRgbPackets.LedCount,time,profile.Speed,profile.Brightness,true):LiveColor(profile.Hex,profile.Effect==2?1:profile.Effect,profile.Brightness,profile.Speed,time+phase,level);
      var rgb=LightingColor.Rgb(ScreenSaverFrameColor(hex));return ((byte)rgb[0],(byte)rgb[1],(byte)rgb[2]);
     });
     var handle=stream!;
     await Task.Run(()=>{
      stop.Token.ThrowIfCancellationRequested();
      if(HyperXRgbConflict())throw new InvalidOperationException("Competing RGB controller detected.");
      foreach(var report in frame){stop.Token.ThrowIfCancellationRequested();handle.SetFeature(report);}
     },stop.Token);
     HyperXRgbStatus.Text="107 LED positions streamed; verify physical lighting. Stop to release control.";
     await Task.Delay(200,stop.Token);
    }
    HyperXRgbStatus.Text="Stopped; restore through NGENUITY or reconnect if required.";
   }finally{stream?.Dispose();hyperXRgbStop=null;rgbBusy=false;HyperXRgbDevices.IsEnabled=true;}
  }catch(OperationCanceledException){HyperXRgbStatus.Text="Stopped; restore through NGENUITY or reconnect if required.";}
  catch(Exception ex){HyperXRgbStatus.Text="Stopped: "+ex.Message+" No automatic retry.";}
 }
 void StopHyperXRgb(object sender,RoutedEventArgs e)=>hyperXRgbStop?.Cancel();
}
