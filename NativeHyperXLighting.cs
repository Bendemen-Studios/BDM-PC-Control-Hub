using System.Windows;
using System.IO;
namespace Bdm;
public partial class MainWindow {
 bool hyperXProbeBusy;
 async void ProbeNativeHyperXLighting(object sender,RoutedEventArgs e){
  if(hyperXProbeBusy)return;hyperXProbeBusy=true;NativeHyperXLightingStatus.Text="Scanning HID capabilities...";
  try{var report=await Task.Run(()=>ProbeLightingHid("03f0","0591","HyperX Alloy Origins (HP)")+"\n\n"+ProbeLightingHid("0951","16e5","HyperX Alloy Origins (Kingston; detection only)"));
   var conflicts=VendorProcesses().Where(n=>n.Contains("ngenuity",StringComparison.OrdinalIgnoreCase)||n.Contains("hyperx",StringComparison.OrdinalIgnoreCase)||n.Contains("signalrgb",StringComparison.OrdinalIgnoreCase));
   NativeHyperXLightingStatus.Text=report+"\n\nKnown competing processes: "+string.Join(", ",conflicts)+"\nNo processes stopped. No hardware writes.";
  }catch(Exception ex){NativeHyperXLightingStatus.Text=ex.Message;}finally{hyperXProbeBusy=false;}
 }
 void SaveHyperXLightingReport(object sender,RoutedEventArgs e){
  try{if(hyperXProbeBusy||string.IsNullOrWhiteSpace(NativeHyperXLightingStatus.Text))return;
   var dialog=new Microsoft.Win32.SaveFileDialog{FileName="BDM-HyperX-HID.txt",Filter="Text report (*.txt)|*.txt"};
   if(dialog.ShowDialog()==true)File.WriteAllText(dialog.FileName,NativeHyperXLightingStatus.Text);
  }catch(Exception ex){NativeHyperXLightingStatus.Text=ex.Message;}
 }
}
