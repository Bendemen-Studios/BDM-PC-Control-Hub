using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
namespace Bdm;
public partial class MainWindow {
 readonly DispatcherTimer openRgbRefreshTimer=new(){Interval=TimeSpan.FromSeconds(5)};
 OpenRgbDevice[] openRgbInventory=Array.Empty<OpenRgbDevice>();
 Dictionary<string,RgbDeviceSettings> openRgbProfiles=new();
 readonly Dictionary<uint,string> openRgbResults=new();
 string? openRgbProfileError;
 string RgbSelectionPath=>Path.Combine(Path.GetDirectoryName(settings)!,"rgb-selected-devices.json");
 bool restoringOpenRgbSelection;
 string OpenRgbSelectionPath=>Path.Combine(Path.GetDirectoryName(settings)!,"openrgb-selection.json");
 string[]? SavedOpenRgbSelection(){try{return File.Exists(OpenRgbSelectionPath)?System.Text.Json.JsonSerializer.Deserialize<string[]>(File.ReadAllText(OpenRgbSelectionPath)):File.Exists(RgbSelectionPath)?System.Text.Json.JsonSerializer.Deserialize<string[]>(File.ReadAllText(RgbSelectionPath)):null;}catch(Exception ex){OpenRgbStatus.Text="Saved selection unavailable: "+ex.Message;return null;}}
 void SaveOpenRgbSelection(){if(!CanSavePreferences||restoringOpenRgbSelection||OpenRgbDevices.ItemsSource==null)return;try{var keys=OpenRgbDevices.SelectedItems.OfType<OpenRgbDevice>().Select(d=>RgbDeviceProfileStore.UniqueKey(d,openRgbInventory)).OfType<string>().Distinct().ToArray();WritePreferences(OpenRgbSelectionPath,keys);}catch(Exception ex){OpenRgbStatus.Text="Selection could not be saved: "+ex.Message;}}
 string DeviceProfilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BDM PC Control Hub","rgb-device-profiles.json");
 static RgbDeviceSettings DeviceSettings(LightingProfile p)=>new(p.Hex,p.Effect,p.Brightness,p.Speed,p.Source,p.Sensitivity);
 static LightingProfile SharedSettings(RgbDeviceSettings p)=>new(p.Hex,p.Effect,p.Brightness,p.Speed,p.Source,p.Sensitivity);
 void ReloadDeviceProfiles(){
  try{openRgbProfiles=RgbDeviceProfileStore.Load(DeviceProfilePath);openRgbProfileError=null;}
  catch(Exception ex){openRgbProfiles=new();openRgbProfileError="Saved profiles unavailable: "+ex.Message;}
 }
 RgbDeviceSettings? SavedDeviceProfile(OpenRgbDevice d){
  var key=RgbDeviceProfileStore.UniqueKey(d,openRgbInventory);
  return key!=null&&openRgbProfiles.TryGetValue(key,out var p)?p:null;
 }
 void UpdateDeviceInventory(OpenRgbDevice[] devices){
  restoringOpenRgbSelection=true;try{
  bool first=OpenRgbDevices.ItemsSource==null;
  var previous=OpenRgbDevices.SelectedItems.OfType<OpenRgbDevice>().ToArray();
  if(openRgbInventory.Length!=devices.Length||!openRgbInventory.Zip(devices).All(pair=>pair.First.SameDevice(pair.Second))||OpenRgbDevices.ItemsSource==null){
   openRgbInventory=devices;openRgbResults.Clear();OpenRgbDevices.ItemsSource=devices;
   foreach(var d in devices.Where(d=>previous.Any(d.SameDevice)))OpenRgbDevices.SelectedItems.Add(d);
  }
  ReloadDeviceProfiles();
  if(StudioRestoreSelection.IsChecked==true){
   var saved=SavedOpenRgbSelection();
   if(saved!=null){foreach(var d in openRgbInventory.Where(d=>RgbDeviceProfileStore.UniqueKey(d,openRgbInventory) is { } key&&saved.Contains(key)))if(!OpenRgbDevices.SelectedItems.Contains(d))OpenRgbDevices.SelectedItems.Add(d);}
   else if(first&&openRgbProfileError==null){foreach(var d in openRgbInventory.Where(d=>SavedDeviceProfile(d)!=null))if(!OpenRgbDevices.SelectedItems.Contains(d))OpenRgbDevices.SelectedItems.Add(d);}
  }
  RefreshDeviceDiagnostics();
  OpenRgbStatus.Text=$"{devices.Length} discovered; {devices.Count(d=>d.Direct)} per-LED mode capable; {devices.Count(d=>SavedDeviceProfile(d)!=null)} saved profiles matched. Select devices and apply, or stop.";
  }finally{restoringOpenRgbSelection=false;}
 }

 void RefreshDeviceDiagnostics(){
  if(OpenRgbDiagnostics==null)return;
  var lines=openRgbInventory.Select(d=>$"{d} | Profile: {(SavedDeviceProfile(d)!=null?"saved":RgbDeviceProfileStore.UniqueKey(d,openRgbInventory)==null?"identity unavailable/ambiguous":"shared")} | {(openRgbResults.TryGetValue(d.Id,out var result)?result:"no write attempted")}");
  OpenRgbDiagnostics.Text=string.Join(Environment.NewLine,lines);
  if(openRgbProfileError!=null)OpenRgbDiagnostics.Text+=Environment.NewLine+openRgbProfileError;
 }
 void StartDeviceRefresh(){
  openRgbRefreshTimer.Stop();openRgbRefreshTimer.Tick-=DeviceRefreshTick;openRgbRefreshTimer.Tick+=DeviceRefreshTick;openRgbRefreshTimer.Start();
 }
 async void DeviceRefreshTick(object? sender,EventArgs e){if(OpenRgbAutoRefresh.IsChecked==true)await RefreshDeviceInventory();}
 async Task RefreshDeviceInventory(){
  if(openRgbBackend==null||openRgbStop==null||openRgbOperation||openRgbStreaming||lifecycleClosing)return;
  var backend=openRgbBackend;var stop=openRgbStop;openRgbOperation=true;
  try{
   if(OpenRgbConflict())throw new InvalidOperationException("Competing RGB controller detected.");
   var devices=await Task.Run(()=>backend.Discover(true,stop.Token),stop.Token);stop.Token.ThrowIfCancellationRequested();UpdateDeviceInventory(devices);
  }catch(Exception ex){OpenRgbStatus.Text="Refresh stopped: "+ex.Message;ReleaseOpenRgb();}
  finally{openRgbOperation=false;if(openRgbStop==stop&&stop.IsCancellationRequested)ReleaseOpenRgb();}
 }
 string SelectedProfileKey(){
  if(openRgbBackend==null||openRgbOperation||openRgbStreaming)throw new InvalidOperationException("Scan first and edit profiles while lighting is stopped.");
  if(openRgbProfileError!=null)throw new InvalidOperationException(openRgbProfileError);
  if(OpenRgbDevices.SelectedItems.Count!=1||OpenRgbDevices.SelectedItem is not OpenRgbDevice d)throw new InvalidOperationException("Select exactly one device.");
  return RgbDeviceProfileStore.UniqueKey(d,openRgbInventory)??throw new InvalidOperationException("A unique stable device identity and supported per-LED mode are required.");
 }
 void SaveDeviceProfile(object sender,RoutedEventArgs e){
  try{var key=SelectedProfileKey();var d=(OpenRgbDevice)OpenRgbDevices.SelectedItem;
   int scope=OpenRgbScope.SelectedIndex,index=0;
   if(scope!=0&&!int.TryParse(OpenRgbIndex.Text,out index))throw new FormatException("Enter a zero-based index.");
   RgbDeviceProfileStore.Target(d,scope,index);
   var copy=new Dictionary<string,RgbDeviceSettings>(openRgbProfiles){[key]=DeviceSettings(ReadLighting()) with {Scope=scope,Index=index}};RgbDeviceProfileStore.Save(DeviceProfilePath,copy);openRgbProfiles=copy;OpenRgbStatus.Text="Selected device profile saved. Hardware unchanged.";RefreshDeviceDiagnostics();}
  catch(Exception ex){OpenRgbStatus.Text=ex.Message;}
 }
 void LoadDeviceProfile(object sender,RoutedEventArgs e){
  try{var key=SelectedProfileKey();if(!openRgbProfiles.TryGetValue(key,out var p))throw new InvalidOperationException("No saved profile for this device.");RgbHex.Text=p.Hex;RgbEffect.SelectedIndex=SakuraPattern.CanonicalEffect(p.Effect);RgbBrightness.Value=p.Brightness;RgbSpeed.Value=p.Speed;RgbAudioSource.SelectedIndex=p.Source;RgbSensitivity.Value=p.Sensitivity;OpenRgbScope.SelectedIndex=p.Scope;OpenRgbIndex.Text=p.Index.ToString();OpenRgbStatus.Text="Device profile loaded into editor. Hardware unchanged.";}
  catch(Exception ex){OpenRgbStatus.Text=ex.Message;}
 }
 void RemoveDeviceProfile(object sender,RoutedEventArgs e){
  try{var key=SelectedProfileKey();var copy=new Dictionary<string,RgbDeviceSettings>(openRgbProfiles);if(!copy.Remove(key))throw new InvalidOperationException("No saved profile for this device.");RgbDeviceProfileStore.Save(DeviceProfilePath,copy);openRgbProfiles=copy;OpenRgbStatus.Text="Device profile removed. Hardware unchanged.";RefreshDeviceDiagnostics();}
  catch(Exception ex){OpenRgbStatus.Text=ex.Message;}
 }
 void SelectSavedDevices(object sender,RoutedEventArgs e){
  if(openRgbBackend==null||openRgbOperation||openRgbStreaming)return;
  OpenRgbDevices.SelectedItems.Clear();foreach(var d in openRgbInventory.Where(d=>SavedDeviceProfile(d)!=null))OpenRgbDevices.SelectedItems.Add(d);
  OpenRgbUseProfiles.IsChecked=true;OpenRgbStatus.Text=$"{OpenRgbDevices.SelectedItems.Count} saved devices selected. Apply to confirm writes.";
 }
}
