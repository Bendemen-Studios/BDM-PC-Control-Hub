using System.Windows;
using System.Diagnostics;
using System.Globalization;
namespace Bdm;
public partial class MainWindow {
 CancellationTokenSource? liveRgbStop;
 bool liveRgbClosing;
 async void StartLiveRgb(object sender,RoutedEventArgs e)=>await RunLiveRgb(false);
 async Task RunLiveRgb(bool automatic){
  if(SignalRunning()){RgbStatus.Text="Close SignalRGB first.";return;}
  if(rgbBusy||universalStop!=null||wledBusy)return;
  rgbBusy=true; RgbApply.IsEnabled=false; RgbDiscover.IsEnabled=false; RgbLiveStart.IsEnabled=false;
  try{
   if(RgbExclusive.IsChecked!=true)throw new InvalidOperationException("Confirm exclusive access to selected devices. Vendor applications may remain running.");
   var profile=ReadLighting();
   if(profile.Effect==2)throw new InvalidOperationException("Wave is preview-only until per-LED addressing is supported.");
   var indices=RgbLiveIndices.Text.Split(',').Select(s=>int.Parse(s.Trim(),CultureInfo.InvariantCulture)).Distinct().ToArray();
   if(indices.Length==0||indices.Length>8||indices.Any(i=>i<0||i>255))throw new FormatException("Select 1–8 device indices.");
   var listing=await RunLightingCommand("--list-devices");
   if(string.IsNullOrWhiteSpace(RgbDevices.Text)||listing.Trim()!=RgbDevices.Text.Trim()||indices.Any(i=>!System.Text.RegularExpressions.Regex.IsMatch(listing,@"(?m)^\s*"+i+@":\s*\S")))throw new InvalidOperationException("Discover devices again and verify indices.");
   if(!automatic && System.Windows.MessageBox.Show("Start slow synchronized color updates on selected devices? Confirm no other controller, including Dynamic Lighting, owns them. Stop leaves the last color; restore through vendor software.","Experimental live RGB",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   if(liveRgbClosing || (automatic && !AutoReservationValid(indices)))return;
   var initialVendors=VendorProcesses().ToHashSet(StringComparer.OrdinalIgnoreCase); using var stop=new CancellationTokenSource();liveRgbStop=stop;var clock=Stopwatch.StartNew();
   while(!stop.IsCancellationRequested&&!liveRgbClosing){
    if(SignalRunning())throw new InvalidOperationException("SignalRGB started; stopping live RGB.");
    if(RgbExclusive.IsChecked!=true||(automatic&&!AutoReservationValid(indices))||VendorProcesses().Any(v=>!initialVendors.Contains(v)))throw new InvalidOperationException("Control permission changed or new vendor process detected; stopped.");
    var current=await RunLightingCommand("--list-devices");
    if(current.Trim()!=listing.Trim())throw new InvalidOperationException("Device listing changed; stopped.");
    if(stop.IsCancellationRequested||liveRgbClosing)break;
    if(RgbExclusive.IsChecked!=true||(automatic&&!AutoReservationValid(indices))||VendorProcesses().Any(v=>!initialVendors.Contains(v)))throw new InvalidOperationException("Control permission changed or new vendor process detected; stopped.");
    var color=LiveColor(profile.Hex,profile.Effect,profile.Brightness,profile.Speed,clock.Elapsed.TotalSeconds,ReactiveLevel(profile));if(profile.Effect!=0)color=ScreenSaverFrameColor(color);
    lastRgbWrite=DateTime.UtcNow;
    foreach(var index in indices){
     if(stop.IsCancellationRequested||liveRgbClosing)break;
     if(RgbExclusive.IsChecked!=true||(automatic&&!AutoReservationValid(indices))||VendorProcesses().Any(v=>!initialVendors.Contains(v)))throw new InvalidOperationException("Control permission changed or new vendor process detected; stopped.");
     try{await RunLightingCommand("--device",index.ToString(CultureInfo.InvariantCulture),"--mode","static","--color",color);}catch(InvalidOperationException){if(!await ResolveRgbConflict()||stop.IsCancellationRequested||liveRgbClosing||RgbExclusive.IsChecked!=true||(automatic&&!AutoReservationValid(indices)))throw; await Task.Delay(3000,stop.Token); if((await RunLightingCommand("--list-devices")).Trim()!=listing.Trim()||VendorProcesses().Any(v=>!initialVendors.Contains(v))||stop.IsCancellationRequested||RgbExclusive.IsChecked!=true)throw; await RunLightingCommand("--device",index.ToString(CultureInfo.InvariantCulture),"--mode","static","--color",color);}
     await Task.Delay(TimeSpan.FromSeconds(3),stop.Token);
    }
    if(liveRgbClosing)break;
    RgbStatus.Text="Live RGB: "+color+". Slow synchronized updates; stop to release control.";
    if(profile.Effect==0)break;
    await Task.Delay(TimeSpan.FromSeconds(3),stop.Token);
   }
  }catch(OperationCanceledException){if(!liveRgbClosing)RgbStatus.Text="Live RGB stopped or client timed out.";}
  catch(Exception ex){if(!liveRgbClosing)RgbStatus.Text="Live RGB stopped: "+ex.Message;}
  finally{liveRgbStop=null;rgbBusy=false;if(!liveRgbClosing){RgbApply.IsEnabled=true;RgbDiscover.IsEnabled=true;RgbLiveStart.IsEnabled=true;RgbExclusive.IsChecked=false;}}
 }
 void StopLiveRgb(object sender,RoutedEventArgs e){liveRgbStop?.Cancel();RgbExclusive.IsChecked=false;RgbStatus.Text="Stopping RGB; last color may remain.";}
 static string LiveColor(string hex,int effect,int brightness,int speed,double seconds,double reactive=0){
  if(effect is 6 or 7)return SakuraPattern.Hex(0,1,seconds,speed,brightness,true);
  if(effect==0)return LightingColor.Static(hex,brightness);
  var n=uint.Parse(hex.AsSpan(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture);double r=(n>>16)&255,g=(n>>8)&255,b=n&255;double gain=brightness/100.0;double t=seconds*speed/1000.0;
  if(effect==1){r=127.5*(1+Math.Cos(t*2*Math.PI));g=127.5*(1+Math.Cos((t-1.0/3)*2*Math.PI));b=127.5*(1+Math.Cos((t-2.0/3)*2*Math.PI));}
  if(effect==3)gain*=0.15+0.85*(1+Math.Sin(t*2*Math.PI))/2;
  if(effect>=4)gain*=reactive;
  return $"{(byte)(r*gain):X2}{(byte)(g*gain):X2}{(byte)(b*gain):X2}";
 }
}
