using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
namespace Bdm;
internal sealed class SignalRgbApi(HttpClient http){
 internal const string Sakura="BDM Sakura Black White Gold", Blackout="BDM Blackout";
 internal static string EffectUrl(string name){
  if(string.IsNullOrWhiteSpace(name)||name.Length>200||name.Any(char.IsControl))throw new ArgumentException("Enter a valid SignalRGB effect name.");
  return "signalrgb://effect/apply/"+Uri.EscapeDataString(name.Trim());
 }
 internal sealed record Lighting(string Id,string Name,bool Enabled,int Brightness);
 internal sealed class ProRequired():InvalidOperationException("SignalRGB REST API requires Pro or sign-in (HTTP 403)."){}
 async Task<JsonDocument> Request(HttpMethod method,string path,object? body=null){
  using var req=new HttpRequestMessage(method,"http://127.0.0.1:16038/api/v1/"+path);
  if(body!=null)req.Content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json");
  using var response=await http.SendAsync(req);
  if(response.StatusCode==HttpStatusCode.Forbidden)throw new ProRequired();
  response.EnsureSuccessStatusCode();
  var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
  if(!doc.RootElement.TryGetProperty("status",out var status)||status.GetString()!="ok"){doc.Dispose();throw new InvalidOperationException("SignalRGB did not acknowledge the request.");}
  return doc;
 }
 internal async Task<Lighting> Current(){
  using var doc=await Request(HttpMethod.Get,"lighting");
  var d=doc.RootElement.GetProperty("data");var a=d.GetProperty("attributes");
  return new(d.GetProperty("id").GetString()??"",a.GetProperty("name").GetString()??"",a.GetProperty("enabled").GetBoolean(),a.GetProperty("global_brightness").GetInt32());
 }
 internal async Task Apply(string name){
  using var doc=await Request(HttpMethod.Get,"lighting/effects");
  var matches=doc.RootElement.GetProperty("data").GetProperty("items").EnumerateArray().Where(e=>e.GetProperty("attributes").GetProperty("name").GetString()==name).ToArray();
  if(matches.Length!=1)throw new InvalidOperationException("Install the exact named effect in SignalRGB first (or resolve duplicate names).");
  var id=matches[0].GetProperty("id").GetString()??throw new InvalidOperationException("Effect ID unavailable.");
  using var result=await Request(HttpMethod.Post,"lighting/effects/"+Uri.EscapeDataString(id)+"/apply");
 }
 internal async Task Enable(bool enabled){using var doc=await Request(HttpMethod.Patch,"lighting/enabled",new{enabled});}
 internal async Task Brightness(int brightness){using var doc=await Request(HttpMethod.Patch,"lighting/global_brightness",new{global_brightness=Math.Clamp(brightness,0,100)});}
 internal static bool StartupAllowed(bool enabled,bool windowsStartup,bool recovery,int selected)=>enabled&&windowsStartup&&!recovery&&selected is 9 or 10;
 internal static int StartupSeconds(int index)=>index switch{0=>5,1=>10,2=>20,3=>30,_=>10};
 internal static bool NeedsBlackout(bool startup,bool screensaver)=>startup||screensaver;
 internal static int ResolveEngine(int selected,bool signalRunning)=>selected==10?(signalRunning?9:0):selected;
}
