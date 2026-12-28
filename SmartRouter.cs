using System.Diagnostics;
using System.IO;
using System.Text.Json;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
namespace Bdm;
sealed class SmartRouter {
 readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BDM PC Control Hub");
 CancellationTokenSource? cancel;Task? worker;
 string RulesPath=>Path.Combine(folder,"native-routing.json");
 public Dictionary<string,int> LoadRules(){
  Directory.CreateDirectory(folder);
  if(!File.Exists(RulesPath))SaveRules(RouteRules.Defaults());
  return RouteRules.Validate(JsonSerializer.Deserialize<Dictionary<string,int>>(File.ReadAllText(RulesPath))??throw new InvalidDataException("Invalid routing rules."));
 }
 public void SaveRules(Dictionary<string,int> rules){
  Directory.CreateDirectory(folder);
  var tmp=RulesPath+".tmp";
  File.WriteAllText(tmp,JsonSerializer.Serialize(RouteRules.Validate(rules),new JsonSerializerOptions{WriteIndented=true}));
  File.Move(tmp,RulesPath,true);
 }
 // Inspect actual render sessions, never route every background process.
 static HashSet<int> ActiveAudioProcesses(MMDeviceEnumerator devices,CancellationToken token){
  var active=new HashSet<int>();
  foreach(var device in devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active)){
   using(device){
    token.ThrowIfCancellationRequested();
    try{
     var sessions=device.AudioSessionManager.Sessions;
     for(int i=0;i<sessions.Count;i++){
      token.ThrowIfCancellationRequested();
      try{
       using var session=sessions[i];
       if(session.IsSystemSoundsSession||session.State!=AudioSessionState.AudioSessionStateActive)continue;
       uint pid=session.GetProcessID;
       if(pid>0&&pid<=int.MaxValue)active.Add((int)pid);
      }catch(OperationCanceledException){throw;}catch(Exception){/* Session may disappear while enumerating. */}
     }
    }catch(OperationCanceledException){throw;}catch(Exception){/* Device may disconnect during enumeration. */}
   }
  }
  return active;
 }
 public void Start(bool native,Dictionary<int,string> captured,Action<string> status){
  Stop();var rules=LoadRules();var old=worker;var source=new CancellationTokenSource();cancel=source;var token=source.Token;
  worker=Task.Run(async()=>{
   try{
    if(old!=null)await old;
    token.ThrowIfCancellationRequested();
    var seen=new HashSet<(int,long)>();var attempts=new Dictionary<(int,long),DateTime>();
    int session=Process.GetCurrentProcess().SessionId,self=Environment.ProcessId;
    status("Auto-switch enabled: configured rules first, unknown active audio apps → Gaming. Windows may require audio restart.");
    while(!token.IsCancellationRequested){
     // All WinRT calls stay on the same thread for the duration of a scan.
     using(var policy=new WindowsAppRouting())
     using(var devices=new MMDeviceEnumerator()){
      var live=new HashSet<(int,long)>();
      var audioPids=ActiveAudioProcesses(devices,token);
      foreach(var p in Process.GetProcesses()){
       using(p){
        token.ThrowIfCancellationRequested();
        try{
         if(p.Id==self||p.Id==0||p.SessionId!=session)continue;
         string processName=p.ProcessName;
         var resolved=RouteRules.ResolveChannel(rules,processName,audioPids.Contains(p.Id));
         if(resolved is not int channel)continue;
         bool fallback=!rules.ContainsKey(processName);
         var key=(p.Id,p.StartTime.Ticks);live.Add(key);
         if(seen.Contains(key)||attempts.TryGetValue(key,out var last)&&DateTime.UtcNow-last<TimeSpan.FromSeconds(15))continue;
         attempts[key]=DateTime.UtcNow;
         if(!captured.TryGetValue(channel,out var endpoint)){status($"{p.ProcessName}: {NativeEndpoints.Names[channel]} is disconnected. No change.");continue;}
         var matches=devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active).Where(d=>native?NativeEndpoints.Matches(d,channel):NativeEndpoints.CableMatches(d,channel)).ToList();
         try{
          if(matches.Count!=1||matches[0].ID!=endpoint){status($"{p.ProcessName}: target missing or ambiguous. No change.");continue;}
          void Verify(){token.ThrowIfCancellationRequested();if(p.HasExited||p.StartTime.Ticks!=key.Item2||p.SessionId!=session)throw new InvalidOperationException("Application exited.");}
          policy.Assign(p.Id,endpoint,Verify);seen.Add(key);status($"{processName} → {NativeEndpoints.Names[channel]}{(fallback?" (default fallback)":"")} (Windows preference confirmed; existing audio may need restarting).");
         }finally{foreach(var d in matches)d.Dispose();}
        }catch(OperationCanceledException){throw;}catch(Exception ex){status("Routing: "+ex.Message);}
       }
      }
      seen.IntersectWith(live);foreach(var key in attempts.Keys.Where(k=>!live.Contains(k)).ToArray())attempts.Remove(key);
     }
     await Task.Delay(3000,token);
    }
   }catch(OperationCanceledException){}catch(Exception ex){status("Automatic routing stopped: "+ex.Message);}
   finally{lock(this){if(ReferenceEquals(cancel,source))cancel=null;source.Dispose();}}
  });
 }
 public void Stop(){lock(this){cancel?.Cancel();cancel=null;}}
}
