using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 [DllImport("hid.dll")] [return:MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr data);
 [DllImport("hid.dll")] [return:MarshalAs(UnmanagedType.U1)] static extern bool HidD_FreePreparsedData(IntPtr data);
 [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data,IntPtr caps);
 static string ProbeViperLighting()=>ProbeLightingHid("1532","0091","Viper 8KHz");
 static string ProbeLightingHid(string vid,string pid,string name){
  var g=new Guid("4d1e55b2-f16f-11cf-88cb-001111000030");
  if(CM_Get_Device_Interface_List_SizeW(out uint n,ref g,null,0)!=0||n<2||n>1000000)throw new InvalidOperationException("HID enumeration failed.");
  var b=new char[(int)n];if(CM_Get_Device_Interface_ListW(ref g,null,b,n,0)!=0)throw new InvalidOperationException("HID list changed; retry.");
  var paths=new string(b).Split('\0',StringSplitOptions.RemoveEmptyEntries).Where(p=>System.Text.RegularExpressions.Regex.IsMatch(p,$@"vid_{vid}&pid_{pid}(?:&|#)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToArray();
  if(paths.Length==0)return name+" not detected.";
  var rows=new List<string>();
  foreach(var path in paths){
   using var h=CreateFileW(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero);
   if(h.IsInvalid){rows.Add(path+" : metadata access unavailable");continue;}
   if(!HidD_GetPreparsedData(h,out var data)){rows.Add(path+" : capabilities unavailable");continue;}
   try{var caps=Marshal.AllocHGlobal(64);try{if(HidP_GetCaps(data,caps)!=0x00110000){rows.Add(path+" : capability query failed");continue;}
    int U(int offset)=>unchecked((ushort)Marshal.ReadInt16(caps,offset));
    rows.Add($"{path}\nUsage page 0x{U(2):X4}, usage 0x{U(0):X4}; input {U(4)}, output {U(6)}, feature {U(8)} bytes");
   }finally{Marshal.FreeHGlobal(caps);}}finally{HidD_FreePreparsedData(data);}
  }
  return string.Join("\n\n",rows)+"\n\nRead-only metadata. No lighting commands sent; feature length alone does not establish protocol compatibility.";
 }
 bool viperLightingProbeBusy;
 async void ProbeNativeViperLighting(object sender,RoutedEventArgs e){if(viperLightingProbeBusy)return;viperLightingProbeBusy=true;NativeViperLightingStatus.Text="Scanning HID capabilities...";try{NativeViperLightingStatus.Text=await Task.Run(ProbeViperLighting);}catch(Exception ex){NativeViperLightingStatus.Text=ex.Message;}finally{viperLightingProbeBusy=false;}}
}
