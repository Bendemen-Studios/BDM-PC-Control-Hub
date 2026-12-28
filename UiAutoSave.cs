using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace Bdm;
public partial class MainWindow {
 [Flags] enum SaveArea{None=0,Ui=1,Audio=2,Lighting=4,Wallpaper=8,Lcd=16}
 SaveArea pendingSave;
 bool autoSaveReady,autoSavePosted,suppressAutoSave;
 readonly DispatcherTimer autoSaveTimer=new(){Interval=TimeSpan.FromMilliseconds(180)};
 Dictionary<string,string> uiPreferences=new();
 string UiPreferencePath=>Path.Combine(Path.GetDirectoryName(settings)!,"ui-preferences.json");
 string LcdPreferencePath=>Path.Combine(Path.GetDirectoryName(settings)!,"lcd-settings.json");
 sealed record LcdPreference(int Mode,string? Display,string? Media,bool Fit,int Size);
 // Deliberate allowlist: never restore hardware permission, a reservation,
 // fan-case/PWM confirmation, session device indices, or a start/stop action.
 static readonly string[] PersistentControls={
  "WorkloadMode","CoolingAutoScope","FixedFanDuty","VendorFanPort","VendorFanLeds","VendorRgbZone","CoolingProfile","CoolingCurve","CoolingThreshold","CoolingSource","CoolingFollow",
  "AudioRate","WindowsSync","FollowOutput","Profile","AutoProfiles","UnifiedGameName","UnifiedGamePriority","UnifiedGameAuto",
  "StudioBackend","DirectLampAll","StudioRestoreSelection","StudioRestoreScope","OpenRgbAutoRefresh","OpenRgbUseProfiles","OpenRgbScope","OpenRgbIndex","NollieCounts","SyncWled","SyncChroma","WledAddress","VendorValue","ConflictApps","RgbGameProcess","RgbAutoGame","RgbCombinedAudio",
  "ViperStages","ViperActive","ViperPolling","ViperHardwareSlot","PeripheralName","PeripheralDpi","PeripheralPolling","PeripheralMacro","PeripheralButtons","PointerSpeed",
  "ControllerOutput","ControllerDeadzone","ControllerSwap","ControllerHex","ControllerGame","ControllerAutoProfile"
 };
 void InitializeUiAutoSave(){
  try{uiPreferences=SettingsFile.ReadPreferences(UiPreferencePath);}
  catch(Exception ex){Status.Text="Saved preferences unavailable: "+ex.Message;uiPreferences=new();}
  foreach(string name in PersistentControls){
   if(FindName(name) is not FrameworkElement item)continue;
   if(uiPreferences.TryGetValue(name,out string? value))RestorePreference(item,value);
   WatchPreference(item,SaveArea.Ui,()=>CapturePreference(name,item));
  }
  ApplyWorkloadMode(this,new RoutedEventArgs());
  foreach(var item in new FrameworkElement[]{AudioBackend,Outputs,AutoRoute,Master,MasterMute,Latency,SpatialMode,SpatialStrength,SpatialAngle}
   .Concat(inputs).Concat(sliders).Concat(mutes).Concat(fxEnabled).Concat(compressors).Concat(gates).Concat(eq.SelectMany(x=>x)))
   WatchPreference(item,SaveArea.Audio);
  foreach(var item in new FrameworkElement[]{RgbHex,RgbEffect,RgbAudioSource,RgbSensitivity,RgbBrightness,RgbSpeed})
   WatchPreference(item,SaveArea.Lighting);
  foreach(var item in new FrameworkElement[]{WallpaperMode,WallpaperDisplay,WallpaperSpeed,WallpaperDensity,WallpaperFit,WallpaperAuto,WallpaperPause})
   WatchPreference(item,SaveArea.Wallpaper);
  InitializeLcdPreferences();
  foreach(var item in new FrameworkElement[]{LcdMode,LcdDisplays,LcdFit,LcdImageSize})WatchPreference(item,SaveArea.Lcd);
  autoSaveTimer.Tick+=(_,_)=>FlushUiAutoSave();
  autoSaveReady=true;
 }
 void RestorePreference(FrameworkElement item,string value){
  switch(item){
   case CheckBox c when bool.TryParse(value,out bool check):c.IsChecked=check;break;
   case ComboBox box when int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out int i)&&i>=0&&i<box.Items.Count:box.SelectedIndex=i;break;
   case Slider slider when double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out double v)&&double.IsFinite(v):slider.Value=Math.Clamp(v,slider.Minimum,slider.Maximum);break;
   case TextBox text when !text.IsReadOnly&&value.Length<=4096:text.Text=value;break;
  }
 }
 void CapturePreference(string name,FrameworkElement item){
  string? value=item switch{
   CheckBox c=>(c.IsChecked==true).ToString(),
   ComboBox box when box.SelectedIndex>=0=>box.SelectedIndex.ToString(CultureInfo.InvariantCulture),
   Slider slider=>slider.Value.ToString("R",CultureInfo.InvariantCulture),
   TextBox text when !text.IsReadOnly&&text.Text.Length<=4096=>text.Text,
   _=>null
  };
  if(value!=null)uiPreferences[name]=value;
 }
 void WatchPreference(FrameworkElement item,SaveArea area,Action? capture=null){
  void Changed(bool immediate){
   if(!autoSaveReady||!ready||suppressAutoSave||syncing||lifecycleClosing||hardwareClosed)return;
   capture?.Invoke();QueueUiAutoSave(area,immediate);
  }
  switch(item){
   case CheckBox check:check.Checked+=(_,_)=>Changed(true);check.Unchecked+=(_,_)=>Changed(true);break;
   case ComboBox combo:combo.SelectionChanged+=(_,_)=>Changed(true);break;
   case Slider slider:slider.ValueChanged+=(_,_)=>Changed(false);break;
   case TextBox text:text.TextChanged+=(_,_)=>Changed(false);break;
  }
 }
 void QueueUiAutoSave(SaveArea area,bool immediate=true){
  if(!autoSaveReady||suppressAutoSave||lifecycleClosing||hardwareClosed)return;
  pendingSave|=area;
  if(immediate){
   if(autoSavePosted)return;autoSavePosted=true;
   Dispatcher.BeginInvoke(new Action(()=>{autoSavePosted=false;FlushUiAutoSave();}),DispatcherPriority.Background);
  }else{autoSaveTimer.Stop();autoSaveTimer.Start();}
 }
 void FlushUiAutoSave(){
  autoSaveTimer.Stop();var areas=pendingSave;pendingSave=SaveArea.None;
  void Save(SaveArea area,Action action){if((areas&area)==0)return;try{action();}catch(Exception ex){Status.Text="Settings save: "+ex.Message;}}
  Save(SaveArea.Ui,()=>SettingsFile.Write(UiPreferencePath,uiPreferences));
  Save(SaveArea.Audio,PersistMixerSettings);
  Save(SaveArea.Lighting,()=>{try{SettingsFile.Write(RgbProfilePath,ReadLighting());}catch(FormatException){/* Keep last valid color while editing. */}});
  Save(SaveArea.Wallpaper,PersistWallpaperSettings);
  Save(SaveArea.Lcd,PersistLcdPreferences);
 }
 // Automatic profiles are transient; don't replace the saved desktop choices.
 void RunTransientSettings(Action action){if(!suppressAutoSave&&pendingSave!=SaveArea.None)FlushUiAutoSave();bool previous=suppressAutoSave;suppressAutoSave=true;try{action();}finally{suppressAutoSave=previous;}}
 void InitializeLcdPreferences(){
  ScanLcd(this,new RoutedEventArgs());
  try{
   if(!File.Exists(LcdPreferencePath))return;
   var p=JsonSerializer.Deserialize<LcdPreference>(File.ReadAllText(LcdPreferencePath));if(p==null)return;
   LcdMode.SelectedIndex=Math.Clamp(p.Mode,0,LcdMode.Items.Count-1);LcdFit.IsChecked=p.Fit;LcdImageSize.SelectedIndex=Math.Clamp(p.Size,0,LcdImageSize.Items.Count-1);
   if(p.Display!=null)LcdDisplays.SelectedItem=LcdDisplays.Items.OfType<LcdDisplay>().FirstOrDefault(d=>d.Name==p.Display);
   if(!string.IsNullOrWhiteSpace(p.Media)){lcdMediaPath=p.Media;LcdMediaLabel.Text=Path.GetFileName(p.Media);}
  }catch(Exception ex){LcdStatus.Text="Saved LCD settings unavailable: "+ex.Message;}
 }
 void PersistLcdPreferences()=>SettingsFile.Write(LcdPreferencePath,new LcdPreference(LcdMode.SelectedIndex,(LcdDisplays.SelectedItem as LcdDisplay)?.Name,lcdMediaPath,LcdFit.IsChecked==true,LcdImageSize.SelectedIndex));
}
