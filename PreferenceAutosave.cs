using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using NAudio.CoreAudioApi;
namespace Bdm;
public partial class MainWindow {
 int preferencePause;
 sealed class PreferenceScope(Action resume):IDisposable{public void Dispose()=>resume();}
 IDisposable PausePreferenceWrites(){preferencePause++;return new PreferenceScope(()=>preferencePause--);}
 bool CanSavePreferences=>ready&&preferencePause==0&&!syncing&&!hardwareClosed&&!lifecycleClosing&&!refreshingAudioDevices;
 static void WritePreferences<T>(string path,T value)=>PreferenceStore.Write(path,value);
 void SaveMixerNow(bool snapshot=false){
  if(!CanSavePreferences)return;
  if(snapshot)mixerPreferencesProfile=Snapshot();
  try{PersistMixerSettings();}catch(Exception ex){Status.Text="Audio settings could not be saved: "+ex.Message;}
 }
 void InitializeAudioAutosave(){
  Outputs.SelectionChanged+=(_,_)=>{if(!CanSavePreferences)return;preferredOutputId=(Outputs.SelectedItem as MMDevice)?.ID;SaveMixerNow();};
  Microphones.SelectionChanged+=(_,_)=>{if(!CanSavePreferences)return;StopMicrophoneTest();preferredMicId=(Microphones.SelectedItem as MMDevice)?.ID;SaveMixerNow();MicStatus.Text="Microphone selected and saved; test locally or choose it in Windows sound settings.";};
  for(int i=0;i<inputs.Count;i++){
   int index=i;
   inputs[i].SelectionChanged+=(_,_)=>{if(!CanSavePreferences)return;preferredInputs[AudioBackend.SelectedIndex==1?1:0][index]=(inputs[index].SelectedItem as MMDevice)?.ID;SaveMixerNow();};
   Watch(sliders[i],()=>SaveMixerNow(true));Watch(mutes[i],()=>SaveMixerNow(true));
   Watch(fxEnabled[i],()=>SaveMixerNow(true));Watch(compressors[i],()=>SaveMixerNow(true));Watch(gates[i],()=>SaveMixerNow(true));
   foreach(var band in eq[i])Watch(band,()=>SaveMixerNow(true));
  }
  Watch(Master,()=>{if(!CanSavePreferences)return;preferredMaster=Master.Value;SaveMixerNow();});
  Watch(MasterMute,()=>{if(!CanSavePreferences)return;preferredMasterMute=MasterMute.IsChecked==true;SaveMixerNow();});
  foreach(var control in new FrameworkElement[]{Latency,SpatialMode,SpatialStrength,SpatialAngle})Watch(control,()=>SaveMixerNow(true));
  foreach(var control in new FrameworkElement[]{AudioBackend,AudioRate,WindowsSync,FollowOutput,AutoRoute})Watch(control,()=>SaveMixerNow());
 }
 static void Watch(FrameworkElement control,Action changed){
  if(control is CheckBox check){check.Checked+=(_,_)=>changed();check.Unchecked+=(_,_)=>changed();}
  else if(control is Slider slider)slider.ValueChanged+=(_,_)=>changed();
  else if(control is ComboBox combo)combo.SelectionChanged+=(_,_)=>changed();
  else if(control is TextBox text)text.TextChanged+=(_,_)=>changed();
 }
 string UiPreferencePath=>Path.Combine(Path.GetDirectoryName(settings)!,"ui-preferences.json");
 Dictionary<string,JsonElement> uiPreferences=new();
 // Only stable editor preferences. Never restore hardware permission, fan/pump attestations,
 // device reservations, transient program state, or indexes from rescannable hardware lists.
 static readonly string[] savedControls={
  "WorkloadMode","CoolingAutoScope","FixedFanDuty","VendorFanPort","VendorFanLeds","VendorRgbZone","CoolingProfile","CoolingCurve","CoolingTemp","CoolingThreshold","CoolingSource","CoolingFollow",
  "UnifiedGameName","UnifiedGamePriority","UnifiedGameAuto","Profile","AutoProfiles",
  "LcdMode","LcdFit","LcdImageSize","StudioBackend","SignalEffectName","SignalPro","SignalStartup","SignalStartupDuration","RgbHex","RgbEffect","RgbAudioSource","RgbSensitivity","RgbBrightness","RgbSpeed","DirectLampAll","StudioRestoreSelection","StudioRestoreScope","OpenRgbAutoRefresh","OpenRgbUseProfiles","OpenRgbScope","OpenRgbIndex","NollieCounts","SyncWled","SyncChroma","WledAddress","VendorValue","ConflictApps","RgbGameProcess","RgbAutoGame","RgbCombinedAudio","LifeStart","LifeLock","LifeUnlock","LifeExit",
  "ViperStages","ViperActive","ViperPolling","ViperHardwareSlot","PeripheralName","PeripheralDpi","PeripheralPolling","PeripheralMacro","PeripheralButtons","PointerSpeed","ControllerOutput","ControllerDeadzone","ControllerSwap","ControllerHex","ControllerGame","ControllerAutoProfile"
 };
 void InitializePreferenceAutosave(){
  try{if(File.Exists(UiPreferencePath))uiPreferences=JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(File.ReadAllText(UiPreferencePath))??new();}
  catch(Exception ex){Status.Text="Editor preferences could not be loaded: "+ex.Message;}
  foreach(string name in savedControls){
   if(FindName(name) is not FrameworkElement control)continue;
   if(uiPreferences.TryGetValue(name,out var savedValue))try{
    if(savedValue.ValueKind==JsonValueKind.String&&control is not TextBox){
     string old=savedValue.GetString()??"";
     if(bool.TryParse(old,out bool flag))savedValue=JsonSerializer.SerializeToElement(flag);
     else if(double.TryParse(old,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double number)&&double.IsFinite(number))savedValue=JsonSerializer.SerializeToElement(number);
    }
    RestoreUiPreference(control,savedValue);}catch(Exception ex){Status.Text="Preference "+name+" could not be restored: "+ex.Message;}
   Watch(control,()=>{
    if(!CanSavePreferences)return;
    try{
     if(!TryReadUiPreference(control,out var newValue))return;
     uiPreferences[name]=newValue;WritePreferences(UiPreferencePath,uiPreferences);
     if(name is "RgbHex" or "RgbEffect" or "RgbBrightness" or "RgbSpeed" or "RgbSensitivity" or "RgbAudioSource")try{WritePreferences(RgbProfilePath,ReadLighting());}catch(FormatException){}
    }catch(Exception ex){Status.Text="Preference could not be saved: "+ex.Message;}
   });
  }
 }
 static bool TryReadUiPreference(FrameworkElement control,out JsonElement value){
  switch(control){
   case CheckBox c:value=JsonSerializer.SerializeToElement(c.IsChecked==true);return true;
   case Slider s:value=JsonSerializer.SerializeToElement(s.Value);return true;
   case ComboBox b when b.SelectedIndex>=0:value=JsonSerializer.SerializeToElement(b.SelectedIndex);return true;
   case TextBox t when !t.IsReadOnly:value=JsonSerializer.SerializeToElement(t.Text);return true;
   default:value=default;return false;
  }
 }
 static void RestoreUiPreference(FrameworkElement control,JsonElement value){
  switch(control){
   case CheckBox c when value.ValueKind is JsonValueKind.True or JsonValueKind.False:c.IsChecked=value.GetBoolean();break;
   case Slider s when value.ValueKind==JsonValueKind.Number&&value.TryGetDouble(out var number)&&double.IsFinite(number):s.Value=Math.Clamp(number,s.Minimum,s.Maximum);break;
   case ComboBox b when value.ValueKind==JsonValueKind.Number&&value.TryGetInt32(out int index):if(b.Name=="RgbEffect")index=SakuraPattern.CanonicalEffect(index);if(index>=0&&index<b.Items.Count)b.SelectedIndex=index;break;
   case TextBox t when !t.IsReadOnly&&value.ValueKind==JsonValueKind.String:t.Text=value.GetString()??"";break;
  }
 }
}