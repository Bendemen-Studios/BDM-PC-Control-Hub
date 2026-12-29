using System.Diagnostics;
using System.IO;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 CancellationTokenSource? openRgbStop;
 OpenRgbBackend? openRgbBackend;
 bool openRgbOperation;
 bool openRgbStreaming;
 bool OpenRgbConflict()=>StudioConflicts().Length!=0;
 async void ScanUniversalRgb(object sender,RoutedEventArgs e){
  if(openRgbBackend!=null){await RefreshDeviceInventory();return;}
  if(openRgbStop!=null||rgbBusy||chromaBusy||chromaSession!=null||universalStop!=null||wledBusy||lifecycleClosing)return;
  if(OpenRgbConflict()){OpenRgbStatus.Text="Close competing RGB software before scanning. This avoids competing writes.";return;}
  if(MessageBox.Show("Start the bundled OpenRGB hardware detector? It may probe USB and motherboard buses. No fan, firmware or driver installation commands will be sent by BDM. Close competing RGB apps and disable competing Windows lighting first.","Universal RGB",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  var stop=new CancellationTokenSource();openRgbStop=stop;rgbBusy=true;openRgbOperation=true;DisarmReservation();OpenRgbStatus.Text="Starting bundled OpenRGB 1.1 hardware detection...";
  try{
   openRgbBackend=await OpenRgbBackend.Start(Path.Combine(Path.GetDirectoryName(settings)!,"openrgb-config",Guid.NewGuid().ToString("N")),stop.Token);
   var devices=await Task.Run(()=>openRgbBackend.Discover(true,stop.Token),stop.Token);stop.Token.ThrowIfCancellationRequested();
   UpdateDeviceInventory(devices);StartDeviceRefresh();
  }catch(Exception ex){OpenRgbStatus.Text="Scan stopped: "+ex.Message;ReleaseOpenRgb();}
  finally{openRgbOperation=false;if(openRgbStop==stop&&stop.IsCancellationRequested)ReleaseOpenRgb();}
 }
 async void StartUniversalRgb(object sender,RoutedEventArgs e)=>await RunUniversalRgb(false);
 async void TestUniversalRgb(object sender,RoutedEventArgs e)=>await RunUniversalRgb(true);
 async Task RunUniversalRgb(bool test){
  if(lifecycleClosing)return;
  if(openRgbBackend==null||openRgbStop==null){OpenRgbStatus.Text="Scan OpenRGB devices first.";return;}
  if(openRgbOperation||openRgbStreaming){OpenRgbStatus.Text="Stop the active OpenRGB operation before applying or testing.";return;}
  var targets=OpenRgbDevices.SelectedItems.OfType<OpenRgbDevice>().ToArray();
  if(targets.Length==0||targets.Any(d=>!d.Direct||d.Leds<=0)){OpenRgbStatus.Text="Select devices with a supported per-LED Direct, Custom or Static mode.";return;}
  if(test&&targets.Length!=1){OpenRgbStatus.Text="Select exactly one device for the RGB hardware test.";return;}
  int? zone=null,led=null;
  try{
   if(!test&&(OpenRgbUseProfiles.IsChecked!=true||targets.Any(d=>SavedDeviceProfile(d)==null)))ReadLighting();
   if(!test&&OpenRgbScope.SelectedIndex!=0){
    if(targets.Length!=1||!int.TryParse(OpenRgbIndex.Text,out int index)||index<0)throw new FormatException("Select one device and a valid zero-based index.");
    if(OpenRgbScope.SelectedIndex==1){if(index>=targets[0].Zones.Length||targets[0].Zones[index].Count==0)throw new FormatException("Invalid or empty zone.");zone=index;}
    else{if(index>=targets[0].Leds)throw new FormatException("Invalid LED index.");led=index;}
   }
   if(OpenRgbConflict())throw new InvalidOperationException("Competing RGB controller detected.");
   openRgbOperation=true;
   MessageBoxResult answer;try{answer=MessageBox.Show(test?"Test the selected device with red, green and blue? This ignores saved profiles. Stop leaves the last color.":$"Enable per-LED mode on {targets.Length} selected device(s)? Saved profiles override shared settings when enabled. Stop leaves the last color; restore through vendor software if needed.","Universal RGB",MessageBoxButton.YesNo,MessageBoxImage.Warning);}finally{openRgbOperation=false;}
   if(openRgbStop?.IsCancellationRequested==true){ReleaseOpenRgb();return;}
   if(answer!=MessageBoxResult.Yes||openRgbBackend==null||openRgbStop==null||lifecycleClosing)return;
   if(!test&&OpenRgbUseProfiles.IsChecked==true&&openRgbProfileError!=null)throw new InvalidOperationException("Saved profiles unavailable. Uncheck saved profiles to use shared lighting.");
   var overrides=targets.ToDictionary(d=>d.Id,d=>!test&&OpenRgbUseProfiles.IsChecked==true?SavedDeviceProfile(d):null);
   var scopes=targets.ToDictionary(d=>d.Id,d=>zone.HasValue||led.HasValue?(Zone:zone,Led:led):
    !test&&StudioRestoreScope.IsChecked==true&&overrides[d.Id] is { } saved?RgbDeviceProfileStore.Target(d,saved.Scope,saved.Index):(Zone:(int?)null,Led:(int?)null));
   var backend=openRgbBackend;var stop=openRgbStop;openRgbStreaming=true;OpenRgbDevices.IsEnabled=false;OpenRgbScope.IsEnabled=false;OpenRgbIndex.IsEnabled=false;OpenRgbUseProfiles.IsEnabled=false;StudioRestoreScope.IsEnabled=false;
   try{
    openRgbResults.Clear();RefreshDeviceDiagnostics();
    var modes=await Task.Run(()=>{var current=backend.Discover();if(targets.Any(target=>!current.Any(target.SameDevice)))throw new InvalidOperationException("Selected device changed.");var enabled=new Dictionary<uint,string>();foreach(var target in targets){stop.Token.ThrowIfCancellationRequested();enabled[target.Id]=backend.Enable(target);}return enabled;},stop.Token);
    var verified=new HashSet<uint>();int testFrame=0;
    var clock=Stopwatch.StartNew();
    while(!stop.IsCancellationRequested&&!lifecycleClosing){
     if(OpenRgbConflict())throw new InvalidOperationException("Competing RGB controller detected.");
     LightingProfile profile;try{profile=test?new LightingProfile("#FF0000",0,100,25,0,8):overrides.Values.All(p=>p!=null)?SharedSettings(overrides.Values.First()!):ReadLiveLighting();}catch(FormatException){OpenRgbStatus.Text="Enter #RRGGBB; previous frame held.";await Task.Delay(150,stop.Token);continue;}
     var t=clock.Elapsed.TotalSeconds;if(test&&testFrame>=3)break;
     var frames=targets.Select(d=>{var p=overrides[d.Id] is { } saved?SharedSettings(saved):profile;return (Device:d,Profile:p,Reactive:ReactiveLevel(p));}).ToArray();
     var acknowledged=new Dictionary<uint,bool>();
     try{await Task.Run(()=>{
      foreach(var frame in frames){
       var d=frame.Device;var p=frame.Profile;var reactive=frame.Reactive;
       stop.Token.ThrowIfCancellationRequested();var scope=scopes[d.Id];int count=scope.Zone.HasValue?d.Zones[scope.Zone.Value].Count:d.Leds;
       var readback=backend.Send(d,scope.Zone,scope.Led,i=>ScreenSaverFrameColor(test?(testFrame==0?"FF0000":testFrame==1?"00FF00":"0000FF"):p.Effect is 6 or 7?SakuraPattern.Hex(i,count,t,p.Speed,p.Brightness,true):LiveColor(p.Hex,p.Effect==2?1:p.Effect,p.Brightness,p.Speed,t+(p.Effect==2?i*1000.0/(Math.Max(1,count)*Math.Max(1,p.Speed)):0),reactive)),test||!verified.Contains(d.Id));
       acknowledged[d.Id]=readback;
      }
     },stop.Token);}finally{
      bool changed=false;foreach(var pair in acknowledged)if(!verified.Contains(pair.Key)){verified.Add(pair.Key);openRgbResults[pair.Key]=$"{modes[pair.Key]} mode active; "+(pair.Value?"SDK color readback matched":"SDK acknowledged; zone readback unavailable")+"; verify physical LEDs";changed=true;}if(changed)RefreshDeviceDiagnostics();
     }
     OpenRgbStatus.Text=test?$"Hardware test: {(testFrame==0?"red":testFrame==1?"green":"blue")} · SDK color readback matched.":$"SDK acknowledged lighting on {targets.Length} device(s). See per-device readback; verify physically.";
     if(test)testFrame++;
     await Task.Delay(test?2000:150,stop.Token);
    }
    if(test)OpenRgbStatus.Text="RGB test finished; if colors were not visible, check device ownership or hardware support. Rescan to apply your settings.";
   }catch(Exception ex){foreach(var d in targets)openRgbResults[d.Id]=openRgbResults.TryGetValue(d.Id,out var prior)?prior+"; stopped: "+ex.Message:"Stopped before color verification: "+ex.Message;RefreshDeviceDiagnostics();throw;}finally{openRgbStreaming=false;ReleaseOpenRgb();OpenRgbDevices.IsEnabled=true;OpenRgbScope.IsEnabled=true;OpenRgbIndex.IsEnabled=true;OpenRgbUseProfiles.IsEnabled=true;StudioRestoreScope.IsEnabled=true;}
  }catch(OperationCanceledException){OpenRgbStatus.Text="Stopped; last lighting may remain.";}
  catch(Exception ex){OpenRgbStatus.Text="Stopped: "+ex.Message;}
 }
 void OpenRgbSelectionChanged(object sender,System.Windows.Controls.SelectionChangedEventArgs e){if(OpenRgbSelection==null||OpenRgbDevices==null)return;SaveOpenRgbSelection();if(OpenRgbDevices.SelectedItems.Count==1&&OpenRgbDevices.SelectedItem is OpenRgbDevice d)OpenRgbSelection.Text="LED indices: 0–"+Math.Max(0,d.Leds-1)+" | Zones: "+string.Join(" · ",d.Zones.Select((z,i)=>$"{i}: {z.Name} ({z.Count} LEDs)"));else OpenRgbSelection.Text="Select one device to inspect zone indices."; }
 void StopUniversalRgb(object sender,RoutedEventArgs e){CancelUniversalRgb();OpenRgbStatus.Text="Stopping bundled backend; last lighting may remain.";}
 async Task ShutdownUniversalRgb(){CancelUniversalRgb();for(int i=0;i<60&&openRgbStop!=null;i++)await Task.Delay(100);}
 void CancelUniversalRgb(){openRgbStop?.Cancel();if(!openRgbOperation&&!openRgbStreaming&&openRgbStop!=null)ReleaseOpenRgb();}
 void ReleaseOpenRgb(){openRgbRefreshTimer.Stop();var stop=openRgbStop;openRgbStop=null;try{openRgbBackend?.Dispose();}finally{openRgbBackend=null;stop?.Dispose();rgbBusy=false;restoringOpenRgbSelection=true;try{OpenRgbDevices.ItemsSource=null;}finally{restoringOpenRgbSelection=false;}}}
}
