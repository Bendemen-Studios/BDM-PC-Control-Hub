using NAudio.CoreAudioApi;
using Microsoft.Win32;
namespace Bdm;
internal static class NativeEndpoints {
 public static readonly string[] Names = {"BDM Gaming", "BDM Retro Gaming", "BDM Media", "BDM Chat", "BDM Aux", "BDM Music"};
 static RegistryKey? Open(MMDevice device) {
  var id=device.ID; if(!id.StartsWith("{0.0.0.",StringComparison.OrdinalIgnoreCase))return null;
  int pos=id.LastIndexOf('{'); if(pos<0||!Guid.TryParse(id[pos..],out var guid))return null;
  return Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\"+guid.ToString("B")+@"\Properties");
 }
 public static bool Matches(MMDevice device,int index) {
  try { using var key=Open(device); if(key==null||!string.Equals(key.GetValue("{a8b865dd-2e3d-4094-ad97-e593a70c75d6},8") as string,@"Root\BDMVirtualAudio",StringComparison.OrdinalIgnoreCase))return false;
   var suffix=Names[index][4..].Replace(" ","");
   return (key.GetValue("{233164c8-1b2c-4c7d-bc68-b671687a2567},1") as string)?.EndsWith(@"\wavebdm"+suffix,StringComparison.OrdinalIgnoreCase)==true && (key.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},11") as string)?.EndsWith(@"\topologybdm"+suffix,StringComparison.OrdinalIgnoreCase)==true;
  } catch { return false; }
 }
 public static bool CableMatches(MMDevice device,int index) {
  string name=device.FriendlyName;
  if(!name.Contains("VB-Audio",StringComparison.OrdinalIgnoreCase))return false;
  string[] prefixes={"CABLE-A Input", "CABLE Input", "CABLE-C Input", "CABLE-B Input", "CABLE-D Input", "Hi-Fi Cable Input"};
  return name.Equals(prefixes[index],StringComparison.OrdinalIgnoreCase)||name.StartsWith(prefixes[index]+" (",StringComparison.OrdinalIgnoreCase);
 }
 public static bool IsCable(MMDevice device)=>Enumerable.Range(0,Names.Length).Any(i=>CableMatches(device,i));
 public static bool IsNative(MMDevice device) => Enumerable.Range(0,Names.Length).Any(i=>Matches(device,i));
 public static bool IsBdmHardware(MMDevice device) { try { using var key=Open(device); return string.Equals(key?.GetValue("{a8b865dd-2e3d-4094-ad97-e593a70c75d6},8") as string,@"Root\BDMVirtualAudio",StringComparison.OrdinalIgnoreCase); } catch { return false; } }
}
