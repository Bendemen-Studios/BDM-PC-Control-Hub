using System.Runtime.InteropServices;
using System.Windows;
using System.Text.RegularExpressions;
namespace Bdm;
public partial class MainWindow {
 static string[] PresentHidIds(){
  for(int attempt=0;attempt<3;attempt++){
   uint r=CM_Get_Device_ID_List_SizeW(out uint n,"HID",PresentHid);
   if(r!=0||n==0||n>1000000)throw new InvalidOperationException($"HID enumeration: {r:X}");
   var b=new char[(int)n];r=CM_Get_Device_ID_ListW("HID",b,n,PresentHid);
   if(r==0x1A)continue;
   if(r!=0)throw new InvalidOperationException($"HID enumeration: {r:X}");
   return new string(b).Split('\0',StringSplitOptions.RemoveEmptyEntries);
  }
  throw new InvalidOperationException("Device list changed; retry.");
 }
 void DetectHyperX(object sender,RoutedEventArgs e){try{
  var ids=PresentHidIds().Where(x=>Regex.IsMatch(x,@"^HID\\VID_03F0&PID_0591(?:&|\\)",RegexOptions.IgnoreCase)).ToArray();
  HyperXStatus.Text=ids.Length==0?"No Kingston/HP HID candidates found.":"Alloy Origins matching captured VID/PID:\n"+string.Join("\n",ids);
  HyperXStatus.Text+="\nUse Lighting studio for independent device discovery. No hardware writes sent.";
 }catch(Exception ex){HyperXStatus.Text=ex.Message;}}
 void PreviewViperPolling(object sender,RoutedEventArgs e){try{
  int hz=int.Parse(ViperPolling.Text);if(!new[]{125,500,1000,2000,4000,8000}.Contains(hz))throw new FormatException("Unsupported polling rate.");
  ViperStatus.Text=$"Protocol diagnostic: transaction 09, class 00, command 40, rate byte {8000/hz:X2}. No hardware write. Windows transport and storage semantics require validation.";
 }catch(Exception ex){ViperStatus.Text=ex.Message;}}
}
