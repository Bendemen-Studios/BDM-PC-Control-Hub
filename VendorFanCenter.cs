using HidSharp;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows;
namespace Bdm;
internal sealed record VendorUsbFan(HidDevice Device,bool Tt){
 public override string ToString()=>$"{(Tt?"Thermaltake Riing Plus":"Lian Li UNI")} · {Device.VendorID:X4}:{Device.ProductID:X4} · {Device.DevicePath.Split('#').Skip(2).FirstOrDefault()}";
 internal static VendorUsbFan[] Discover()=>DeviceList.Local.GetHidDevices().Where(d=>
  (d.VendorID==0x264a&&d.ProductID>=0x1fa5&&d.ProductID<=0x1fb5&&d.GetMaxInputReportLength()==65&&d.GetMaxOutputReportLength()==65)
  ||(d.VendorID==0x0cf2&&VendorFanPackets.LiKnown(d.ProductID)&&d.DevicePath.Contains("&mi_01",StringComparison.OrdinalIgnoreCase)&&d.GetMaxInputReportLength()==65&&d.GetMaxFeatureReportLength()==65)
 ).Select(d=>new VendorUsbFan(d,d.VendorID==0x264a)).ToArray();
}
public partial class MainWindow {
 CancellationTokenSource? vendorFanStop;
 Task? vendorFanOperation;
 bool vendorFanScan;
 [DllImport("hid.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetInputReport(SafeFileHandle h,byte[] buffer,int length);
 static void LiFeature(SafeFileHandle h,byte[] p){if(!HidD_SetFeature(h,p,p.Length))throw new InvalidOperationException("UNI feature report rejected.");Thread.Sleep(20);}
 static int LiRead(SafeFileHandle h,int pid,int port){LiFeature(h,VendorFanPackets.LiRead());var p=VendorFanPackets.Packet(65,0xe0);if(!HidD_GetInputReport(h,p,p.Length))throw new InvalidOperationException("UNI read failed.");return VendorFanPackets.LiRpm(p,pid,port);}
 static byte[] TtExchange(HidStream h,byte[] p){h.Write(p,0,p.Length);var reply=new byte[65];int n=h.Read(reply,0,reply.Length);if(n!=65)throw new InvalidOperationException("Incomplete USB reply.");return reply;}
 static void TtAck(HidStream h,byte[] p){var reply=TtExchange(h,p);if(!VendorFanPackets.TtAck(reply,p[1],p[2]))throw new InvalidOperationException("Thermaltake rejected command.");}
 static HidStream OpenVendorStream(VendorUsbFan d){if(!d.Device.TryOpen(out var h))throw new InvalidOperationException("USB interface unavailable.");h.ReadTimeout=800;h.WriteTimeout=800;return h;}
 static SafeFileHandle OpenVendorHandle(VendorUsbFan d){var h=CreateFileW(d.Device.DevicePath,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);if(h.IsInvalid){h.Dispose();throw new InvalidOperationException("USB interface unavailable.");}return h;}
 static VendorUsbFan RecheckVendor(VendorUsbFan d)=>VendorUsbFan.Discover().Single(x=>x.Device.DevicePath==d.Device.DevicePath);
 void VerifyVendorExclusive(){if(VendorProcesses().Any(v=>new[]{"tt rgb","tt rgb plus","ttrgb","thermaltake","l-connect","lconnect","signalrgb","openrgb","fancontrol"}.Any(t=>v.Contains(t,StringComparison.OrdinalIgnoreCase))))throw new InvalidOperationException("Close other fan/RGB software first.");}
 async void ScanVendorFans(object sender,RoutedEventArgs e){
  if(vendorFanStop!=null||vendorFanScan)return;vendorFanScan=true;
  try{var devices=await Task.Run(VendorUsbFan.Discover);VendorFanDevices.ItemsSource=devices;VendorFanDevices.SelectedIndex=devices.Length>0?0:-1;VendorFanStatus.Text=$"{devices.Length} supported USB interfaces.";}
  catch(Exception ex){VendorFanStatus.Text=ex.Message;}finally{vendorFanScan=false;}
 }
 VendorUsbFan SelectedVendor()=>VendorFanDevices.SelectedItem as VendorUsbFan??throw new InvalidOperationException("Scan and select a USB hub.");
 int SelectedVendorPort(VendorUsbFan d){int p=int.Parse(VendorFanPort.Text);if(p<1||p>(d.Tt?5:4))throw new FormatException("Invalid case fan port.");return p;}
 async void ReadVendorFans(object sender,RoutedEventArgs e){
  if(vendorFanScan||vendorFanStop!=null)return;
  try{var d=SelectedVendor();int port=SelectedVendorPort(d);VerifyVendorExclusive();vendorFanScan=true;
   VendorFanStatus.Text=await Task.Run(()=>{var chosen=RecheckVendor(d);if(chosen.Tt){using var h=OpenVendorStream(chosen);TtAck(h,VendorFanPackets.TtInit());var s=VendorFanPackets.TtStatus(TtExchange(h,VendorFanPackets.TtRead(port)),port);return $"{s.Rpm} RPM · {s.Duty}%";}using var li=OpenVendorHandle(chosen);return $"{LiRead(li,chosen.Device.ProductID,port)} RPM";});
  }catch(Exception ex){VendorFanStatus.Text=ex.Message;}finally{vendorFanScan=false;}
 }
 async void BoostVendorFan(object sender,RoutedEventArgs e){
  if(vendorFanStop!=null||vendorFanScan||rgbBusy)return;
  try{
   var d=SelectedVendor();int port=SelectedVendorPort(d);VerifyVendorExclusive();
   if(VendorFanCase.IsChecked!=true||(!d.Tt&&VendorPwmSync.IsChecked!=true))throw new InvalidOperationException("Confirm case fan and, for UNI, active motherboard PWM.");
   if(MessageBox.Show("Test only a case fan at 100% for 30 seconds. Thermaltake restores previous duty; UNI returns to motherboard PWM. If USB fails, verify using vendor software. Continue?","Fan boost",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   using var stop=new CancellationTokenSource();vendorFanStop=stop;rgbBusy=true;
   VendorFanStatus.Text="Boost in progress.";
   vendorFanOperation=Task.Run(()=>{
    VerifyVendorExclusive();var chosen=RecheckVendor(d);
    if(chosen.Tt){using var h=OpenVendorStream(chosen);TtAck(h,VendorFanPackets.TtInit());var initial=VendorFanPackets.TtStatus(TtExchange(h,VendorFanPackets.TtRead(port)),port);
     if(initial.Rpm<=0||initial.Duty<20||initial.Duty>100)throw new InvalidOperationException("No safe starting fan duty.");
     try{TtAck(h,VendorFanPackets.TtSpeed(port,100));stop.Token.WaitHandle.WaitOne(30000);}
     finally{TtAck(h,VendorFanPackets.TtSpeed(port,initial.Duty));var actual=VendorFanPackets.TtStatus(TtExchange(h,VendorFanPackets.TtRead(port)),port);if(actual.Duty!=initial.Duty)throw new InvalidOperationException("Restore readback mismatch.");}
    }else{using var li=OpenVendorHandle(chosen);int pid=chosen.Device.ProductID; if(LiRead(li,pid,port)<=0)throw new InvalidOperationException("No valid running fan RPM.");
     try{LiFeature(li,VendorFanPackets.LiSpeed(port));LiFeature(li,VendorFanPackets.LiMode(pid,port,false));stop.Token.WaitHandle.WaitOne(30000);}
     finally{LiFeature(li,VendorFanPackets.LiMode(pid,port,true));}
    }
   });
   await vendorFanOperation;VendorFanStatus.Text=d.Tt?"Original duty restored (readback).":"PWM sync restored; verify on hardware.";
  }catch(Exception ex){VendorFanStatus.Text=ex.Message+" · Verify fan speed in vendor software.";}
  finally{vendorFanStop=null;vendorFanOperation=null;rgbBusy=false;VendorFanCase.IsChecked=false;VendorPwmSync.IsChecked=false;}
 }
 bool studioVendorRgbActive;
 async void StartVendorRgb(object sender,RoutedEventArgs e){
  if(vendorFanStop!=null||vendorFanScan||rgbBusy||universalStop!=null||wledBusy)return;
  try{
   var d=SelectedVendor();int port=SelectedVendorPort(d),count=int.Parse(VendorFanLeds.Text);int zone=d.Tt?0:int.Parse(VendorRgbZone.Text)-1;
   if(d.Tt?(count<1||count>20):(d.Device.ProductID!=0xa102||d.Device.GetMaxOutputReportLength()!=353||count<1||count>96||zone<0||zone>7))throw new InvalidOperationException("RGB unsupported for this model / LED count.");
   VerifyVendorExclusive();var profile=ReadLighting();if(profile.Effect is 4 or 5)throw new InvalidOperationException("Audio reactive USB streaming is not supported on these hubs yet.");
   if(MessageBox.Show("Confirm exact LED count and zone; disable competing RGB and motherboard ARGB sync. Stop leaves the last frame.","USB RGB",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   using var stop=new CancellationTokenSource();vendorFanStop=stop;rgbBusy=true;studioVendorRgbActive=true;VendorFanStatus.Text="USB lighting active.";
   vendorFanOperation=Task.Run(()=>{
    var chosen=RecheckVendor(d);using var h=OpenVendorStream(chosen);using var li=chosen.Tt?null:OpenVendorHandle(chosen);
    if(chosen.Tt)TtAck(h,VendorFanPackets.TtInit());var clock=Stopwatch.StartNew();
    do{
     VerifyVendorExclusive();double seconds=clock.Elapsed.TotalSeconds;
     (byte R,byte G,byte B) Color(int i){var hex=profile.Effect is 6 or 7?SakuraPattern.Hex(i,count,seconds,profile.Speed,Math.Min(50,profile.Brightness),true):LiveColor(profile.Hex,profile.Effect==2?1:profile.Effect,Math.Min(50,profile.Brightness),profile.Speed,seconds+(profile.Effect==2?(double)i/count:0),0);var rgb=LightingColor.Rgb(profile.Effect==0?hex:ScreenSaverFrameColor(hex));return ((byte)rgb[0],(byte)rgb[1],(byte)rgb[2]);}
     if(chosen.Tt)TtAck(h,VendorFanPackets.TtRgb(port,count,Color));
     else{var frame=VendorFanPackets.Packet(353,0xe0,(byte)(0x30+zone));for(int i=0;i<count;i++){var c=Color(i);frame[2+3*i]=c.R;frame[3+3*i]=c.B;frame[4+3*i]=c.G;}h.Write(frame,0,frame.Length);LiFeature(li!,VendorFanPackets.Packet(65,0xe0,(byte)(0x10+zone),1,0,0,0));}
    }while(profile.Effect!=0&&!stop.Token.WaitHandle.WaitOne(250));
   });await vendorFanOperation;VendorFanStatus.Text="RGB stopped · last color remains.";
  }catch(Exception ex){VendorFanStatus.Text=ex.Message;}
  finally{studioVendorRgbActive=false;vendorFanStop=null;vendorFanOperation=null;rgbBusy=false;}
 }
 void StopVendorFan(object sender,RoutedEventArgs e)=>vendorFanStop?.Cancel();
 void ShutdownVendorFans(){vendorFanStop?.Cancel();try{vendorFanOperation?.Wait(2500);}catch{}}
}
