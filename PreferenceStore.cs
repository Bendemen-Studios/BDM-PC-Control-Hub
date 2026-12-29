using System.IO;
using System.Text.Json;
namespace Bdm;
// Synchronous, atomic user preference writes. The old file remains intact if serialization or replacement fails.
internal static class PreferenceStore {
 internal static void Write<T>(string path,T value){
  string json=JsonSerializer.Serialize(value);
  if(File.Exists(path)&&File.ReadAllText(path)==json)return;
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    using(var writer=new StreamWriter(stream,System.Text.Encoding.UTF8,1024,true)){writer.Write(json);writer.Flush();}
    stream.Flush(true);
   }
   File.Move(temp,path,true);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}