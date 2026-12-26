using System.IO;
using System.Text.Json;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 public sealed record PeripheralSlotAudit(int Slot,int PollingHz,DpiSlotSnapshot Dpi);
 public sealed record PeripheralAudit(int Schema,string Device,DateTimeOffset Captured,PeripheralSlotAudit[] Slots);
 static int DecodePolling(byte code)=>code switch {1=>8000,2=>4000,4=>2000,8=>1000,16=>500,64=>125,_=>throw new InvalidOperationException("Unknown polling code; audit stopped.")};
 async void ExportPeripheralAudit(object sender,RoutedEventArgs e){
  if(viperBusy)return;viperBusy=true;
  try{
   if(VendorProcesses().Any(n=>new[]{"razer","synapse","signalrgb"}.Any(x=>n.Contains(x,StringComparison.OrdinalIgnoreCase))))throw new InvalidOperationException("Close competing software first.");
   var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Peripheral audit (*.json)|*.json",FileName="Viper-hardware-audit.json"};if(dialog.ShowDialog()!=true)return;
   var audit=await Task.Run(()=>{using var h=OpenViper();var slots=new List<PeripheralSlotAudit>();for(byte slot=1;slot<=5;slot++){var dpi=DecodeDpiSnapshot(ReadViperDpiReport(h,slot),slot);var hz=DecodePolling(ExchangeViper(h,0xc0,slot,0));slots.Add(new(slot,hz,dpi));}return new PeripheralAudit(1,"1532:0091",DateTimeOffset.UtcNow,slots.ToArray());});
   File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(audit,new JsonSerializerOptions{WriteIndented=true}));
   ViperStatus.Text=string.Join(Environment.NewLine,audit.Slots.Select(s=>$"Slot {s.Slot}: {s.PollingHz} Hz; {s.Dpi.Stages.Length} DPI stages; active {s.Dpi.Active}"))+Environment.NewLine+"Read-only audit exported; no configuration writes or onboard restore.";
  }catch(Exception ex){ViperStatus.Text=ex.Message;}finally{viperBusy=false;}
 }
 void ValidateLocalPeripheral(object sender,RoutedEventArgs e){
  try{var name=PeripheralName.Text.Trim();if(name.Length==0||name.Length>200)throw new FormatException("Enter a device name.");if(!int.TryParse(PeripheralDpi.Text,out int dpi)||dpi<100||dpi>50000)throw new FormatException("Invalid DPI.");if(!int.TryParse(PeripheralPolling.Text,out int hz)||hz<125||hz>8000)throw new FormatException("Invalid polling rate.");if(name.Equals("Razer Viper 8KHz",StringComparison.OrdinalIgnoreCase)&&(dpi>20000||!new[]{125,500,1000,2000,4000,8000}.Contains(hz)))throw new FormatException("Viper preview supports DPI 100-20000 and polling 125/500/1000/2000/4000/8000.");if(PeripheralMacro.Text.Length>16000||PeripheralButtons.Text.Length>16000)throw new FormatException("Macro or mapping text exceeds 16000 characters.");PeripheralStatus.Text="Local profile values validated. Macro and mapping text is stored only; no hardware commands executed.";}catch(Exception ex){PeripheralStatus.Text=ex.Message;}
 }
}
