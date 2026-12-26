using System.IO;
using System.Text.Json;
using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using System.Runtime.InteropServices;
namespace Bdm;
public partial class MainWindow {
 sealed record PeripheralProfile(string Device,int Dpi,int Polling,string Macro,string Buttons);
 string PeripheralPath=>Path.Combine(Path.GetDirectoryName(RgbProfilePath)!,"peripherals.json");
 [DllImport("user32.dll",SetLastError=true)] static extern bool SystemParametersInfo(uint action,uint param,IntPtr value,uint flags);
 void DetectPeripherals(object sender,RoutedEventArgs e){try{using var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\HID");var names=new List<string>();if(root!=null)foreach(var id in root.GetSubKeyNames()){using var group=root.OpenSubKey(id);if(group==null)continue;foreach(var instance in group.GetSubKeyNames()){using var item=group.OpenSubKey(instance);names.Add(id+" / "+instance+" : "+(item?.GetValue("FriendlyName")??item?.GetValue("DeviceDesc")??"HID"));}}PeripheralDevices.Text=string.Join(Environment.NewLine,names);PeripheralStatus.Text="Registry inventory; may include disconnected devices.";}catch(Exception ex){PeripheralStatus.Text=ex.Message;}}
 void SavePeripheral(object sender,RoutedEventArgs e){try{var device=PeripheralName.Text.Trim();if(device.Length==0||device.Length>200)throw new FormatException("Enter a device name.");if(!int.TryParse(PeripheralDpi.Text,out int dpi)||dpi<100||dpi>50000||!int.TryParse(PeripheralPolling.Text,out int hz)||hz<125||hz>8000)throw new FormatException("DPI 100–50000; polling 125–8000 Hz.");var profiles=ReadPeripherals();profiles[device]=new(device,dpi,hz,PeripheralMacro.Text,PeripheralButtons.Text);Directory.CreateDirectory(Path.GetDirectoryName(PeripheralPath)!);WritePeripheralLibrary(profiles);RefreshPeripheralLibrary(sender,e);PeripheralStatus.Text="Profile saved locally. Hardware DPI, polling, macros and mappings not applied.";}catch(Exception ex){PeripheralStatus.Text=ex.Message;}}
 Dictionary<string,PeripheralProfile> ReadPeripherals()=>File.Exists(PeripheralPath)?JsonSerializer.Deserialize<Dictionary<string,PeripheralProfile>>(File.ReadAllText(PeripheralPath))??new():new();
 void LoadPeripheral(object sender,RoutedEventArgs e){try{if(!ReadPeripherals().TryGetValue(PeripheralName.Text.Trim(),out var p))throw new InvalidOperationException("Profile not found.");PeripheralDpi.Text=p.Dpi.ToString();PeripheralPolling.Text=p.Polling.ToString();PeripheralMacro.Text=p.Macro;PeripheralButtons.Text=p.Buttons;PeripheralStatus.Text="Local profile loaded.";}catch(Exception ex){PeripheralStatus.Text=ex.Message;}}
 void ApplyPointerSpeed(object sender,RoutedEventArgs e){PeripheralStatus.Text=SystemParametersInfo(0x71,0,(IntPtr)(int)PointerSpeed.Value,3)?"Windows pointer speed applied (not hardware DPI).":"Windows rejected pointer speed.";}
 void OpenMouseSettings(object sender,RoutedEventArgs e)=>OpenHubUri("ms-settings:mousetouchpad");
}
