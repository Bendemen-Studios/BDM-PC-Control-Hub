using System.Windows;
using System.Net.Http;
using System.Text.Json;
using System.Diagnostics;
namespace Bdm;
public partial class MainWindow {
 CancellationTokenSource? universalStop;
 async void StartUniversalSync(object sender,RoutedEventArgs e){
  if(SignalRunning()){SyncStatus.Text="Close SignalRGB first.";return;}
  if(universalStop!=null||rgbBusy||wledBusy||chromaBusy||chromaSession!=null)return;
  bool w=SyncWled.IsChecked==true,c=SyncChroma.IsChecked==true;
  if(!w&&!c){SyncStatus.Text="Select an output.";return;}
  LightingProfile profile;
  try{profile=ReadLighting();if(profile.Effect==2)throw new InvalidOperationException("Wave is preview-only; no per-LED addressing.");}catch(Exception ex){SyncStatus.Text=ex.Message;return;}
  if(MessageBox.Show("Apply shared lighting to selected outputs? Disable competing lighting first. WLED retains the last color; Chroma is released on stop.","Lighting synchronization",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  using var stop=new CancellationTokenSource();universalStop=stop;SyncStart.IsEnabled=false;
  var address=lightingAddress;var listing=RgbDevices.Text.Trim();var vendors=VendorProcesses().ToHashSet(StringComparer.OrdinalIgnoreCase);
  try{
   DisarmReservation();
   if(w&&(string.IsNullOrWhiteSpace(listing)||(await RunLightingCommand("--list-devices")).Trim()!=listing))throw new InvalidOperationException("Discover WLED first.");
   stop.Token.ThrowIfCancellationRequested();
   if(c){using var body=ChromaJson(new {title="BDM PC Control Hub",description="Synchronized mouse lighting",author=new {name="Bendemen",contact="info@bendemen.nl"},device_supported=new[]{"mouse"},category="application"});using var response=await chromaHttp.PostAsync("http://localhost:54235/razer/chromasdk",body);response.EnsureSuccessStatusCode();using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());chromaSession=ValidateChromaUri(doc.RootElement.GetProperty("uri").GetString());chromaHeartbeat.Tick-=ChromaTick;chromaHeartbeat.Tick+=ChromaTick;chromaHeartbeat.Start();}
   var clock=Stopwatch.StartNew();
   while(!stop.IsCancellationRequested&&!liveRgbClosing){
    if(SignalRunning())throw new InvalidOperationException("SignalRGB started; stopping shared lighting.");
    if(VendorProcesses().Any(v=>!vendors.Contains(v)))throw new InvalidOperationException("New vendor controller detected; stopped.");
    if(w&&(address!=lightingAddress||listing!=RgbDevices.Text.Trim()))throw new InvalidOperationException("WLED selection changed.");
    try{profile=ReadLiveLighting();}catch(FormatException){SyncStatus.Text="Enter #RRGGBB; previous color held.";await Task.Delay(500,stop.Token);continue;}
    if(profile.Effect==2)throw new InvalidOperationException("Wave requires a per-LED backend.");
    var hex=ScreenSaverFrameColor(LiveColor(profile.Hex,profile.Effect,profile.Brightness,profile.Speed,clock.Elapsed.TotalSeconds,ReactiveLevel(profile)));
    if(w){await RunLightingCommand("--device","0","--mode","static","--color",hex);}
    stop.Token.ThrowIfCancellationRequested();
    if(c){while(chromaBusy){await Task.Delay(50,stop.Token);}var session=chromaSession??throw new InvalidOperationException("Chroma session lost.");chromaBusy=true;try{int color=LightingColor.Chroma(hex);await ChromaRequest(HttpMethod.Put,new Uri(session,"mouse"),new {effect="CHROMA_STATIC",param=new {color}});}finally{chromaBusy=false;}}
    SyncStatus.Text="Accepted: #"+hex+" | "+(w?"WLED ":"")+(c?"Chroma":"")+". Verify visually.";
    await Task.Delay(TimeSpan.FromMilliseconds(c&&!w?500:3000),stop.Token);
   }
  }catch(OperationCanceledException){SyncStatus.Text=w?"Stopped; WLED retains last color.":"Stopped; Chroma released.";}catch(Exception ex){SyncStatus.Text="Stopped: "+ex.Message+". Some outputs may retain the last color.";}
  finally{if(c){while(chromaBusy)await Task.Delay(50);try{await ReleaseChroma();}catch{SyncStatus.Text+=" Chroma release failed; session should expire.";}}universalStop=null;SyncStart.IsEnabled=true;}
 }
 void StopUniversalSync(object sender,RoutedEventArgs e){universalStop?.Cancel();}
}
