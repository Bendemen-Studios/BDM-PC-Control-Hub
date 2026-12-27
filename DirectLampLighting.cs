using Windows.Devices.Enumeration;
using Windows.Devices.Lights;
using Windows.Foundation.Metadata;
using System.Diagnostics;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 sealed record DirectLamp(string Id,string Name){public override string ToString()=>Name;}
 CancellationTokenSource? directLampStop;
 bool directLampScan;
 async void ScanDirectLamps(object sender,RoutedEventArgs e){
  if(directLampScan||directLampStop!=null)return;directLampScan=true;
  try{
   var devices=await DeviceInformation.FindAllAsync(LampArray.GetDeviceSelector());
   var list=devices.Select(d=>new DirectLamp(d.Id,string.IsNullOrWhiteSpace(d.Name)?"RGB device":d.Name)).ToArray();
   DirectLampDevices.ItemsSource=list;DirectLampDevices.SelectedIndex=list.Length>0?0:-1;DirectLampStatus.Text=list.Length>0?$"{list.Length} Windows RGB devices.":"No Windows Dynamic Lighting devices.";
  }catch(Exception ex){DirectLampStatus.Text="Windows lighting unavailable: "+ex.Message;}finally{directLampScan=false;}
 }
 async void StartDirectSakura(object sender,RoutedEventArgs e){
  if(directLampStop!=null||directLampScan||rgbBusy||universalStop!=null||wledBusy||chromaBusy||chromaSession!=null)return;
  if(DirectLampDevices.SelectedItem is not DirectLamp device){DirectLampStatus.Text="Scan and select a device.";return;}
  if(MessageBox.Show("Apply Sakura to the selected Windows lighting device? Allow BDM in Windows Dynamic Lighting and avoid competing RGB control.","Direct RGB",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  using var stop=new CancellationTokenSource();directLampStop=stop;rgbBusy=true;
  try{
   RgbEffect.SelectedIndex=6;
   var lamp=await LampArray.FromIdAsync(device.Id);
   if(lamp==null||lamp.LampCount<1||lamp.LampCount>4096)throw new InvalidOperationException("Device unavailable or invalid LED count.");
   int[] indices=Enumerable.Range(0,lamp.LampCount).ToArray();var colors=new global::Windows.UI.Color[indices.Length];
   var stopwatch=Stopwatch.StartNew();
   var delay=TimeSpan.FromMilliseconds(Math.Max(100,lamp.MinUpdateInterval.TotalMilliseconds));
   bool hasAvailability=ApiInformation.IsPropertyPresent("Windows.Devices.Lights.LampArray","IsAvailable");
   while(!stop.IsCancellationRequested&&!hardwareClosed){
    if(DirectLampDevices.SelectedItem is not DirectLamp current||current.Id!=device.Id)throw new InvalidOperationException("Device selection changed.");
    if(!lamp.IsConnected||!lamp.IsEnabled||(hasAvailability&&!lamp.IsAvailable))throw new InvalidOperationException("Windows lighting access unavailable. Check Dynamic Lighting settings.");
    int speed=(int)RgbSpeed.Value,brightness=(int)RgbBrightness.Value;
    for(int i=0;i<indices.Length;i++){var v=Convert.ToByte(SakuraPattern.Hex(i,indices.Length,stopwatch.Elapsed.TotalSeconds,speed,brightness)[..2],16);colors[i]=new global::Windows.UI.Color{A=255,R=v,G=v,B=v};}
    lamp.SetColorsForIndices(colors,indices);
    DirectLampStatus.Text=$"Sakura · {device.Name} · {indices.Length} LEDs";
    await Task.Delay(delay,stop.Token);
   }
  }catch(OperationCanceledException){DirectLampStatus.Text="Stopped; Windows manages lighting.";}
  catch(Exception ex){DirectLampStatus.Text=ex.Message;}
  finally{directLampStop=null;rgbBusy=false;}
 }
 void StopDirectSakura(object sender,RoutedEventArgs e){directLampStop?.Cancel();universalStop?.Cancel();}
 void StartChromaSakura(object sender,RoutedEventArgs e){
  if(rgbBusy||directLampStop!=null||universalStop!=null||chromaSession!=null)return;
  RgbEffect.SelectedIndex=6;SyncWled.IsChecked=false;SyncChroma.IsChecked=true;StartUniversalSync(sender,e);
 }
}
