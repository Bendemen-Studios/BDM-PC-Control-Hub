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
 async void ScanDirectLamps(object sender,RoutedEventArgs e)=>await DiscoverDirectLamps();
 async Task<DirectLamp[]> DiscoverDirectLamps(){
  if(directLampScan||directLampStop!=null)return Array.Empty<DirectLamp>();directLampScan=true;
  DirectLampStatus.Text="Scanning compatible Windows lighting devices…";
  try{
   var devices=await DeviceInformation.FindAllAsync(LampArray.GetDeviceSelector());
   var list=devices.Select(d=>new DirectLamp(d.Id,string.IsNullOrWhiteSpace(d.Name)?"RGB device":d.Name)).ToArray();
   DirectLampDevices.ItemsSource=list;DirectLampDevices.SelectedIndex=list.Length>0?0:-1;
   DirectLampStatus.Text=list.Length>0?$"{list.Length} Windows RGB device(s).":"No Windows RGB device. Try Razer Chroma or a supported USB controller; check Windows Dynamic Lighting settings.";
   return list;
  }catch(Exception ex){DirectLampStatus.Text="Windows lighting unavailable: "+ex.Message;return Array.Empty<DirectLamp>();}finally{directLampScan=false;}
 }
 async void StartDirectSakura(object sender,RoutedEventArgs e){RgbEffect.SelectedIndex=6;await StartDirectEffect();}
 async void StartDirectWhite(object sender,RoutedEventArgs e){RgbHex.Text="#FFFFFF";RgbBrightness.Value=100;RgbEffect.SelectedIndex=0;await StartDirectEffect();}
 async void StartDirectBlack(object sender,RoutedEventArgs e){RgbHex.Text="#000000";RgbEffect.SelectedIndex=0;await StartDirectEffect();}
 async void StartDirectSelected(object sender,RoutedEventArgs e)=>await StartDirectEffect();
 async Task StartDirectEffect(){
  if(SignalRunning()){DirectLampStatus.Text="Close SignalRGB first.";return;}
  if(directLampStop!=null){DirectLampStatus.Text="Updating active Windows RGB.";return;}
  if(directLampScan||rgbBusy||universalStop!=null||wledBusy||chromaBusy||chromaSession!=null){DirectLampStatus.Text="Stop active lighting before applying a new backend.";return;}
  if(DirectLampDevices.Items.Count==0)await DiscoverDirectLamps();
  if(directLampStop!=null||directLampScan||rgbBusy||universalStop!=null||wledBusy||chromaBusy||chromaSession!=null)return;
  var devices=DirectLampAll.IsChecked==true?(DirectLampDevices.ItemsSource as IEnumerable<DirectLamp>)?.ToArray()??Array.Empty<DirectLamp>():DirectLampDevices.SelectedItem is DirectLamp device?new[]{device}:Array.Empty<DirectLamp>();
  if(devices.Length==0){DirectLampStatus.Text="No compatible device selected. Scan or use a vendor backend.";return;}
  try{ReadLighting();}catch(Exception ex){DirectLampStatus.Text=ex.Message;return;}
  if(MessageBox.Show($"Apply lighting to {devices.Length} Windows RGB device(s)? Allow BDM in Windows Dynamic Lighting and avoid competing RGB control.","Direct RGB",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  using var stop=new CancellationTokenSource();directLampStop=stop;rgbBusy=true;
  try{
   var lamps=new List<(DirectLamp Device,LampArray Lamp,int[] Indices,global::Windows.UI.Color[] Colors)>();
   var failures=new List<string>();
   bool hasAvailability=ApiInformation.IsPropertyPresent("Windows.Devices.Lights.LampArray","IsAvailable");
   foreach(var d in devices){
    stop.Token.ThrowIfCancellationRequested();
    try{
     var lamp=await LampArray.FromIdAsync(d.Id);
     if(lamp==null||lamp.LampCount<1||lamp.LampCount>4096){failures.Add(d.Name+": unavailable");continue;}
     lamps.Add((d,lamp,Enumerable.Range(0,lamp.LampCount).ToArray(),new global::Windows.UI.Color[lamp.LampCount]));
    }catch(Exception ex){failures.Add(d.Name+": "+ex.Message);}
   }
   if(lamps.Count==0)throw new InvalidOperationException(string.Join(" | ",failures));
   var stopwatch=Stopwatch.StartNew();
   var delay=TimeSpan.FromMilliseconds(Math.Max(100,lamps.Max(x=>x.Lamp.MinUpdateInterval.TotalMilliseconds)));
   while(!stop.IsCancellationRequested&&!hardwareClosed){
    if(SignalRunning())throw new InvalidOperationException("SignalRGB started; Windows RGB released.");
    LightingProfile profile;try{profile=ReadLiveLighting();}catch(FormatException){DirectLampStatus.Text="Enter #RRGGBB; previous color held.";await Task.Delay(delay,stop.Token);continue;}
    int selectedEffect=profile.Effect;var level=ReactiveLevel(profile);
    var status=new List<string>(failures);
    foreach(var item in lamps){
     var lamp=item.Lamp;
     try{
      if(!lamp.IsConnected||!lamp.IsEnabled||(hasAvailability&&!lamp.IsAvailable)){status.Add(item.Device.Name+": waiting for Windows permission");continue;}
      for(int i=0;i<item.Indices.Length;i++){
       var hex=selectedEffect is 6 or 7?SakuraPattern.Hex(i,item.Indices.Length,stopwatch.Elapsed.TotalSeconds,profile.Speed,profile.Brightness,true):LiveColor(profile.Hex,selectedEffect==2?1:selectedEffect,profile.Brightness,profile.Speed,stopwatch.Elapsed.TotalSeconds+(selectedEffect==2?i*1000.0/(item.Indices.Length*Math.Max(1,profile.Speed)):0),level);
       var rgb=LightingColor.Rgb(ScreenSaverFrameColor(hex));item.Colors[i]=new global::Windows.UI.Color{A=255,R=(byte)rgb[0],G=(byte)rgb[1],B=(byte)rgb[2]};
      }
      lamp.SetColorsForIndices(item.Colors,item.Indices);status.Add(item.Device.Name+": applied ("+item.Indices.Length+" LEDs)");
     }catch(Exception ex){status.Add(item.Device.Name+": "+ex.Message);}
    }
    DirectLampStatus.Text=string.Join("\n",status)+"\nIf waiting, open Windows Dynamic Lighting and prioritize BDM.";
    await Task.Delay(delay,stop.Token);
   }
  }catch(OperationCanceledException){DirectLampStatus.Text="Stopped; Windows manages lighting.";}
  catch(Exception ex){DirectLampStatus.Text=ex.Message;}
  finally{directLampStop=null;rgbBusy=false;}
 }
 void StopDirectSakura(object sender,RoutedEventArgs e){directLampStop?.Cancel();universalStop?.Cancel();}
 void StartChromaSakura(object sender,RoutedEventArgs e){
  if(rgbBusy||directLampStop!=null||universalStop!=null||chromaSession!=null)return;
  RgbEffect.SelectedIndex=6;StartChromaSelected(sender,e);
 }
 void StartChromaSelected(object sender,RoutedEventArgs e){
  if(rgbBusy||directLampStop!=null||universalStop!=null||chromaSession!=null){DirectLampStatus.Text="Stop active RGB first.";return;}
  SyncWled.IsChecked=false;SyncChroma.IsChecked=true;StartUniversalSync(sender,e);
 }
}
