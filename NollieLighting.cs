using HidSharp;
using System.Diagnostics;
using System.Windows;
namespace Bdm;
internal sealed record NollieDevice(HidDevice Device,string Name,int Channels,int Capacity,int Interface){
 public override string ToString()=>Name+$" ({Device.VendorID:X4}:{Device.ProductID:X4})"+(Channels==0?" · detection only":"");
 internal static NollieDevice? Describe(HidDevice d){
  var (v,p)=(d.VendorID,d.ProductID);
  return (v,p) switch{
   (0x16D2,0x1F01)=>new(d,"Nollie 8 v2",8,126,0),
   (0x16D5,0x2A08)=>new(d,"Nollie 8 OS2",8,126,2),
   (0x16D2 or 0x16D5,0x1F11)=>new(d,"Nollie 1",1,630,0),
   (0x3061 or 0x16D5,0x4716) or (0x16D5,0x2A16)=>new(d,"Nollie 16 v3",16,256,0),
   (0x3061 or 0x16D5,0x4714) or (0x16D5,0x2A32)=>new(d,"Nollie 32 (ARGB outputs)",20,256,0),
   (0x3061,0x4711)=>new(d,"Nollie 4",0,0,3),
   (0x3061,0x4712)=>new(d,"Nollie 8 Youth",0,0,3),
   (0x16D1 or 0x16D2 or 0x16D3 or 0x16D5,_)=>new(d,"Nollie / OEM candidate",0,0,0),
   _=>null
  };
 }
 internal bool InterfaceMatches(){
  string path=Device.DevicePath.ToLowerInvariant();
  return path.Contains($"&mi_{Interface:x2}")||(Interface==0&&!path.Contains("&mi_"));
 }
 internal static NollieDevice[] Discover()=>DeviceList.Local.GetHidDevices().Select(Describe).OfType<NollieDevice>().Where(x=>x.Channels==0||x.InterfaceMatches()&&x.Device.GetMaxOutputReportLength()==(x.Channels>=16?1024:65)).ToArray();
}
public partial class MainWindow {
 CancellationTokenSource? nollieStop;
 bool nollieDiscovering;
 async void ScanNollie(object sender,RoutedEventArgs e){
  if(nollieStop!=null||nollieDiscovering)return;nollieDiscovering=true;
  try{var devices=await Task.Run(NollieDevice.Discover);NollieDevices.ItemsSource=devices;NollieDevices.SelectedIndex=devices.Length>0?0:-1;NollieStatus.Text=devices.Length==0?"No Nollie HID devices.":"Select hub and enter connected LED counts.";}
  catch(Exception ex){NollieStatus.Text=ex.Message;}finally{nollieDiscovering=false;}
 }
 async void StartNollie(object sender,RoutedEventArgs e){
  if(nollieStop!=null||nollieDiscovering||rgbBusy||universalStop!=null||wledBusy)return;
  if(NollieDevices.SelectedItem is not NollieDevice chosen||chosen.Channels==0){NollieStatus.Text="This model has no verified write protocol in BDM.";return;}
  try{
   var counts=NollieCounts.Text.Split(',').Select(s=>int.Parse(s.Trim())).ToArray();NolliePackets.Validate(chosen.Channels,chosen.Capacity,counts);
   ReadLighting();
   if(VendorProcesses().Any(v=>v.Contains("signalrgb",StringComparison.OrdinalIgnoreCase)||v.Contains("nollie",StringComparison.OrdinalIgnoreCase)||v.Contains("openrgb",StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Close other RGB controllers.");
   if(System.Windows.MessageBox.Show("Start direct USB lighting on configured outputs? Close all other software controlling the hub. Use exact LED counts already configured in hub firmware. Brightness limited to 50%. Stop may leave last color.","Nollie",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   using var stop=new CancellationTokenSource();nollieStop=stop;rgbBusy=true;
   HidStream? stream=null;
   try{
    stream=await Task.Run(()=>{
     var matching=NollieDevice.Discover().Where(x=>x.Channels>0&&x.Device.DevicePath==chosen.Device.DevicePath).ToArray();
     if(matching.Length!=1||!matching[0].Device.TryOpen(out var handle))throw new InvalidOperationException("Hub unavailable or interface changed.");
     handle.WriteTimeout=1000;return handle;
    });
    var clock=Stopwatch.StartNew();var initialVendors=VendorProcesses().ToHashSet(StringComparer.OrdinalIgnoreCase);
    while(!stop.IsCancellationRequested&&!hardwareClosed){
     if(VendorProcesses().Any(v=>!initialVendors.Contains(v)))throw new InvalidOperationException("New competing RGB software.");
     LightingProfile profile;try{profile=ReadLiveLighting();}catch(FormatException){NollieStatus.Text="Enter #RRGGBB; previous frame held.";await Task.Delay(200,stop.Token);continue;}double reactive=ReactiveLevel(profile),time=clock.Elapsed.TotalSeconds;
     var handle=stream!;
     await Task.Run(()=>{
      (byte R,byte G,byte B) Color(int ch,int l){
       double phase=profile.Effect==2?l/(double)Math.Max(1,counts[ch])*1000/Math.Max(1,profile.Speed):0;
       var rgb=LightingColor.Rgb(ScreenSaverFrameColor(profile.Effect is 6 or 7?SakuraPattern.Hex(l,counts[ch],time+ch*0.37,profile.Speed,Math.Min(50,profile.Brightness),true):LiveColor(profile.Hex,profile.Effect==2?1:profile.Effect,Math.Min(50,profile.Brightness),profile.Speed,time+phase,reactive)));
       return ((byte)rgb[0],(byte)rgb[1],(byte)rgb[2]);
      }
      var reports=chosen.Channels>=16?NolliePackets.Gen2(chosen.Channels,counts,chosen.Device.VendorID==0x16D5,Color):NolliePackets.Gen1(chosen.Channels,chosen.Capacity,counts,Color);
      int previous=-1;
      foreach(var report in reports){
       stop.Token.ThrowIfCancellationRequested();
       if(chosen.Channels==20&&chosen.Device.VendorID==0x3061&&previous>=0&&previous<16&&report[1]>=16)Thread.Sleep(8);
       handle.Write(report,0,report.Length);previous=report[1];
      }
     },stop.Token);
     NollieStatus.Text="Streaming USB RGB · verify on hardware.";
     await Task.Delay(200,stop.Token);
    }
   }finally{stream?.Dispose();nollieStop=null;rgbBusy=false;}
  }catch(OperationCanceledException){NollieStatus.Text="Stopped.";}
  catch(Exception ex){NollieStatus.Text="Nollie stopped: "+ex.Message;}
 }
 void StopNollie(object sender,RoutedEventArgs e)=>nollieStop?.Cancel();
}
