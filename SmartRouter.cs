using System.Diagnostics;
using System.IO;
using System.Text.Json;
using NAudio.CoreAudioApi;
namespace Bdm;
sealed class SmartRouter {
 readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BDM Audio Mixer");
 CancellationTokenSource? cancel; Task? worker;
 static readonly string[] targets=NativeEndpoints.Names;
 string RulesPath=>Path.Combine(folder,"native-routing.json");
 void EnsureRules(){Directory.CreateDirectory(folder);if(!File.Exists(RulesPath))File.WriteAllText(RulesPath,JsonSerializer.Serialize(new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase){{"sonic",1},{"sonicandsegaallstarsracing",1},{"spotify",5},{"msedge",2},{"chrome",2},{"firefox",2},{"discord",3},{"whatsapp",3},{"hux",3}},new JsonSerializerOptions{WriteIndented=true}));}
 public void EditRules(){EnsureRules();Process.Start(new ProcessStartInfo("notepad.exe",RulesPath){UseShellExecute=true});}
 public void Start(bool native,Action<string> status){if(worker is {IsCompleted:false})throw new InvalidOperationException("Previous routing worker is stopping. Retry shortly.");EnsureRules();var rules=new Dictionary<string,int>(JsonSerializer.Deserialize<Dictionary<string,int>>(File.ReadAllText(RulesPath))??new(),StringComparer.OrdinalIgnoreCase);if(rules.Values.Any(v=>v<0||v>5))throw new InvalidDataException("Routing values must be 0 through 5.");cancel?.Dispose();cancel=new();var token=cancel.Token;worker=Task.Run(async()=>{try{using var devices=new MMDeviceEnumerator();var seen=new HashSet<(int,long)>();while(!token.IsCancellationRequested){var live=new HashSet<(int,long)>();foreach(var p in Process.GetProcesses()){using(p){token.ThrowIfCancellationRequested();try{var key=(p.Id,p.StartTime.Ticks);live.Add(key);if(seen.Contains(key))continue;int channel;if(!rules.TryGetValue(p.ProcessName,out channel)){string path=p.MainModule?.FileName??"";if(path.Contains("steamapps\\common\\",StringComparison.OrdinalIgnoreCase)||path.Contains("Epic Games\\",StringComparison.OrdinalIgnoreCase))channel=0;else continue;}var matches=devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active).Where(d=>(native?NativeEndpoints.Matches(d,channel):NativeEndpoints.CableMatches(d,channel))).ToList();if(matches.Count!=1)continue;seen.Add(key);status($"Suggested route: {p.ProcessName} -> {targets[channel]}. Apply in Windows Volume mixer.");}catch(Exception ex) when(ex is not OperationCanceledException){}}}seen.IntersectWith(live);await Task.Delay(3000,token);}}catch(OperationCanceledException){}catch(Exception ex){status("Routing error: "+ex.Message);}},token);status("Route detection enabled; Windows assignment is manual.");}
 public void Stop(){cancel?.Cancel();}
}
