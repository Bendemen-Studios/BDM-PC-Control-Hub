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
 async void StartDirectSakura(object sender,RoutedEventArgs e)=>await StartDirectEffect(6);
 async void StartDirectWhite(object sender,RoutedEventArgs e)=>await StartDirectEffect(0);
 async void StartDirectBlack(object sender,RoutedEventArgs e)=>await StartDirectEffect(-1);
 async Task StartDirectEffect(int effect){
  if(directLampStop!=null||directLampScan||rgbBusy||universalStop!=null||wledBusy||chromaBusy||chromaSession!=null)return;
  var devices=DirectLampAll.IsChecked==true?(DirectLampDevices.ItemsSource as IEnumerable<DirectLamp>)?.ToArray()??Array.Empty<DirectLamp>():DirectLampDevices.SelectedItem is DirectLamp device?new[]{device}:Array.Empty<DirectLamp>();
  if(devices.Length==0){DirectLampStatus.Text="Scan and select devices.";return;}
  if(MessageBox.Show($"Apply lighting to {devices.Length} Windows RGB device(s)? Allow BDM in Windows Dynamic Lighting and avoid competing RGB control.","Direct RGB",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  using var stop=new CancellationTokenSource();directLampStop=stop;rgbBusy=true;
  try{
   RgbEffect.SelectedIndex=effect==6?6:0;
   var lamps=new List<(DirectLamp Device,LampArray Lamp,int[] Indices,global::Windows.UI.Color[] Colors)>();
   bool hasAvailability=ApiInformation.IsPropertyPresent("Windows.Devices.Lights.LampArray","IsAvailable");
   foreach(var d in devices){
    stop.Token.ThrowIfCancellationRequested();
    var lamp=await LampArray.FromIdAsync(d.Id);
    if(lamp==null||lamp.LampCount<1||lamp.LampCount>4096||!lamp.IsConnected||!lamp.IsEnabled||(hasAvailability&&!lamp.IsAvailable))throw new InvalidOperationException("Lighting access unavailable: "+d.Name);
    lamps.Add((d,lamp,Enumerable.Range(0,lamp.LampCount).ToArray(),new global::Windows.UI.Color[lamp.LampCount]));
   }
   var stopwatch=Stopwatch.StartNew();
   var delay=TimeSpan.FromMilliseconds(Math.Max(100,lamps.Max(x=>x.Lamp.MinUpdateInterval.TotalMilliseconds)));
   while(!stop.IsCancellationRequested&&!hardwareClosed){
    int speed=(int)RgbSpeed.Value,brightness=(int)RgbBrightness.Value;
    foreach(var item in lamps){
     var lamp=item.Lamp;
     if(!lamp.IsConnected||!lamp.IsEnabled||(hasAvailability&&!lamp.IsAvailable))throw new InvalidOperationException("Lighting access lost: "+item.Device.Name);
     for(int i=0;i<item.Indices.Length;i++){
      byte v=effect==6?Convert.ToByte(SakuraPattern.Hex(i,item.Indices.Length,stopwatch.Elapsed.TotalSeconds,speed,brightness)[..2],16):effect==0?(byte)255:(byte)0;
      item.Colors[i]=new global::Windows.UI.Color{A=255,R=v,G=v,B=v};
     }
     lamp.SetColorsForIndices(item.Colors,item.Indices);
    }
    DirectLampStatus.Text=$"{(effect==6?"Sakura":effect==0?"White":"Off")} · {lamps.Count} device(s) · {lamps.Sum(x=>x.Indices.Length)} LEDs";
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
