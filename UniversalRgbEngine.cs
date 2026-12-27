using System.Diagnostics;
using System.IO;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 CancellationTokenSource? openRgbStop;
 OpenRgbBackend? openRgbBackend;
 bool openRgbOperation;
 bool openRgbStreaming;
 bool OpenRgbConflict()=>VendorProcesses().Any(v=>new[]{"signalrgb","ngenuity","hyperx","synapse","chroma","mystic","ledkeeper","icue","lightingservice","aura","rgbfusion","lghub","l-connect","lconnect","ttrgb","thermaltake","nollie"}.Any(t=>v.Contains(t,StringComparison.OrdinalIgnoreCase)));
 async void ScanUniversalRgb(object sender,RoutedEventArgs e){
  if(openRgbStop!=null||rgbBusy||chromaBusy||chromaSession!=null||universalStop!=null||wledBusy||lifecycleClosing)return;
  if(OpenRgbConflict()){OpenRgbStatus.Text="Close competing RGB software before scanning. This avoids competing writes.";return;}
  if(MessageBox.Show("Start the bundled OpenRGB hardware detector? It may probe USB and motherboard buses. No fan, firmware or driver installation commands will be sent by BDM. Close competing RGB apps and disable competing Windows lighting first.","Universal RGB",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  var stop=new CancellationTokenSource();openRgbStop=stop;rgbBusy=true;openRgbOperation=true;DisarmReservation();OpenRgbStatus.Text="Starting bundled OpenRGB 1.1 hardware detection...";
  try{
   openRgbBackend=await OpenRgbBackend.Start(Path.Combine(AppContext.BaseDirectory,"openrgb-config",Guid.NewGuid().ToString("N")),stop.Token);
   var devices=await Task.Run(openRgbBackend.Discover,stop.Token);stop.Token.ThrowIfCancellationRequested();
   OpenRgbDevices.ItemsSource=devices;
   OpenRgbStatus.Text=$"{devices.Length} discovered; {devices.Count(d=>d.Direct)} direct-mode capable. Select device(s), apply or stop.";
  }catch(Exception ex){OpenRgbStatus.Text="Scan stopped: "+ex.Message;ReleaseOpenRgb();}
  finally{openRgbOperation=false;if(openRgbStop==stop&&stop.IsCancellationRequested)ReleaseOpenRgb();}
 }
 async void StartUniversalRgb(object sender,RoutedEventArgs e){
  if(openRgbBackend==null||openRgbStop==null||openRgbOperation||openRgbStreaming||lifecycleClosing)return;
  var targets=OpenRgbDevices.SelectedItems.OfType<OpenRgbDevice>().ToArray();
  if(targets.Length==0||targets.Any(d=>!d.Direct)){OpenRgbStatus.Text="Select only direct-mode capable devices.";return;}
  int? zone=null,led=null;
  try{
   ReadLighting();
   if(OpenRgbScope.SelectedIndex!=0){
    if(targets.Length!=1||!int.TryParse(OpenRgbIndex.Text,out int index)||index<0)throw new FormatException("Select one device and a valid zero-based index.");
    if(OpenRgbScope.SelectedIndex==1){if(index>=targets[0].Zones.Length||targets[0].Zones[index].Count==0)throw new FormatException("Invalid or empty zone.");zone=index;}
    else{if(index>=targets[0].Leds)throw new FormatException("Invalid LED index.");led=index;}
   }
   if(OpenRgbConflict())throw new InvalidOperationException("Competing RGB controller detected.");
   if(MessageBox.Show($"Enable direct mode on {targets.Length} selected device(s)? This can change their hardware mode. Stop leaves the last color; restore through vendor software if needed.","Universal RGB",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   var backend=openRgbBackend;var stop=openRgbStop;openRgbStreaming=true;OpenRgbDevices.IsEnabled=false;OpenRgbScope.IsEnabled=false;OpenRgbIndex.IsEnabled=false;
   try{
    await Task.Run(()=>{var current=backend.Discover();if(targets.Any(target=>!current.Any(target.SameDevice)))throw new InvalidOperationException("Selected device changed.");foreach(var target in targets){stop.Token.ThrowIfCancellationRequested();backend.Enable(target);}},stop.Token);
    var clock=Stopwatch.StartNew();
    while(!stop.IsCancellationRequested&&!lifecycleClosing){
     if(OpenRgbConflict())throw new InvalidOperationException("Competing RGB controller detected.");
     LightingProfile profile;try{profile=ReadLighting();}catch(FormatException){OpenRgbStatus.Text="Enter #RRGGBB; previous frame held.";await Task.Delay(150,stop.Token);continue;}
     var t=clock.Elapsed.TotalSeconds;var reactive=ReactiveLevel(profile);
     await Task.Run(()=>{
      foreach(var d in targets){
       stop.Token.ThrowIfCancellationRequested();int count=zone.HasValue?d.Zones[zone.Value].Count:d.Leds;
       backend.Send(d,zone,led,i=>profile.Effect==6?SakuraPattern.Hex(i,count,t,profile.Speed,profile.Brightness):LiveColor(profile.Hex,profile.Effect==2?1:profile.Effect,profile.Brightness,profile.Speed,t+(profile.Effect==2?i*1000.0/(Math.Max(1,count)*Math.Max(1,profile.Speed)):0),reactive));
      }
     },stop.Token);
     OpenRgbStatus.Text=$"SDK acknowledged lighting on {targets.Length} device(s). Verify physically. Stop releases the backend.";
     await Task.Delay(150,stop.Token);
    }
   }finally{openRgbStreaming=false;ReleaseOpenRgb();OpenRgbDevices.IsEnabled=true;OpenRgbScope.IsEnabled=true;OpenRgbIndex.IsEnabled=true;}
  }catch(OperationCanceledException){OpenRgbStatus.Text="Stopped; last lighting may remain.";}
  catch(Exception ex){OpenRgbStatus.Text="Stopped: "+ex.Message;}
 }
 void OpenRgbSelectionChanged(object sender,System.Windows.Controls.SelectionChangedEventArgs e){if(OpenRgbSelection==null||OpenRgbDevices==null)return;if(OpenRgbDevices.SelectedItems.Count==1&&OpenRgbDevices.SelectedItem is OpenRgbDevice d)OpenRgbSelection.Text="LED indices: 0–"+Math.Max(0,d.Leds-1)+" | Zones: "+string.Join(" · ",d.Zones.Select((z,i)=>$"{i}: {z.Name} ({z.Count} LEDs)"));else OpenRgbSelection.Text="Select one device to inspect zone indices."; }
 void StopUniversalRgb(object sender,RoutedEventArgs e){CancelUniversalRgb();OpenRgbStatus.Text="Stopping bundled backend; last lighting may remain.";}
 async Task ShutdownUniversalRgb(){CancelUniversalRgb();for(int i=0;i<60&&openRgbStop!=null;i++)await Task.Delay(100);}
 void CancelUniversalRgb(){openRgbStop?.Cancel();if(!openRgbOperation&&!openRgbStreaming&&openRgbStop!=null)ReleaseOpenRgb();}
 void ReleaseOpenRgb(){var stop=openRgbStop;openRgbStop=null;try{openRgbBackend?.Dispose();}finally{openRgbBackend=null;stop?.Dispose();rgbBusy=false;OpenRgbDevices.ItemsSource=null;}}
}
