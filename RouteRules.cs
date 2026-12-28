using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace Bdm;
internal static class RouteRules {
 internal const int GamingChannel=0;
 // An explicit rule wins; unknown processes qualify only when they have an active render session.
 internal static int? ResolveChannel(IReadOnlyDictionary<string,int> rules,string processName,bool activeRenderSession)
  =>rules.TryGetValue(processName,out int channel)?channel:activeRenderSession?GamingChannel:null;
 internal static Dictionary<string,int> Defaults()=>new(StringComparer.OrdinalIgnoreCase){
  ["cs2"]=0,["FortniteClient-Win64-Shipping"]=0,["RocketLeague"]=0,["sonic"]=1,["sonicandsegaallstarsracing"]=1,["Sonic & SEGA All-Stars Racing"]=1,
  ["retroarch"]=1,["dolphin"]=1,["pcsx2"]=1,["duckstation-qt-x64-ReleaseLTCG"]=1,["dosbox"]=1,
  ["spotify"]=5,["MusicBee"]=5,["msedge"]=2,["chrome"]=2,["firefox"]=2,["vlc"]=2,
  ["discord"]=3,["whatsapp"]=3,["hux"]=3,["obs64"]=4
 };
 internal static string Normalize(string name){
  name=name.Trim();
  if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name[..^4];
  if(name.Length==0||name.Length>200||name.IndexOfAny(new[]{'/', '\\', ':', '*', '?', '"', '<', '>', '|', '\r', '\n'})>=0)
   throw new InvalidDataException("Use executable names, not paths or wildcards.");
  return name;
 }
 internal static Dictionary<string,int> Validate(IEnumerable<KeyValuePair<string,int>> entries){
  var rules=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  foreach(var entry in entries){
   if(entry.Value<0||entry.Value>=6)throw new InvalidDataException("Choose a channel 0–5.");
   if(!rules.TryAdd(Normalize(entry.Key),entry.Value))throw new InvalidDataException("Duplicate application: "+entry.Key);
   if(rules.Count>500)throw new InvalidDataException("Maximum 500 applications.");
  }
  return rules;
 }
}
