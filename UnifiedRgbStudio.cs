using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace Bdm;
public partial class MainWindow {
 // The studio delegates to existing validated backend handlers. It never writes
 // directly or automatically switches between backends controlling the same device.
 static readonly string[] StudioRgbTokens={"signalrgb","ngenuity","hyperx","synapse","chroma","mystic","ledkeeper","lightkeeper","icue","lightingservice","armoury","aura","rgbfusion","lghub","l-connect","lconnect","ttrgb","tt rgb","thermaltake","nollie","openrgb"};
 string[] StudioConflicts(){
  int? own=openRgbBackend?.ProcessId;
  var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var p in Process.GetProcesses())using(p){try{
   if(p.Id!=own&&StudioRgbTokens.Any(t=>p.ProcessName.Contains(t,StringComparison.OrdinalIgnoreCase)))found.Add(p.ProcessName);
  }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
  return found.OrderBy(x=>x).ToArray();
 }
 int StudioChoice=>SignalRgbApi.ResolveEngine(StudioBackend.SelectedIndex,SignalRunning());
 void StudioBackendChanged(object sender,SelectionChangedEventArgs e)=>UpdateStudioBackend();
 void UpdateStudioBackend(){
  if(StudioStatus==null||StudioHelp==null)return;
  var choice=StudioChoice;
  StudioHelp.Text=choice switch{
   0=>"Multiple devices, zones and individual LEDs. Saved profiles restore after detection.",
   1=>"Windows LampArray devices; Windows controls access. Select one or all.",
   2=>"Local Chroma SDK for supported mice. Uniform color effects only.",
   3=>"Exact Viper 8KHz model; experimental static logo color only.",
   4=>"Exact HP Alloy Origins model; experimental per-LED USB lighting.",
   5=>"Select a supported hub and enter the actual configured LED counts.",
   6=>"Private LAN WLED; enter its address and scan. Uniform primary-segment effects.",
   7=>"Supported USB fan hubs; configure the existing port, LED count and zone. RGB only.",
   8=>"Configure the event effect in SteelSeries GG. This sends an activity value, not direct RGB.",
   9=>"SignalRGB controls devices globally; apply an installed effect. Optional Pro enables REST controls.",
   _=>"Choose a backend."
  };
  TextBlock? status=choice switch{0=>OpenRgbStatus,1=>DirectLampStatus,2=>SyncStatus,3=>NativeViperRgbStatus,4=>HyperXRgbStatus,5=>NollieStatus,6=>SyncStatus,7=>VendorFanStatus,8=>VendorStatus,9=>SignalStatus,_=>null};
  if(status!=null)StudioStatus.SetBinding(TextBlock.TextProperty,new Binding("Text"){Source=status,Mode=BindingMode.OneWay});
 }
 void StudioLoaded(object sender,RoutedEventArgs e)=>UpdateStudioBackend();
 void StudioScan(object sender,RoutedEventArgs e){
  if(lifecycleClosing)return;
  switch(StudioChoice){
   case 0:ScanUniversalRgb(sender,e);break;
   case 1:ScanDirectLamps(sender,e);break;
   case 2:StudioCheckConflicts(sender,e);break; // SDK opens a write session only after confirmation.
   case 3:ScanNativeLighting(sender,e);DetectViper(sender,e);break;
   case 4:ScanHyperXRgb(sender,e);break;
   case 5:ScanNollie(sender,e);break;
   case 6:DiscoverRgb(sender,e);break;
   case 7:ScanVendorFans(sender,e);break;
   case 8:StudioCheckConflicts(sender,e);break; // Registration remains explicit.
   case 9:DetectSignalRgb(sender,e);break;
  }
 }
 void StudioScanAll(object sender,RoutedEventArgs e){
  if(lifecycleClosing)return;
  ScanAllRgb(sender,e);StudioCheckConflicts(sender,e);
  // WLED requires a user-provided address; no LAN sweep.
  // OpenRGB's bus probing remains behind its existing confirmation.
  if(!SignalRunning()&&!rgbBusy&&!chromaBusy&&chromaSession==null&&universalStop==null&&!wledBusy)ScanUniversalRgb(sender,e);
 }
 void StudioConfigure(object sender,RoutedEventArgs e){
  FrameworkElement target=StudioChoice switch{
   0=>StudioOpenRgbAnchor,1=>DirectLampDevices,2=>SyncChroma,3=>StudioViperAnchor,
   4=>StudioHyperXAnchor,5=>StudioNollieAnchor,6=>StudioWledAnchor,7=>StudioFanAnchor,8=>StudioGameSenseAnchor,9=>SignalAnchor,_=>StudioBackend
  };
  // Cooling bridge uses the same controls, not a second potentially conflicting configuration.
  for(DependencyObject? p=target;p!=null;p=LogicalTreeHelper.GetParent(p)){
   if(p is Expander expander)expander.IsExpanded=true;
   if(p is TabItem tab)tab.IsSelected=true;
  }
  target.Dispatcher.BeginInvoke(new Action(()=>target.BringIntoView()),System.Windows.Threading.DispatcherPriority.Loaded);
 }
 void StudioApply(object sender,RoutedEventArgs e){
  if(lifecycleClosing)return;
  if(StudioChoice==9){StartSignalRgb(sender,e);return;}
  if(SignalRunning()){StudioConflictStatus.Text="Close SignalRGB before applying another RGB engine.";return;}
  if(StudioChoice!=0&&(rgbBusy||chromaBusy||chromaSession!=null||universalStop!=null||wledBusy)){
   StudioConflictStatus.Text="Stop the active RGB backend first; no additional write started.";return;
  }
  StudioConflictStatus.Text="";
  switch(StudioChoice){
   case 0:StartUniversalRgb(sender,e);break;
   case 1:StartDirectSelected(sender,e);break;
   case 2:StartChromaSelected(sender,e);break;
   case 3:ApplyNativeViperRgb(sender,e);break;
   case 4:StartHyperXRgb(sender,e);break;
   case 5:StartNollie(sender,e);break;
   case 6:SyncWled.IsChecked=true;SyncChroma.IsChecked=false;StartUniversalSync(sender,e);break;
   case 7:StartVendorRgb(sender,e);break;
   case 8:VendorTest(sender,e);break;
  }
 }
 void StudioStop(object sender,RoutedEventArgs e){
  if(signalSession){StopSignalRgb(sender,e);return;}
  CancelUniversalRgb();directLampStop?.Cancel();hyperXRgbStop?.Cancel();nollieStop?.Cancel();
  universalStop?.Cancel();liveRgbStop?.Cancel();
  if(studioVendorRgbActive)vendorFanStop?.Cancel(); // Never cancel a cooling boost here.
  if(universalStop==null&&chromaSession!=null&&!chromaBusy)StopChroma(sender,e);
  if(StudioChoice==8)VendorStop(sender,e);
  DisarmReservation();
  StudioConflictStatus.Text="Stop requested. One-shot writes may retain their last color; check backend status.";
 }
 void StudioCheckConflicts(object sender,RoutedEventArgs e){
  var found=StudioConflicts();
  StudioConflictStatus.Text=found.Length==0?"No known competing RGB processes detected. Check Windows lighting ownership too.":"Potential competing controllers: "+string.Join(", ",found)+". Close or disable their RGB ownership before applying. Chroma and GameSense require their own vendor runtime.";
 }
 void StudioGold(object sender,RoutedEventArgs e){
  RgbEffect.SelectedIndex=6;RgbHex.Text="#FFFFFF";StartLightingPreview(sender,e);
 }
}
