using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 static readonly HttpClient chromaHttp = new(new HttpClientHandler { UseProxy=false, AllowAutoRedirect=false }) { Timeout=TimeSpan.FromSeconds(3) };
 Uri? chromaSession;
 bool chromaBusy;
 string? chromaStaticHex;bool chromaStaticBlackout;
 readonly System.Windows.Threading.DispatcherTimer chromaHeartbeat = new() { Interval=TimeSpan.FromSeconds(1) };
 static StringContent ChromaJson(object value)=>new(JsonSerializer.Serialize(value),Encoding.UTF8,"application/json");
 static Uri ValidateChromaUri(string? value){
  if(!Uri.TryCreate(value,UriKind.Absolute,out var uri)||uri.Scheme!="http"||uri.Host!="localhost"&&uri.Host!="127.0.0.1"||uri.Port<1024||uri.UserInfo.Length!=0||uri.Query.Length!=0||uri.Fragment.Length!=0||uri.AbsolutePath!="/chromasdk")throw new InvalidOperationException("Unexpected Chroma session address.");
  return new Uri(uri.AbsoluteUri.TrimEnd('/')+"/");
 }
 async Task ChromaRequest(HttpMethod method,Uri uri,object? body=null){using var req=new HttpRequestMessage(method,uri);if(body!=null)req.Content=ChromaJson(body);using var response=await chromaHttp.SendAsync(req);response.EnsureSuccessStatusCode();if(method==HttpMethod.Put){using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());if(!doc.RootElement.TryGetProperty("result",out var result)||result.GetInt32()!=0)throw new InvalidOperationException("Chroma SDK rejected the request.");}}
 async Task ReleaseChroma(){chromaHeartbeat.Stop();var session=chromaSession;chromaSession=null;chromaStaticHex=null;if(session!=null)await ChromaRequest(HttpMethod.Delete,new Uri(session.AbsoluteUri.TrimEnd('/')));}
 async void ChromaTick(object? sender,EventArgs e){if(chromaBusy||chromaSession==null)return;chromaBusy=true;try{if(SignalRunning()){await ReleaseChroma();ChromaStatus.Text="SignalRGB started; Chroma released.";return;}await ChromaRequest(HttpMethod.Put,new Uri(chromaSession,"heartbeat"));
  if(universalStop==null&&chromaStaticHex!=null&&chromaStaticBlackout!=saverBlackout){
   bool blackout=saverBlackout;int color=LightingColor.Chroma(ScreenSaverPolicy.Color(chromaStaticHex,blackout));
   await ChromaRequest(HttpMethod.Put,new Uri(chromaSession,"mouse"),new {effect="CHROMA_STATIC",param=new {color}});chromaStaticBlackout=blackout;
  }}catch(Exception ex){chromaHeartbeat.Stop();try{await ReleaseChroma();}catch{}ChromaStatus.Text="Session stopped: "+ex.Message;}finally{chromaBusy=false;}}
 async void ApplyChroma(object sender,RoutedEventArgs e){if(SignalRunning()||signalSession){ChromaStatus.Text="Close SignalRGB and stop the bridge first.";return;}if(chromaBusy||universalStop!=null)return;chromaBusy=true;try{
  var profile=ReadLighting();var hex=LightingColor.Static(profile.Hex,profile.Brightness);
  if(MessageBox.Show("Apply the preview color to Chroma-compatible mice through the local Razer SDK? Existing lighting may be overridden until released.","Razer Chroma",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  if(chromaSession==null){using var body=ChromaJson(new {title="BDM PC Control Hub",description="Mouse lighting",author=new {name="Bendemen",contact="info@bendemen.nl"},device_supported=new[]{"mouse"},category="application"});using var response=await chromaHttp.PostAsync("http://localhost:54235/razer/chromasdk",body);response.EnsureSuccessStatusCode();using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());chromaSession=ValidateChromaUri(doc.RootElement.GetProperty("uri").GetString());}
  bool blackout=saverBlackout;int color=LightingColor.Chroma(ScreenSaverPolicy.Color(hex,blackout));
  await ChromaRequest(HttpMethod.Put,new Uri(chromaSession,"mouse"),new {effect="CHROMA_STATIC",param=new {color}});
  chromaStaticHex=hex;chromaStaticBlackout=blackout;chromaHeartbeat.Tick-=ChromaTick;chromaHeartbeat.Tick+=ChromaTick;chromaHeartbeat.Start();ChromaStatus.Text="SDK accepted #"+hex+" for the mouse. Verify visually; Razer SDK required.";
 }catch(Exception ex){try{await ReleaseChroma();}catch{}ChromaStatus.Text=ex.Message;}finally{chromaBusy=false;}}
 async void StopChroma(object sender,RoutedEventArgs e){if(chromaBusy||universalStop!=null)return;chromaBusy=true;try{await ReleaseChroma();ChromaStatus.Text="Session released.";}catch(Exception ex){ChromaStatus.Text="Release failed; SDK session should expire: "+ex.Message;}finally{chromaBusy=false;}}
 void CloseChroma(){chromaHeartbeat.Stop();var session=chromaSession;chromaSession=null;chromaStaticHex=null;if(session!=null)_=Task.Run(async()=>{try{await ChromaRequest(HttpMethod.Delete,new Uri(session.AbsoluteUri.TrimEnd('/')));}catch{}});}
}
