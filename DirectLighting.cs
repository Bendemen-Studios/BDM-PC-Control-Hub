using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Bdm;
public partial class MainWindow {
 static readonly HttpClient directLightingHttp=new(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(4)};
 async Task<string> RunLightingCommand(params string[] args){
  var address=lightingAddress;
  if(address!=WledAddress.Text.Trim()||!IPAddress.TryParse(address,out var ip)||ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork||ip.ToString()!=address)throw new InvalidOperationException("Discover a private WLED IPv4 address first.");
  var a=ip.GetAddressBytes();if(!(a[0]==10||a[0]==172&&a[1]>=16&&a[1]<=31||a[0]==192&&a[1]==168))throw new InvalidOperationException("Private LAN only.");
  var uri=new Uri("http://"+address+"/");
  using var response=await directLightingHttp.GetAsync(new Uri(uri,"json/info"));response.EnsureSuccessStatusCode();using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());var root=doc.RootElement;
  if(!root.TryGetProperty("ver",out _)||!root.TryGetProperty("leds",out _)||!root.TryGetProperty("mac",out var mac)||!Regex.IsMatch(mac.GetString()??"","^[0-9a-fA-F]{12}$"))throw new InvalidOperationException("WLED identity not confirmed.");
  var listing="0: WLED "+address+" / "+mac.GetString();
  if(args.Length==1&&args[0]=="--list-devices")return listing;
  if(args.Length!=6||args[0]!="--device"||args[1]!="0"||args[2]!="--mode"||args[3]!="static"||args[4]!="--color"||!Regex.IsMatch(args[5],"^[0-9a-fA-F]{6}$"))throw new InvalidOperationException("Unsupported lighting command.");
  if(listing!=RgbDevices.Text.Trim()||address!=WledAddress.Text.Trim())throw new InvalidOperationException("Device identity changed; discover again.");
  var hex=args[5];var rgb=new[]{Convert.ToInt32(hex[..2],16),Convert.ToInt32(hex.Substring(2,2),16),Convert.ToInt32(hex.Substring(4,2),16)};
  using var body=new StringContent(JsonSerializer.Serialize(new{on=true,seg=new[]{new{id=0,fx=0,col=new[]{rgb}}}}),Encoding.UTF8,"application/json");using var result=await directLightingHttp.PostAsync(new Uri(uri,"json/state"),body);result.EnsureSuccessStatusCode();return listing;
 }
}
