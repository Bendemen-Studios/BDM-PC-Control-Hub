using System.Windows;
using System.Globalization;
namespace Bdm;
public partial class MainWindow {
 string? reservedListing, reservedAddress;
 HashSet<int> reservedIndices=new();
 HashSet<string> reservedVendors=new(StringComparer.OrdinalIgnoreCase);
 void ArmRgbTakeover(object sender,RoutedEventArgs e){
  try{
   if(rgbBusy||string.IsNullOrWhiteSpace(RgbDevices.Text)||lightingAddress==null)throw new InvalidOperationException("Discover devices first and stop live RGB.");
   var ids=ReadPreferences().Where(x=>x.Priority=="bdm").Select(x=>x.Index).ToHashSet();
   if(ids.Count==0||ids.Any(i=>!System.Text.RegularExpressions.Regex.IsMatch(RgbDevices.Text,@"(?m)^\s*"+i+@":\s*\S")))throw new InvalidOperationException("Select verified BDM device priorities first.");
   if(System.Windows.MessageBox.Show("Allow automatic game-profile lighting this session for the selected BDM devices? Disable competing lighting for these devices first. This is not an exclusive hardware lock.","BDM priority",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes){DisarmReservation();return;}
   reservedListing=RgbDevices.Text;reservedAddress=lightingAddress;reservedIndices=ids;reservedVendors=VendorProcesses().ToHashSet(StringComparer.OrdinalIgnoreCase);
   RgbStatus.Text="Session reservation armed; next matching game profile can start automatically.";
  }catch(Exception ex){DisarmReservation();RgbStatus.Text=ex.Message;}
 }
 void DisarmRgbTakeover(object sender,RoutedEventArgs e)=>DisarmReservation();
 void DisarmReservation(){reservedListing=null;reservedAddress=null;reservedIndices.Clear();liveRgbStop?.Cancel();if(RgbAutoTakeover!=null)RgbAutoTakeover.IsChecked=false;}
 bool AutoReservationValid(int[] ids)=>!liveRgbClosing&&RgbAutoTakeover.IsChecked==true&&reservedListing!=null&&reservedListing==RgbDevices.Text&&reservedAddress==lightingAddress&&ids.Length>0&&ids.All(reservedIndices.Contains)&&!VendorProcesses().Any(v=>!reservedVendors.Contains(v));
 async void TryAutomaticRgb(){
  if(RgbAutoTakeover.IsChecked!=true)return;
  var game=combinedActive;
  try{
   for(int i=0;rgbBusy&&i<80;i++)await Task.Delay(250);
   if(rgbBusy||game!=combinedActive||liveRgbClosing)return;
   var ids=ReadPreferences().Where(x=>x.Priority=="bdm").Select(x=>x.Index).ToArray();
   if(!AutoReservationValid(ids))return;
   RgbLiveIndices.Text=string.Join(",",ids.Select(i=>i.ToString(CultureInfo.InvariantCulture)));
   RgbExclusive.IsChecked=true;await RunLiveRgb(true);
  }catch(Exception ex){RgbExclusive.IsChecked=false;RgbStatus.Text=ex.Message;}
 }
}
