using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 const uint PresentHid = 0x101; // CM_GETIDLIST_FILTER_ENUMERATOR | CM_GETIDLIST_FILTER_PRESENT
 [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)] static extern uint CM_Get_Device_ID_List_SizeW(out uint length,string filter,uint flags);
 [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)] static extern uint CM_Get_Device_ID_ListW(string filter,[Out] char[] buffer,uint length,uint flags);
 static string[] PresentViperInterfaces(){
  for(int attempt=0;attempt<3;attempt++){
   uint result=CM_Get_Device_ID_List_SizeW(out uint length,"HID",PresentHid);
   if(result!=0||length==0||length>1000000)throw new InvalidOperationException($"HID enumeration failed: {result:X}");
   var buffer=new char[(int)length]; result=CM_Get_Device_ID_ListW("HID",buffer,length,PresentHid);
   if(result==0x1A)continue;
   if(result!=0)throw new InvalidOperationException($"HID enumeration failed: {result:X}");
   return new string(buffer).Split('\0',StringSplitOptions.RemoveEmptyEntries).Where(s=>System.Text.RegularExpressions.Regex.IsMatch(s,@"^HID\\VID_1532&PID_0091(?:&|\\)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToArray();
  }
  throw new InvalidOperationException("Device list changed repeatedly; retry detection.");
 }
 sealed record ViperProfile(int[] Stages,int Polling,int ActiveStage);
 string ViperPath=>Path.Combine(Path.GetDirectoryName(PeripheralPath)!,"viper8k-profile.json");
 void DetectViper(object sender,RoutedEventArgs e){try{var ids=PresentViperInterfaces();ViperStatus.Text=ids.Length==0?"Viper 8KHz not detected.":"Viper 8KHz present (HID interfaces, not physical device count):\n"+string.Join("\n",ids);var vendors=VendorProcesses().Where(n=>n.Contains("razer",StringComparison.OrdinalIgnoreCase)||n.Contains("synapse",StringComparison.OrdinalIgnoreCase)||n.Contains("chroma",StringComparison.OrdinalIgnoreCase));ViperStatus.Text+="\nRazer processes: "+string.Join(", ",vendors)+"\nNo hardware commands sent.";}catch(Exception ex){ViperStatus.Text=ex.Message;}}
 static void ValidateViper(ViperProfile p){if(p.Stages==null||p.Stages.Length<1||p.Stages.Length>5||p.Stages.Any(d=>d<100||d>20000)||p.ActiveStage<1||p.ActiveStage>p.Stages.Length||!new[]{125,500,1000,2000,4000,8000}.Contains(p.Polling))throw new FormatException("Use 1-5 DPI stages (100-20000), a valid active stage and 125/500/1000/2000/4000/8000 Hz.");}
 void SaveViper(object sender,RoutedEventArgs e){try{var p=new ViperProfile(ViperStages.Text.Split(',').Select(s=>int.Parse(s.Trim())).ToArray(),int.Parse(ViperPolling.Text),int.Parse(ViperActive.Text));ValidateViper(p);Directory.CreateDirectory(Path.GetDirectoryName(ViperPath)!);var temp=ViperPath+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(p));File.Move(temp,ViperPath,true);ViperStatus.Text="Desired Viper profile saved locally. No hardware or onboard memory changed.";}catch(Exception ex){ViperStatus.Text=ex.Message;}}
 void LoadViper(object sender,RoutedEventArgs e){try{var p=JsonSerializer.Deserialize<ViperProfile>(File.ReadAllText(ViperPath))??throw new FormatException("Empty profile.");ValidateViper(p);ViperStages.Text=string.Join(",",p.Stages);ViperPolling.Text=p.Polling.ToString();ViperActive.Text=p.ActiveStage.ToString();ViperStatus.Text="Local desired profile loaded; not applied to hardware.";}catch(Exception ex){ViperStatus.Text=ex.Message;}}
}
