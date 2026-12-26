using System.Windows;
using Microsoft.Win32.SafeHandles;
namespace Bdm;
public partial class MainWindow {
 static byte[] ReadViperDpiReport(SafeFileHandle h,byte slot){
  var b=new byte[91]; b[2]=9;b[6]=0x50;b[7]=4;b[8]=0x86;b[9]=slot;
  for(int i=3;i<=88;i++)b[89]^=b[i];
  if(!HidD_SetFeature(h,b,b.Length))throw new InvalidOperationException("DPI query failed.");
  System.Threading.Thread.Sleep(35);var r=new byte[91];
  if(!HidD_GetFeature(h,r,r.Length))throw new InvalidOperationException("DPI response unavailable.");
  byte crc=0;for(int i=3;i<=88;i++)crc^=r[i];
  if(r[0]!=0||r[1]!=2||r[2]!=9||r[6]!=0x50||r[7]!=4||r[8]!=0x86||r[9]!=slot||r[89]!=crc)throw new InvalidOperationException("Unexpected DPI response; stopped.");
  return r;
 }
 async void ReadNativeDpi(object sender,RoutedEventArgs e){
  if(viperBusy)return;viperBusy=true;
  try{byte slot=byte.Parse(ViperHardwareSlot.Text);if(slot<1||slot>5)throw new FormatException("Slot must be 1-5.");
   if(VendorProcesses().Any(n=>new[]{"razer","synapse","signalrgb"}.Any(x=>n.Contains(x,StringComparison.OrdinalIgnoreCase))))throw new InvalidOperationException("Close competing software first.");
   var result=await Task.Run(()=>{using var h=OpenViper();var r=ReadViperDpiReport(h,slot);int count=r[11],active=r[10];if(count<1||count>5||active<1||active>count)throw new InvalidOperationException("Unknown DPI stage layout.");var lines=new List<string>();for(int i=0;i<count;i++){int j=12+i*7;int x=(r[j+1]<<8)|r[j+2],y=(r[j+3]<<8)|r[j+4];if(r[j]!=i+1||x<100||x>20000||y<100||y>20000)throw new InvalidOperationException("Unknown DPI stage encoding.");lines.Add($"Stage {i+1}: X {x}, Y {y}");}return $"Slot {slot}, active stage {active}\n"+string.Join("\n",lines);});
   ViperStatus.Text=result+"\nRead-only query; no settings changed.";
  }catch(Exception ex){ViperStatus.Text=ex.Message;}finally{viperBusy=false;}
 }
}
