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
 string RgbSelectionPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BDM PC Control Hub","rgb-selected-devices.json");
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
  bool first=OpenRgbDevices.ItemsSource==null;
  var previous=OpenRgbDevices.SelectedItems.OfType<OpenRgbDevice>().ToArray();
  if(openRgbInventory.Length!=devices.Length||!openRgbInventory.Zip(devices).All(pair=>pair.First.SameDevice(pair.Second))||OpenRgbDevices.ItemsSource==null){
   openRgbInventory=devices;openRgbResults.Clear();OpenRgbDevices.ItemsSource=devices;
   foreach(var d in devices.Where(d=>previous.Any(d.SameDevice)))OpenRgbDevices.SelectedItems.Add(d);
  }
  ReloadDeviceProfiles();
  if(first&&StudioRestoreSelection.IsChecked==true&&openRgbProfileError==null){
   HashSet<string>? remembered=null;
   try{
    if(File.Exists(RgbSelectionPath)&&new FileInfo(RgbSelectionPath).Length<=16384){
     var keys=JsonSerializer.Deserialize<string[]>(File.ReadAllText(RgbSelectionPath))??throw new InvalidDataException("Invalid device selection.");
     if(keys.Length>128||keys.Any(k=>k==null||k.Length!=64||!k.All(Uri.IsHexDigit)))throw new InvalidDataException("Invalid device selection.");
     remembered=keys.ToHashSet(StringComparer.Ordinal);
    }
   }catch(Exception ex){OpenRgbStatus.Text="Saved selection unavailable: "+ex.Message;}
   foreach(var d in devices.Where(d=>remembered==null?SavedDeviceProfile(d)!=null:RgbDeviceProfileStore.UniqueKey(d,devices) is string key&&remembered.Contains(key)))
    OpenRgbDevices.SelectedItems.Add(d);
  }
  RefreshDeviceDiagnostics();
  OpenRgbStatus.Text=$"{devices.Length} discovered; {devices.Count(d=>d.Direct)} direct-mode capable; {devices.Count(d=>SavedDeviceProfile(d)!=null)} saved profiles matched. Select devices and apply, or stop.";
 }
 void PersistOpenRgbSelection(){
  if(!autoSaveReady||openRgbBackend==null||openRgbOperation||openRgbStreaming||OpenRgbDevices.ItemsSource==null||lifecycleClosing)return;
  try{
   var keys=OpenRgbDevices.SelectedItems.OfType<OpenRgbDevice>().Select(d=>RgbDeviceProfileStore.UniqueKey(d,openRgbInventory)).OfType<string>().Distinct().Take(128).ToArray();
   SettingsFile.Write(RgbSelectionPath,keys);
  }catch(Exception ex){OpenRgbStatus.Text="Could not save device selection: "+ex.Message;}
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
  return RgbDeviceProfileStore.UniqueKey(d,openRgbInventory)??throw new InvalidOperationException("A unique stable device identity and direct mode are required.");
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
