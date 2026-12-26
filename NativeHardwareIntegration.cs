using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 static void ValidateViperFeatureLength(SafeFileHandle h){
  if(!HidD_GetPreparsedData(h,out var data))throw new InvalidOperationException("Cannot verify HID capabilities; no request sent.");
  try{var caps=Marshal.AllocHGlobal(64);try{if(HidP_GetCaps(data,caps)!=0x00110000||Marshal.ReadInt16(caps,8)!=91)throw new InvalidOperationException("Unexpected HID feature report length; no request sent.");}finally{Marshal.FreeHGlobal(caps);}}finally{HidD_FreePreparsedData(data);}
 }
 (byte Slot,byte Code)? nativePollingBackup;
 void RememberNativePolling(byte slot,byte code)=>nativePollingBackup=(slot,code);
 bool nativeReadinessBusy;
 async void ScanNativeHardwareReadiness(object sender,RoutedEventArgs e){
  if(nativeReadinessBusy)return;nativeReadinessBusy=true;NativeHardwareReport.Text="Scanning...";
  try{NativeHardwareReport.Text=await Task.Run(()=>{
   var lines=new List<string>();
   void Probe(string name,Func<string> read){try{lines.Add(name+":\n"+read());}catch(Exception ex){lines.Add(name+": "+ex.Message);}}
   Probe("Viper",ProbeViperLighting);Probe("HyperX",()=>ProbeLightingHid("03f0","0591","Alloy Origins"));Probe("MSI",ProbeMsiInventory);
   Probe("Seiren Emote",()=>ProbeLightingHid("1532","0524","Seiren")+"\n"+ProbeLightingHid("1532","0f1b","Seiren secondary"));
   lines.Add("SteelSeries: use existing audio endpoint diagnostics. No physical RGB, microphone display or cooling writes in this scan.");return string.Join("\n\n",lines);
  });}catch(Exception ex){NativeHardwareReport.Text=ex.Message;}finally{nativeReadinessBusy=false;}
 }
 async void RestoreNativePolling(object sender,RoutedEventArgs e){
  if(viperBusy)return;if(nativePollingBackup is not { } backup){ViperStatus.Text="No previous polling value captured in this session.";return;}
  if(VendorProcesses().Any(n=>new[]{"razer","synapse","signalrgb"}.Any(x=>n.Contains(x,StringComparison.OrdinalIgnoreCase)))){ViperStatus.Text="Close competing software first.";return;}
  if(MessageBox.Show($"Restore polling code {backup.Code:X2} to slot {backup.Slot} on the connected Viper? Confirm this is the same physical mouse.","Experimental restore",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  viperBusy=true;try{var actual=await Task.Run(()=>{using var h=OpenViper();var current=ExchangeViper(h,0xc0,backup.Slot,0);if(!new byte[]{1,2,4,8,16,64}.Contains(current))throw new InvalidOperationException("Unknown current code; no write sent.");if(current!=backup.Code)ExchangeViper(h,0x40,backup.Slot,backup.Code);return ExchangeViper(h,0xc0,backup.Slot,0);});if(actual==backup.Code){nativePollingBackup=null;ViperStatus.Text="Previous polling code restored and read back; persistence untested.";}else ViperStatus.Text="Restore mismatch; no automatic retry.";}catch(Exception ex){ViperStatus.Text=ex.Message;}finally{viperBusy=false;}
 }
}
