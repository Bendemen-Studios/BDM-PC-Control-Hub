using System.IO;
using System.Text.Json;
namespace Bdm;
internal static class SettingsFile {
 internal static void Write<T>(string path,T value){
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
  string json=JsonSerializer.Serialize(value);
  if(File.Exists(path)&&new FileInfo(path).Length<=1024*1024&&File.ReadAllText(path)==json)return;
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllText(tmp,json);File.Move(tmp,path,true);}
  finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal static Dictionary<string,string> ReadPreferences(string path){
  if(!File.Exists(path))return new();
  if(new FileInfo(path).Length>256*1024)throw new InvalidDataException("Preferences file too large.");
  var values=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(path))??throw new InvalidDataException("Invalid preferences.");
  if(values.Count>200||values.Any(p=>p.Key.Length>80||p.Value==null||p.Value.Length>4096))throw new InvalidDataException("Invalid preferences.");
  return values;
 }
}
