using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
namespace Bdm;
public partial class MainWindow : Window {
 readonly SmartRouter router = new();
 readonly Dictionary<int,string> routedInputs=new();
 long routeGeneration;
 readonly System.Windows.Threading.DispatcherTimer gameTimer=new(){Interval=TimeSpan.FromSeconds(2)}; GamingProfile? baseline; string? activeGame;
 readonly System.Windows.Threading.DispatcherTimer syncTimer = new(){Interval=TimeSpan.FromMilliseconds(500)};
 MMDevice? activeDevice; bool syncing; string? lastDefault;

 readonly MMDeviceEnumerator devices = new();
 readonly string[] names = {"Gaming","Retro Gaming","Media","Chat","Aux","Music"};
 readonly string[] endpoints = NativeEndpoints.Names;
 readonly List<Slider> sliders = new(); readonly List<CheckBox> mutes = new(); readonly List<ComboBox> inputs = new();
 readonly Dictionary<int,ChannelEffects> effects = new(); readonly List<CheckBox> fxEnabled = new(), compressors = new(), gates = new(); readonly List<Slider[]> eq = new();
 readonly Dictionary<int,SurroundStereo> surroundInputs = new();
 readonly Dictionary<int,SpatialAudio> spatialChannels = new();
 readonly Dictionary<int,string> inputFormats = new();
 readonly List<WasapiCapture> captures = new(); readonly Dictionary<int,SmoothGain> gains = new(); readonly Dictionary<int,PeakMeter> rgbMeters = new();
 readonly System.Windows.Threading.DispatcherTimer meterTimer=new(){Interval=TimeSpan.FromMilliseconds(50)}; PeakMeter? meter;
  WasapiOut? output; SmoothGain? masterGain; bool ready;
 readonly string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BDM PC Control Hub","native-settings.json");
 record Config(string? Output,string?[] Inputs,double[] Volumes,bool[] Mutes,double Master,bool MasterMute,int Backend=0,bool AutoRouting=false,int AudioRate=0,bool WindowsSync=false,bool FollowOutput=false,string? Microphone=null,GamingProfile? MixerProfile=null,Dictionary<int,string?[]>? BackendInputs=null);
 string? preferredOutputId,preferredMicId;
 readonly Dictionary<int,string?[]> preferredInputs=new();
 double preferredMaster=5;bool preferredMasterMute;
 bool refreshingAudioDevices;
 GamingProfile? mixerPreferencesProfile;
 public MainWindow(){InitializeComponent();InitializeControllerHidHide(); for(int i=0;i<names.Length;i++){int index=i; var panel=new StackPanel{Margin=new Thickness(0)};panel.Children.Add(new TextBlock{Text=names[i],FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White});var cb=new ComboBox(); cb.ItemTemplate=ChannelTemplate(index); inputs.Add(cb);panel.Children.Add(cb);var peak=new ProgressBar{Minimum=0,Maximum=1,Height=8,Margin=new Thickness(0,5,0,5)};channelPeaks.Add(peak);panel.Children.Add(peak);if(i==5){panel.Children.Add(new TextBlock{Text="Independent Pure Stereo channel; own volume, mute and effects.",TextWrapping=TextWrapping.Wrap});var clear=new Button{Content="Disconnect Music input"};clear.Click+=(_,_)=>{Stop();cb.SelectedIndex=-1;};panel.Children.Add(clear);}else if(i==4){var clear=new Button{Content="Disconnect Aux input"};clear.Click+=(_,_)=>{Stop();cb.SelectedIndex=-1;};panel.Children.Add(clear);}var row=new DockPanel();var mute=new CheckBox{Content="Mute",Foreground=Brushes.White,Margin=new Thickness(8,0,0,0)};DockPanel.SetDock(mute,Dock.Right);row.Children.Add(mute);mutes.Add(mute);var slider=new Slider{Minimum=0,Maximum=100,Value=50};sliders.Add(slider);row.Children.Add(slider);panel.Children.Add(row);var fx=new CheckBox{Content="Effects",Foreground=Brushes.White};var comp=new CheckBox{Content="Compressor",Foreground=Brushes.White};var gate=new CheckBox{Content="Noise gate",Foreground=Brushes.White};fxEnabled.Add(fx);compressors.Add(comp);gates.Add(gate);var controls=new WrapPanel();controls.Children.Add(fx);controls.Children.Add(comp);controls.Children.Add(gate);panel.Children.Add(controls);var bands=new Slider[10];var bandRow=new WrapPanel();for(int j=0;j<10;j++){var band=new StackPanel{Width=48};band.Children.Add(new TextBlock{Text=ChannelEffects.Frequencies[j].ToString(),Foreground=Brushes.White});var b=new Slider{Minimum=-12,Maximum=12,Value=0,Orientation=Orientation.Vertical,Height=100};bands[j]=b;band.Children.Add(b);bandRow.Children.Add(band);b.ValueChanged+=(_,_)=>UpdateEffects(index);}eq.Add(bands);var equalizer=new Expander{Header="10-band equalizer",Foreground=Brushes.White,Margin=new Thickness(0,10,0,0),Content=bandRow};panel.Children.Add(equalizer);foreach(var check in new[]{fx,comp,gate}){check.Checked+=(_,_)=>UpdateEffects(index);check.Unchecked+=(_,_)=>UpdateEffects(index);}Channels.Children.Add(new Border{Width=320,Margin=new Thickness(0,0,12,12),Padding=new Thickness(16),CornerRadius=new CornerRadius(12),Background=new SolidColorBrush(Color.FromRgb(32,32,38)),Child=panel});slider.ValueChanged+=(_,_)=>UpdateGain(index);mute.Checked+=(_,_)=>UpdateGain(index);mute.Unchecked+=(_,_)=>UpdateGain(index);} Refresh();LoadSettings();InitializeDesktop();InitializeLifecycle();InitializeBackground();InitializeWallpaper();InitializeAdminLaunch();LoadSavedLightingAtStartup();InitializePreferenceAutosave();InitializeLcdPreferences();ApplyWorkloadMode(this,new RoutedEventArgs());ready=true;InitializeUpdates();InitializeAudioAutosave();InitializeScreenSaver();InitializeSignalRgb();gameTimer.Tick+=(_,_)=>{using var pause=PausePreferenceWrites();CheckUnifiedGame();if(UnifiedGameAuto.IsChecked!=true){CheckGame();CheckCombinedGame();}};gameTimer.Start();syncTimer.Tick+=(_,_)=>RunTransientSettings(SyncWindows);syncTimer.Start();meterTimer.Tick+=(_,_)=>{UpdateMicrophoneMeter();UpdateDiagnosticMeters();MasterPeak.Value=Math.Clamp(meter?.Peak??0,0,1);var diagnosticText=diagnosticWriter!=null?"Diagnostic WAV recording (no physical output)":output==null?"Stopped":$"{activeRate/1000.0:0.#} kHz stereo DSP | {string.Join("; ",inputFormats.Values)} | requested buffer {Latency.SelectedIndex switch{0=>20,2=>80,_=>40}} ms";if(Diagnostics.Text!=diagnosticText)Diagnostics.Text=diagnosticText;};meterTimer.Start();Status.Text="Stopped. Check physical volume before starting.";}
 static bool Virtual(MMDevice d)=>NativeEndpoints.IsBdmHardware(d)||NativeEndpoints.IsCable(d)||new[]{"BDM ","voicemeeter","sonar","wave link","virtual","loopback","cable input","vb-audio"}.Any(s=>d.FriendlyName.Contains(s,StringComparison.OrdinalIgnoreCase));
 void Refresh(){
  refreshingAudioDevices=true;
  try{
   var outs=devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active).Where(d=>!Virtual(d)).ToList();
   Outputs.ItemsSource=outs;
   if(preferredOutputId==null){
    try{using var def=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);preferredOutputId=outs.FirstOrDefault(d=>d.ID==def.ID)?.ID;}catch{}
    preferredOutputId??=outs.FirstOrDefault()?.ID;
   }
   Outputs.SelectedItem=outs.FirstOrDefault(d=>d.ID==preferredOutputId);
   int backend=AudioBackend.SelectedIndex==1?1:0;
   var ins=devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active).Where(d=>backend==1?NativeEndpoints.IsNative(d):NativeEndpoints.IsCable(d)).ToList();
   bool known=preferredInputs.TryGetValue(backend,out var ids);
   ids??=new string?[names.Length];
   for(int i=0;i<names.Length;i++){
    var choices=ins.Where(d=>BackendMatches(d,i)).ToList();inputs[i].ItemsSource=choices;
    if(!known)ids[i]=choices.FirstOrDefault()?.ID;
    inputs[i].SelectedItem=choices.FirstOrDefault(d=>d.ID==ids[i]);
   }
   preferredInputs[backend]=ids;
   RefreshMicrophones();
  }finally{refreshingAudioDevices=false;}
 }
 void RefreshClick(object s,RoutedEventArgs e){Stop();Refresh();Status.Text="Devices refreshed. Audio stopped.";}
 long audioGeneration; int activeRate=48000;
 void StartClick(object s,RoutedEventArgs e){StartMixer(false);}
 void StartMixer(bool diagnostic){using var pause=PausePreferenceWrites();Stop();long generation=audioGeneration;try{var dest=Outputs.SelectedItem as MMDevice;if(!diagnostic&&(dest==null||Virtual(dest)))throw new Exception("Select a physical output.");if(diagnostic)dest=null;Master.Value=Math.Min(Master.Value,5);activeDevice=dest;if(dest!=null&&WindowsSync.IsChecked==true){dest.AudioEndpointVolume.MasterVolumeLevelScalar=Math.Min(dest.AudioEndpointVolume.MasterVolumeLevelScalar,0.05f);Master.Value=dest.AudioEndpointVolume.MasterVolumeLevelScalar*100;MasterMute.IsChecked=dest.AudioEndpointVolume.Mute;}activeRate=AudioRate.SelectedIndex switch{1=>44100,2=>96000,3=>192000,_=>48000}; if(activeRate!=48000 && SpatialMode.SelectedIndex!=0)throw new InvalidOperationException("Hi-Fi rates require spatial Off; use 48 kHz for BDM spatial processing."); var mixer=new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(activeRate,2)){ReadFully=true};var used=new HashSet<string>();for(int i=0;i<names.Length;i++){if(inputs[i].SelectedItem is not MMDevice src)continue;if(!used.Add(src.ID))throw new Exception("Duplicate audio input.");int latency=Latency.SelectedIndex switch{0=>20,2=>80,_=>40};var cap=new WasapiLoopbackCapture(src);captures.Add(cap);routedInputs[i]=src.ID;inputFormats[i]=$"{names[i]}: {cap.WaveFormat.Channels}ch/{cap.WaveFormat.SampleRate}Hz";if(i==1&&(cap.WaveFormat.SampleRate!=48000||cap.WaveFormat.Channels!=2))throw new InvalidOperationException("Retro Gaming requires stereo 48 kHz in Windows.");if(i==5&&cap.WaveFormat.Channels!=2)throw new InvalidOperationException("Music input must be configured as stereo in Windows.");var buffer=new BufferedWaveProvider(cap.WaveFormat){BufferDuration=TimeSpan.FromMilliseconds(latency*3),DiscardOnBufferOverflow=true,ReadFully=true};cap.DataAvailable+=(_,a)=>{if(a.BytesRecorded>buffer.BufferLength)return;if(buffer.BufferedBytes+a.BytesRecorded>buffer.BufferLength)buffer.ClearBuffer();buffer.AddSamples(a.Buffer,0,a.BytesRecorded);};cap.RecordingStopped+=(_,a)=>{if(a.Exception!=null)Dispatcher.BeginInvoke(new Action(()=>{if(generation!=audioGeneration)return;Stop();Status.Text="Capture failed: "+(a.Exception?.Message ?? "Unknown audio error");}));};ISampleProvider samples=buffer.ToSampleProvider();if(samples.WaveFormat.Channels==1)samples=new MonoToStereoSampleProvider(samples);if(samples.WaveFormat.Channels!=2){if(cap.WaveFormat is not WaveFormatExtensible ext)throw new Exception("Multichannel input requires a speaker mask.");if(samples.WaveFormat.SampleRate!=48000)samples=new WdlResamplingSampleProvider(samples,48000);var surround=new SurroundStereo(samples,SpeakerMask(ext),HrtfBank.Load(Path.Combine(Path.GetDirectoryName(settings)!,"hrir.json")));surroundInputs[i]=surround;samples=surround;}if(samples.WaveFormat.SampleRate!=activeRate)samples=new WdlResamplingSampleProvider(samples,activeRate);if(activeRate==48000&&(i==0||i==2)&&cap.WaveFormat.Channels<=2){var sp=new SpatialAudio(samples);spatialChannels[i]=sp;samples=sp;}var fx=new ChannelEffects(samples);effects[i]=fx;UpdateEffects(i);var gain=new SmoothGain(fx);gains[i]=gain;UpdateGain(i);var channelMeter=new PeakMeter(gain);rgbMeters[i]=channelMeter;mixer.AddMixerInput(channelMeter);}if(gains.Count==0)throw new Exception("No matching render endpoints. Install the selected audio backend and refresh devices.");UpdateSpatial(); masterGain=new SmoothGain(mixer);UpdateMaster();var guard=new AudioProtection(masterGain,reason=>Dispatcher.BeginInvoke(new Action(()=>{if(generation==audioGeneration)ProtectionTrip(reason);})));meter=new PeakMeter(guard);if(diagnostic){StartDiagnostic(meter);foreach(var c in captures)c.StartRecording();Status.Text="Diagnostic recording: "+diagnosticPath;return;}output=new WasapiOut(dest!,AudioClientShareMode.Shared,true,Latency.SelectedIndex switch{0=>20,2=>80,_=>40});output.Init(new SampleToWaveProvider(meter));output.PlaybackStopped+=(_,a)=>{if(a.Exception!=null)Dispatcher.BeginInvoke(new Action(()=>{if(generation!=audioGeneration)return;Stop();Status.Text="Output failed: "+(a.Exception?.Message ?? "Unknown audio error");}));};foreach(var c in captures)c.StartRecording();output.Play();StartAutoRouting();Status.Text=$"Running: {gains.Count} channels -> {dest.FriendlyName}. Start volume capped at 5%.";}catch(Exception ex){Stop();Status.Text=ex.Message;}}
 static uint SpeakerMask(WaveFormatExtensible format){using var stream=new MemoryStream();using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))format.Serialize(writer);var bytes=stream.ToArray();if(bytes.Length<28)throw new InvalidDataException("Missing channel mask");return BitConverter.ToUInt32(bytes,24);}
 void SpatialChanged(object s,RoutedEventArgs e){if(ready)UpdateSpatial();}
 void UpdateSpatial(){foreach(var (i,input) in surroundInputs){input.Strength=(float)(SpatialStrength.Value/100);input.Binaural=activeRate==48000&&(i==0||i==2)&&SpatialMode.SelectedIndex>=4;input.Measured=activeRate==48000&&(i==0||i==2)&&SpatialMode.SelectedIndex==5;}foreach(var sp in spatialChannels.Values){sp.Mode=SpatialMode.SelectedIndex>=4?0:SpatialMode.SelectedIndex;sp.Strength=(float)(SpatialStrength.Value/100);sp.Angle=(float)SpatialAngle.Value;}}
 void InspectSpatial(object s,RoutedEventArgs e){
  SpatialReport.Text=output==null?"Start the mixer to inspect active processing.":string.Join(Environment.NewLine,names.Select((name,i)=>name+": "+(surroundInputs.TryGetValue(i,out var surround)?(surround.Measured?(surround.HasMeasured?"Measured HRIR":"Synthetic fallback"):surround.Binaural?"Synthetic binaural":"PCM downmix"):spatialChannels.TryGetValue(i,out var sp)?(sp.Mode==0?"Stereo passthrough":$"Stereo DSP mode {sp.Mode}"):gains.ContainsKey(i)?"Stereo / no spatial DSP":"Disconnected")))+Environment.NewLine+"Output: stereo PCM. Windows spatial provider not detected or controlled by BDM.";
 }
 void OpenSoundSettings(object s,RoutedEventArgs e){try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:sound"){UseShellExecute=true});}catch(Exception ex){Status.Text=ex.Message;}}
 void UpdateEffects(int i){if(effects.TryGetValue(i,out var f)){f.SetBands(eq[i].Select(x=>(float)x.Value).ToArray());f.Enabled=fxEnabled[i].IsChecked==true;f.Compressor=compressors[i].IsChecked==true;f.Gate=gates[i].IsChecked==true;}}
 void UpdateGain(int i){if(gains.TryGetValue(i,out var g))g.Volume=ChannelVolume(i);}
 float ChannelVolume(int i)=>mutes[i].IsChecked==true?0:(float)(sliders[i].Value/100);
 void UpdateMaster(){if(masterGain==null)return; if(WindowsSync.IsChecked==true && activeDevice!=null){masterGain.Volume=MasterMute.IsChecked==true?0:1; if(!syncing){try{activeDevice.AudioEndpointVolume.MasterVolumeLevelScalar=(float)(Master.Value/100);activeDevice.AudioEndpointVolume.Mute=MasterMute.IsChecked==true;}catch(Exception ex){Status.Text=ex.Message;}}}else masterGain.Volume=MasterMute.IsChecked==true?0:(float)(Master.Value/100);}
 void SyncWindows(){if(!ready)return;try{using var def=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);if(lastDefault==null)lastDefault=def.ID;else if(lastDefault!=def.ID){lastDefault=def.ID;if(FollowOutput.IsChecked==true && output!=null && !Virtual(def) && activeDevice?.ID!=def.ID){bool route=AutoRoute.IsChecked==true;Stop();preferredOutputId=def.ID;Refresh();PersistMixerSettings();StartClick(this,new RoutedEventArgs());if(route && output!=null)AutoRoute.IsChecked=true;}}if(output==null||activeDevice==null||WindowsSync.IsChecked!=true)return;syncing=true;Master.Value=activeDevice.AudioEndpointVolume.MasterVolumeLevelScalar*100;MasterMute.IsChecked=activeDevice.AudioEndpointVolume.Mute;UpdateMaster();}catch(Exception ex){Status.Text="Windows audio: "+ex.Message;}finally{syncing=false;}}
 void SyncChanged(object s,RoutedEventArgs e){if(!ready)return;if(output!=null){Stop();Status.Text="Sync mode changed. Start audio again at safe volume.";}}
 void MasterChanged(object s,RoutedPropertyChangedEventArgs<double> e){if(ready)UpdateMaster();} void MasterMuteChanged(object s,RoutedEventArgs e){if(ready)UpdateMaster();}
 void Stop(){StopDiagnostic();audioGeneration++;routeGeneration++;router.Stop(); if(RoutingStatus != null) RoutingStatus.Text="Auto-switch paused while audio is stopped. Windows app preferences remain saved.";if(output!=null){try{output.Stop();}catch{}try{output.Dispose();}catch{}output=null;}foreach(var c in captures){try{c.StopRecording();}catch{}try{c.Dispose();}catch{}}captures.Clear();routedInputs.Clear();inputFormats.Clear();surroundInputs.Clear();spatialChannels.Clear();gains.Clear();rgbMeters.Clear();effects.Clear();masterGain=null;meter=null;activeDevice=null;}
 void StopClick(object s,RoutedEventArgs e){Stop();Status.Text="Audio stopped.";}
 void LoadSettings(){
  try{
   Config? c=File.Exists(settings)?JsonSerializer.Deserialize<Config>(File.ReadAllText(settings)):null;
   if(c!=null){
    AudioBackend.SelectedIndex=c.Backend==1?1:0;
    preferredOutputId=c.Output;preferredMicId=c.Microphone;
    preferredInputs.Clear();
    if(c.BackendInputs!=null)foreach(var pair in c.BackendInputs.Where(p=>p.Key is 0 or 1&&p.Value!=null)){var ids=new string?[names.Length];Array.Copy(pair.Value,ids,Math.Min(ids.Length,pair.Value.Length));preferredInputs[pair.Key]=ids;}
    int backend=AudioBackend.SelectedIndex;
    if(!preferredInputs.ContainsKey(backend)&&c.Inputs!=null){var ids=new string?[names.Length];Array.Copy(c.Inputs,ids,Math.Min(ids.Length,c.Inputs.Length));preferredInputs[backend]=ids;}
    Refresh();
    for(int i=0;i<Math.Min(names.Length,Math.Min(c.Volumes?.Length??0,c.Mutes?.Length??0));i++){sliders[i].Value=Math.Clamp(c.Volumes![i],0,100);mutes[i].IsChecked=c.Mutes![i];}
    preferredMaster=double.IsFinite(c.Master)?Math.Clamp(c.Master,0,100):5;preferredMasterMute=c.MasterMute;
    Master.Value=preferredMaster;MasterMute.IsChecked=preferredMasterMute;
    AudioRate.SelectedIndex=Math.Clamp(c.AudioRate,0,3);WindowsSync.IsChecked=c.WindowsSync;FollowOutput.IsChecked=c.FollowOutput;AutoRoute.IsChecked=c.AutoRouting;
   }
   if(c?.MixerProfile is { } profile)Restore(profile);
   else if(File.Exists(ProfilePath)&&JsonSerializer.Deserialize<GamingProfile>(File.ReadAllText(ProfilePath)) is { } legacy)Restore(legacy);
  }catch(Exception ex){Status.Text="Settings could not be fully restored: "+ex.Message;}
  mixerPreferencesProfile=Snapshot();
 }
 void OpenVolumeMixer(object s,RoutedEventArgs e){try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:apps-volume"){UseShellExecute=true});}catch(Exception ex){RoutingStatus.Text=ex.Message;}}
 void RoutingChanged(object s,RoutedEventArgs e){if(!ready)return;StartAutoRouting();}
 void StartAutoRouting(){
  router.Stop();long route=++routeGeneration;
  if(AutoRoute.IsChecked!=true){RoutingStatus.Text="Auto-switch off. Existing Windows app preferences are unchanged.";return;}
  if(output==null){RoutingStatus.Text="Auto-switch ready; start audio first.";return;}
  try{long generation=audioGeneration;router.Start(AudioBackend.SelectedIndex==1,new Dictionary<int,string>(routedInputs),msg=>Dispatcher.BeginInvoke(new Action(()=>{if(route==routeGeneration&&generation==audioGeneration&&AutoRoute.IsChecked==true&&output!=null)RoutingStatus.Text=msg;})));}
  catch(Exception ex){RoutingStatus.Text=ex.Message;}
 }
 void EditRules(object s,RoutedEventArgs e){
  try{
   var rules=router.LoadRules();var panel=new StackPanel{Margin=new Thickness(16)};
   panel.Children.Add(new TextBlock{Text="Enter executable names separated by commas or new lines. Unknown apps with active audio automatically use Gaming; explicit rules take priority.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)});
   var fields=new List<TextBox>();
   for(int i=0;i<names.Length;i++){
    panel.Children.Add(new TextBlock{Text=names[i],FontWeight=FontWeights.SemiBold});
    var field=new TextBox{Text=string.Join(", ",rules.Where(r=>r.Value==i).Select(r=>r.Key)),TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,MinHeight=42,Margin=new Thickness(0,0,0,8)};
    fields.Add(field);panel.Children.Add(field);
   }
   var dialog=new Window{Owner=this,Title="Automatic audio routing rules",Width=640,Height=690,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=new ScrollViewer{Content=panel}};
   var save=new Button{Content="Save routing rules",Margin=new Thickness(0,8,0,0)};
   save.Click+=(_,_)=>{try{var entries=fields.SelectMany((f,i)=>f.Text.Split(new[]{',',';','\r','\n'},StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(n=>new KeyValuePair<string,int>(n,i)));router.SaveRules(RouteRules.Validate(entries));dialog.DialogResult=true;}catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Routing rules");}};
   panel.Children.Add(save);
   if(dialog.ShowDialog()==true)StartAutoRouting();
  }catch(Exception ex){RoutingStatus.Text=ex.Message;}
 }
 void OnClosing(object? s,CancelEventArgs e){if(!lifecycleClosing){if(!explicitExit&&CloseTray.IsChecked==true){e.Cancel=true;Hide();return;}LifecycleClose(s,e);return;}using var pause=PausePreferenceWrites();ShutdownScreenSaver();ShutdownSignalRgb();StopMicrophoneTest();CloseLcd();StopWallpaperCore();directLampStop?.Cancel();ShutdownVendorFans();nollieStop?.Cancel();ShutdownCoolingHardware();ShutdownControllers();updateTimer.Stop(); updateShutdown.Cancel(); if(!updateInstalling)ForgetVerified(); universalStop?.Cancel();CloseChroma();hardwareClosed=true;hardwareTimer.Stop();coolingTimer.Stop();liveRgbClosing=true;DisarmReservation();UnifiedGameAuto.IsChecked=false;RestoreUnifiedGame();RgbAutoGame.IsChecked=false;CheckCombinedGame();liveRgbStop?.Cancel();rgbPreviewTimer.Stop();gameTimer.Stop();if(baseline!=null)Restore(baseline,true);DisposeDesktop();syncTimer.Stop();meterTimer.Stop();Stop();try{PersistMixerSettings();}catch{}}
 void PersistMixerSettings(){
  var p=mixerPreferencesProfile??Snapshot();int backend=AudioBackend.SelectedIndex==1?1:0;
   var ids=preferredInputs.GetValueOrDefault(backend)??new string?[names.Length];
   var config=new Config(preferredOutputId,ids,p.Volumes,p.Mutes,preferredMaster,preferredMasterMute,backend,AutoRoute.IsChecked==true,AudioRate.SelectedIndex,WindowsSync.IsChecked==true,FollowOutput.IsChecked==true,preferredMicId,p,preferredInputs);
   WritePreferences(settings,config);
 }
 record GamingProfile(int Latency,int Spatial,double Strength,double[] Volumes,bool[] Mutes,double[][] Bands,bool[] Enabled,bool[] Compressors,bool[] Gates,double Angle=45);
 string ProfilePath=>Path.Combine(Path.GetDirectoryName(settings)!,"profile.json");
 GamingProfile Snapshot()=>new(Latency.SelectedIndex,SpatialMode.SelectedIndex,SpatialStrength.Value,sliders.Select(x=>x.Value).ToArray(),mutes.Select(x=>x.IsChecked==true).ToArray(),eq.Select(x=>x.Select(y=>y.Value).ToArray()).ToArray(),fxEnabled.Select(x=>x.IsChecked==true).ToArray(),compressors.Select(x=>x.IsChecked==true).ToArray(),gates.Select(x=>x.IsChecked==true).ToArray(),SpatialAngle.Value);
 void Restore(GamingProfile p,bool live=false){if(p.Latency is <0 or >2 || p.Spatial is <0 or >5 || !double.IsFinite(p.Strength) || p.Volumes.Length is <5 or >6 || p.Mutes.Length!=p.Volumes.Length || p.Bands.Length!=p.Volumes.Length || p.Enabled.Length!=p.Volumes.Length || p.Compressors.Length!=p.Volumes.Length || p.Gates.Length!=p.Volumes.Length || p.Bands.Any(b=>b.Length!=10 || b.Any(v=>!double.IsFinite(v))) || p.Volumes.Any(v=>!double.IsFinite(v)))throw new InvalidDataException("Invalid profile");if(!live){Stop();Latency.SelectedIndex=p.Latency;}SpatialMode.SelectedIndex=p.Spatial;SpatialStrength.Value=Math.Clamp(p.Strength,0,100);SpatialAngle.Value=double.IsFinite(p.Angle)?Math.Clamp(p.Angle,15,90):45;for(int i=0;i<Math.Min(names.Length,p.Volumes.Length);i++){sliders[i].Value=Math.Clamp(p.Volumes[i],0,100);mutes[i].IsChecked=p.Mutes[i];for(int j=0;j<10;j++)eq[i][j].Value=Math.Clamp(p.Bands[i][j],-12,12);fxEnabled[i].IsChecked=p.Enabled[i];compressors[i].IsChecked=p.Compressors[i];gates[i].IsChecked=p.Gates[i];}Status.Text="Profile loaded. Start audio to apply safely.";}
 void ApplyProfile(object s,RoutedEventArgs e){AutoProfiles.IsChecked=false;Stop();int k=Profile.SelectedIndex;Latency.SelectedIndex=k==3?2:0;SpatialMode.SelectedIndex=k==3?0:3;SpatialStrength.Value=35;int channel=k==3?1:0;double[][] curves={new double[]{-3,-3,-2,-1,0,1,3,3,1,0},new double[]{2,2,1,0,0,0,1,1,0,0},new double[]{1,1,0,0,0,1,1,0,0,0},new double[10]};for(int j=0;j<10;j++)eq[channel][j].Value=curves[Math.Clamp(k,0,3)][j];fxEnabled[channel].IsChecked=true;Status.Text="Preset applied. Start audio to apply safely.";}
 void ExportProfile(object s,RoutedEventArgs e){try{var d=new Microsoft.Win32.SaveFileDialog{Filter="JSON profile|*.json",FileName="gaming-profile.json"};if(d.ShowDialog()==true)File.WriteAllText(d.FileName,JsonSerializer.Serialize(Snapshot()));}catch(Exception ex){Status.Text=ex.Message;}}
 void ImportProfile(object s,RoutedEventArgs e){try{var d=new Microsoft.Win32.OpenFileDialog{Filter="JSON profile|*.json"};if(d.ShowDialog()==true)Restore(JsonSerializer.Deserialize<GamingProfile>(File.ReadAllText(d.FileName))??throw new InvalidDataException("Empty profile"));}catch(Exception ex){Status.Text=ex.Message;}}
 void ProtectionTrip(string reason){Stop();Status.Text="PROTECTION STOP: "+reason+". Check routing before restarting.";try{Directory.CreateDirectory(Path.GetDirectoryName(settings)!);File.AppendAllText(Path.Combine(Path.GetDirectoryName(settings)!,"protection.log"),DateTimeOffset.Now.ToString("O")+" "+reason+Environment.NewLine);}catch{}}
 string GameFolder=>Path.Combine(Path.GetDirectoryName(settings)!,"games");
 void EditGameProfiles(object s,RoutedEventArgs e){Directory.CreateDirectory(GameFolder);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(GameFolder){UseShellExecute=true});}
 void SaveGameProfile(object s,RoutedEventArgs e){try{var d=new Microsoft.Win32.SaveFileDialog{InitialDirectory=GameFolder,Filter="JSON profile|*.json",FileName="game-process.json"};Directory.CreateDirectory(GameFolder);if(d.ShowDialog()==true)File.WriteAllText(d.FileName,JsonSerializer.Serialize(Snapshot()));}catch(Exception ex){Status.Text=ex.Message;}}
 void CheckGame(){try{string? match=null;if(AutoProfiles.IsChecked==true&&output!=null&&Directory.Exists(GameFolder)){var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var p in System.Diagnostics.Process.GetProcesses()){using(p){try{names.Add(p.ProcessName);}catch{}}}if(activeGame!=null&&names.Contains(Path.GetFileNameWithoutExtension(activeGame)))match=activeGame;else match=Directory.EnumerateFiles(GameFolder,"*.json").OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).FirstOrDefault(x=>names.Contains(Path.GetFileNameWithoutExtension(x)));}if(match==activeGame)return;if(baseline!=null)Restore(baseline,true);activeGame=null;if(match==null){baseline=null;GameStatus.Text="Default profile";return;}baseline??=Snapshot();Restore(JsonSerializer.Deserialize<GamingProfile>(File.ReadAllText(match))??throw new InvalidDataException("Empty game profile"),true);activeGame=match;GameStatus.Text="Active: "+Path.GetFileNameWithoutExtension(match)+" (live effects; buffer unchanged)";}catch(Exception ex){GameStatus.Text=ex.Message;}}
}
