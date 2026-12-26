using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
namespace Bdm;
public partial class MainWindow {
 static async Task VerifyUpdatePublisher(string file,CancellationToken token){
  string pinFile=Path.Combine(AppContext.BaseDirectory,"update-publisher.sha256");
  if(!File.Exists(pinFile))throw new InvalidDataException("Publisher pin missing; configure it using the signing tools.");
  string pin=File.ReadAllText(pinFile).Trim().ToUpperInvariant();
  if(!System.Text.RegularExpressions.Regex.IsMatch(pin,"^[A-F0-9]{64}$"))throw new InvalidDataException("Invalid publisher pin");
  var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  psi.ArgumentList.Add("-NoProfile");psi.ArgumentList.Add("-NonInteractive");psi.ArgumentList.Add("-Command");
  psi.ArgumentList.Add("$s=Get-AuthenticodeSignature -LiteralPath $env:BDM_VERIFY_FILE; if($s.Status -ne 'Valid' -or !$s.SignerCertificate){exit 2}; $h=[Security.Cryptography.SHA256]::Create(); [BitConverter]::ToString($h.ComputeHash($s.SignerCertificate.RawData)).Replace('-','')");
  psi.Environment["BDM_VERIFY_FILE"]=file;
  using var proc=Process.Start(psi)??throw new IOException("Signature verifier failed");
  var output=proc.StandardOutput.ReadToEndAsync(token);var error=proc.StandardError.ReadToEndAsync(token);
  try{await proc.WaitForExitAsync(token);}catch{try{proc.Kill();}catch{}throw;}
  await error;if(proc.ExitCode!=0||!string.Equals((await output).Trim(),pin,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Untrusted installer signature");
 }
 static string BackupUpdateSettings(){
  string dest=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"BDM Backups",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dest);
  foreach(string name in new[]{"BDM Audio Mixer","BDM PC Control Hub"}){string source=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),name);if(Directory.Exists(source))CopySettings(source,Path.Combine(dest,name));}
  File.WriteAllText(Path.Combine(dest,"bdm-backup.txt"),"BDM settings backup v1");return dest;
 }
 static void CopySettings(string source,string dest){
  if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)throw new IOException("Settings junction not supported");Directory.CreateDirectory(dest);
  foreach(string f in Directory.GetFiles(source)){if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)throw new IOException("Settings link not supported");File.Copy(f,Path.Combine(dest,Path.GetFileName(f)));}
  foreach(string sub in Directory.GetDirectories(source)){if(Path.GetFileName(sub).Equals("Updates",StringComparison.OrdinalIgnoreCase))continue;CopySettings(sub,Path.Combine(dest,Path.GetFileName(sub)));}
 }
}
