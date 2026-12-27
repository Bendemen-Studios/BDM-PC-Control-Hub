using System.IO;
namespace Bdm;
internal static class SettingsMigration {
 internal const string OldName="BDM Audio Mixer", NewName="BDM PC Control Hub";
 internal static void Transfer(string localData){
  var old=Path.Combine(localData,OldName);var dest=Path.Combine(localData,NewName);
  if(!Directory.Exists(old))return;
  CheckDirectory(old);Directory.CreateDirectory(dest);CheckDirectory(dest);
  var marker=Path.Combine(dest,"audio-mixer-migration-v1.complete");
  if(File.Exists(marker))return;
  CopyMissing(old,dest);
  File.WriteAllText(marker,"Legacy settings copied; existing hub settings kept. "+DateTimeOffset.UtcNow.ToString("O"));
 }
 static void CheckDirectory(string path){if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Redirected settings folder cannot be migrated safely: "+path);}
 static void CopyMissing(string source,string dest){
  CheckDirectory(source);CheckDirectory(dest);
  foreach(var file in Directory.EnumerateFiles(source)){
   var name=Path.GetFileName(file);
   if(name.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)||name.Equals("audio-mixer-migration-v1.complete",StringComparison.OrdinalIgnoreCase))continue;
   if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("Redirected legacy settings file: "+name);
   var target=Path.Combine(dest,name);
   if(File.Exists(target)){if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("Redirected hub settings file: "+name);continue;}
   var temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{File.Copy(file,temp);File.Move(temp,target,false);}
   finally{if(File.Exists(temp))File.Delete(temp);}
  }
  foreach(var sub in Directory.EnumerateDirectories(source)){
   if(Path.GetFileName(sub).Equals("Updates",StringComparison.OrdinalIgnoreCase))continue;
   CheckDirectory(sub);var target=Path.Combine(dest,Path.GetFileName(sub));Directory.CreateDirectory(target);CopyMissing(sub,target);
  }
 }
}
