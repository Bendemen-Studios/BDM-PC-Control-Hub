using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Bdm;
internal sealed record RgbDeviceSettings(string Hex,int Effect,int Brightness,int Speed,int Source,int Sensitivity,int Scope=0,int Index=0){
 internal bool Valid=>Hex!=null&&Regex.IsMatch(Hex,@"\A#[0-9a-fA-F]{6}\z")&&Effect is >=0 and <=7&&Brightness is >=0 and <=100&&Speed is >=1 and <=100&&Source is >=0 and <=6&&Sensitivity is >=1 and <=20&&Scope is >=0 and <=2&&Index is >=0 and <=4095;
}
internal static class RgbDeviceProfileStore {
 internal static (int? Zone,int? Led) Target(OpenRgbDevice d,int scope,int index){
  if(scope==0)return (null,null);
  if(scope==1&&index>=0&&index<d.Zones.Length&&d.Zones[index].Count>0)return (index,null);
  if(scope==2&&index>=0&&index<d.Leds)return (null,index);
  throw new InvalidDataException("Saved or selected zone/LED is not valid for "+d.Name+".");
 }
 internal static string? Identity(OpenRgbDevice d){
  if(!d.Direct||d.Leds<=0||(string.IsNullOrWhiteSpace(d.Serial)&&string.IsNullOrWhiteSpace(d.Location)))return null;
  return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {d.Vendor,d.Name,d.Serial,d.Location,d.Leds,d.Zones})));
 }
 internal static string? UniqueKey(OpenRgbDevice d,IEnumerable<OpenRgbDevice> inventory){
  var key=Identity(d);return key!=null&&inventory.Count(x=>Identity(x)==key)==1?key:null;
 }
 sealed record Document(int Version,Dictionary<string,RgbDeviceSettings> Profiles);
 static void Validate(Dictionary<string,RgbDeviceSettings>? profiles){
  if(profiles==null||profiles.Count>128||profiles.Any(p=>!Regex.IsMatch(p.Key,@"\A[0-9A-F]{64}\z")||p.Value==null||!p.Value.Valid))throw new InvalidDataException("Invalid device profile store.");
 }
 internal static Dictionary<string,RgbDeviceSettings> Load(string path){
  if(!File.Exists(path))return new();
  if(new FileInfo(path).Length>128*1024)throw new InvalidDataException("Device profile store exceeds limit.");
  var doc=JsonSerializer.Deserialize<Document>(File.ReadAllText(path));
  if(doc==null||doc.Version!=1)throw new InvalidDataException("Unsupported device profile store.");
  Validate(doc.Profiles);return doc.Profiles;
 }
 internal static void Save(string path,Dictionary<string,RgbDeviceSettings> profiles){
  Validate(profiles);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
  var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllText(temp,JsonSerializer.Serialize(new Document(1,profiles)));File.Move(temp,path,true);}
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
