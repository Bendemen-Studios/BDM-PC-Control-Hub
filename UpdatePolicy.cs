using System;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bdm;
internal static class UpdatePolicy {
 internal const string Repository="https://github.com/Bendemen-Studios/BDM-PC-Control-Hub/releases";
 internal const string Api="https://api.github.com/repos/Bendemen-Studios/BDM-PC-Control-Hub/releases";
 internal const string Installer="BDM-PC-Control-Hub-Setup.exe", Manifest="release-manifest.json";
 internal const long MaxInstallerBytes=500_000_000;
 internal static (Version Core,int Rank,int Major,int Minor,int Patch) ParseRelease(string tag){
  var m=Regex.Match(tag,@"^v?(\d+\.\d+\.\d+)(?:-(rc|beta|alpha|dev)\.(\d+)(?:\.(\d+))?(?:\.(\d+))?)?$",RegexOptions.CultureInvariant);
  if(!m.Success)throw new FormatException("Unsupported release version");
  return (Version.Parse(m.Groups[1].Value),m.Groups[2].Value switch{"rc"=>3,"beta"=>2,"alpha"=>1,"dev"=>0,_=>4},m.Groups[3].Success?int.Parse(m.Groups[3].Value):0,m.Groups[4].Success?int.Parse(m.Groups[4].Value):0,m.Groups[5].Success?int.Parse(m.Groups[5].Value):0);
 }
 internal sealed record Candidate(string Tag,string InstallerUrl,string ManifestUrl,string Notes);
 internal sealed record Package(long Bytes,string Hash,string Version);
 internal static Candidate? Select(JsonElement releases,string current,int channel){
  var best=ParseRelease(current);Candidate? candidate=null;
  foreach(var r in releases.EnumerateArray()){
   if(r.GetProperty("draft").GetBoolean())continue;
   string tag=r.GetProperty("tag_name").GetString()??"";
   (Version Core,int Rank,int Major,int Minor,int Patch) version;
   try{version=ParseRelease(tag);}catch(FormatException){continue;}catch(OverflowException){continue;}
   if((channel==0&&(version.Rank!=4||r.GetProperty("prerelease").GetBoolean()))||(channel==1&&version.Rank<2)||version.CompareTo(best)<=0)continue;
   string? installer=null,manifest=null;
   foreach(var a in r.GetProperty("assets").EnumerateArray()){
    string? name=a.GetProperty("name").GetString(),url=a.GetProperty("browser_download_url").GetString();
    if(url==Repository+"/download/"+tag+"/"+Installer&&name==Installer)installer=url;
    if(url==Repository+"/download/"+tag+"/"+Manifest&&name==Manifest)manifest=url;
   }
   if(installer==null||manifest==null)continue;
   best=version;candidate=new(tag,installer,manifest,r.TryGetProperty("body",out var body)?body.GetString()??"":"");
  }
  return candidate;
 }
 internal static Package ReadManifest(JsonElement m,string tag){
  if(ParseRelease(m.GetProperty("Version").GetString()??"")!=ParseRelease(tag)||m.GetProperty("File").GetString()!=Installer||m.GetProperty("DriverIncluded").GetBoolean()||m.GetProperty("Signature").GetString()!="Valid")
   throw new InvalidDataException("Manifest mismatch or unsigned/driver release");
  long size=m.GetProperty("Bytes").GetInt64();string hash=m.GetProperty("SHA256").GetString()??"";
  if(size<=0||size>MaxInstallerBytes||!Regex.IsMatch(hash,"^[0-9a-fA-F]{64}$"))throw new InvalidDataException("Invalid package size or hash");
  return new(size,hash,m.GetProperty("Version").GetString()!);
 }
}
