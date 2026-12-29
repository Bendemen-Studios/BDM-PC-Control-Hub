using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 // GameSense uses the local SteelSeries Engine HTTP API, not direct HID access.
 static readonly HttpClient vendorHttp = new(new HttpClientHandler { UseProxy=false, AllowAutoRedirect=false }) { Timeout=TimeSpan.FromSeconds(3) };
 const string VendorGame="BDM_PC_CONTROL_HUB";
 bool vendorBusy;
 async Task<Uri> GameSenseAddress(){
 var path=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"SteelSeries","SteelSeries Engine 3","coreProps.json");
 using var doc=JsonDocument.Parse(await System.IO.File.ReadAllTextAsync(path));
 var address=doc.RootElement.GetProperty("address").GetString();
 if(!Uri.TryCreate("http://"+address,UriKind.Absolute,out var uri)||!System.Net.IPAddress.TryParse(uri.Host,out var ip)||!System.Net.IPAddress.IsLoopback(ip)||uri.AbsolutePath!="/"||uri.UserInfo.Length!=0||uri.Query.Length!=0||uri.Fragment.Length!=0)throw new InvalidOperationException("Invalid local GameSense address.");
 return uri;
 }
 async Task VendorPost(Uri uri,string route,object body){using var content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json");using var response=await vendorHttp.PostAsync(new Uri(uri,route),content);response.EnsureSuccessStatusCode();}
 async void VendorRegister(object sender,RoutedEventArgs e){if(vendorBusy)return;vendorBusy=true;try{var uri=await GameSenseAddress();await VendorPost(uri,"game_metadata",new {game=VendorGame,game_display_name="BDM PC Control Hub",developer="Bendemen"});await VendorPost(uri,"register_game_event",new {game=VendorGame,@event="BDM_ACTIVITY",min_value=0,max_value=100,icon_id=0});VendorStatus.Text="GameSense registration accepted. Configure BDM_ACTIVITY in SteelSeries GG before sending events.";}catch(Exception ex){VendorStatus.Text="GameSense: "+ex.Message;}finally{vendorBusy=false;}}
 async void VendorTest(object sender,RoutedEventArgs e){if(SignalRunning()||signalSession){VendorStatus.Text="Close SignalRGB and stop the bridge first.";return;}if(vendorBusy)return;vendorBusy=true;try{if(System.Windows.MessageBox.Show("Send one activity event to SteelSeries GG? Your configured GameSense effects may activate.","GameSense",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;var uri=await GameSenseAddress();await VendorPost(uri,"game_event",new {game=VendorGame,@event="BDM_ACTIVITY",data=new {value=(int)VendorValue.Value}});VendorStatus.Text="Event accepted by GG. Lighting is controlled by GG, not BDM.";}catch(Exception ex){VendorStatus.Text="GameSense: "+ex.Message;}finally{vendorBusy=false;}}
 async void VendorStop(object sender,RoutedEventArgs e){if(vendorBusy)return;vendorBusy=true;try{await VendorPost(await GameSenseAddress(),"stop_game",new {game=VendorGame});VendorStatus.Text="Stop requested for BDM GameSense integration.";}catch(Exception ex){VendorStatus.Text="GameSense: "+ex.Message;}finally{vendorBusy=false;}}
}
