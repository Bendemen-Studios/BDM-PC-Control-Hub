using System;
using System.Management;
using System.Text;
namespace Bdm;
public partial class MainWindow {
 static string ReadCoolingInventory(){
  var b=new StringBuilder("Cooling inventory (read-only; no controller takeover)\n");
  try {
   using var q=new ManagementObjectSearcher(new ManagementScope(@"root\cimv2"),new ObjectQuery("SELECT Name,DesiredSpeed,Status FROM Win32_Fan"),new System.Management.EnumerationOptions{Timeout=TimeSpan.FromSeconds(2),ReturnImmediately=true});
   using var rows=q.Get();bool any=false;
   foreach(ManagementObject r in rows){using(r){any=true;b.AppendLine($"{r["Name"]}: desired speed {r["DesiredSpeed"] ?? "unknown"}; status {r["Status"] ?? "unknown"}");}}
   if(!any)b.AppendLine("No firmware fan inventory exposed.");
  }catch{b.AppendLine("Fan inventory unavailable.");}
  b.AppendLine("CPU temperature, measured RPM and pump speed: unavailable through this provider. BIOS retains control.");return b.ToString();
 }
}
