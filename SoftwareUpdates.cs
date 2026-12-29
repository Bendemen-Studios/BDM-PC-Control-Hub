using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Reflection;
using System.Windows;
namespace Bdm;
public partial class MainWindow {
 const string UpdateRepo=UpdatePolicy.Repository;
 static readonly HttpClient UpdateHttp=new(){Timeout=TimeSpan.FromSeconds(60)};
 readonly System.Windows.Threading.DispatcherTimer updateTimer=new(){Interval=TimeSpan.FromHours(6)};
 readonly CancellationTokenSource updateShutdown=new();
 CancellationTokenSource? updateOperation;
 UpdatePolicy.Candidate? updateCandidate;
 UpdatePolicy.Package? verifiedPackage;
 string? verifiedInstaller;
 bool updateBusy,updateReady,updateInstalling;
 string? notifiedTag;
 static string CurrentRelease=>typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]??"1.0.0-rc.25.1.0";
 string UpdateRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BDM PC Control Hub","Updates");
 string UpdatePreferences=>Path.Combine(UpdateRoot,"preferences.json");
 record UpdateOptions(bool Automatic=true,int Channel=1,int Interval=1,bool Download=false);
 void InitializeUpdates(){
  UpdateCurrent.Text="Installed: "+CurrentRelease;
  var options=new UpdateOptions();
  try{if(File.Exists(UpdatePreferences))options=JsonSerializer.Deserialize<UpdateOptions>(File.ReadAllText(UpdatePreferences))??options;}catch{}
  UpdateAuto.IsChecked=options.Automatic;UpdateChannel.SelectedIndex=Math.Clamp(options.Channel,0,2);UpdateInterval.SelectedIndex=Math.Clamp(options.Interval,0,2);UpdateAutoDownload.IsChecked=options.Download;
  updateReady=true;updateTimer.Tick+=async (_,_)=>await CheckUpdates(false);
  UpdateChannel.SelectionChanged+=(_,_)=>{if(!updateReady)return;ForgetVerified();updateCandidate=null;UpdateNotes.Text="";UpdateStatus.Text="Channel changed. Check for updates.";SaveUpdateOptions();RefreshUpdateButtons();};
  UpdateInterval.SelectionChanged+=(_,_)=>SaveUpdateOptions();
  UpdateAutoDownload.Checked+=(_,_)=>SaveUpdateOptions();UpdateAutoDownload.Unchecked+=(_,_)=>SaveUpdateOptions();
  SaveUpdateOptions();
  Loaded+=async (_,_)=>{if(UpdateAuto.IsChecked==true)await CheckUpdates(false);};
 }
 void SaveUpdateOptions(){
  if(!updateReady)return;
  try{
   Directory.CreateDirectory(UpdateRoot);File.WriteAllText(UpdatePreferences+".tmp",JsonSerializer.Serialize(new UpdateOptions(UpdateAuto.IsChecked==true,UpdateChannel.SelectedIndex,UpdateInterval.SelectedIndex,UpdateAutoDownload.IsChecked==true)));File.Move(UpdatePreferences+".tmp",UpdatePreferences,true);
  }catch(Exception ex){UpdateStatus.Text="Could not save preferences: "+ex.Message;}
  updateTimer.Stop();updateTimer.Interval=TimeSpan.FromHours(UpdateInterval.SelectedIndex switch{0=>1,2=>24,_=>6});if(UpdateAuto.IsChecked==true)updateTimer.Start();
 }
 void UpdateAutoChanged(object s,RoutedEventArgs e){if(updateReady){SaveUpdateOptions();if(UpdateAuto.IsChecked==true)_=CheckUpdates(false);}}
 async void CheckUpdateClick(object s,RoutedEventArgs e)=>await CheckUpdates(true);
 void OpenUpdateReleases(object s,RoutedEventArgs e){try{Process.Start(new ProcessStartInfo(UpdateRepo){UseShellExecute=true});}catch(Exception ex){UpdateStatus.Text="Cannot open releases: "+ex.Message;}}
 void CancelUpdateClick(object s,RoutedEventArgs e)=>updateOperation?.Cancel();
 void RefreshUpdateButtons(){
  UpdateCheckButton.IsEnabled=!updateBusy&&!updateInstalling;UpdateDownloadButton.IsEnabled=!updateBusy&&!updateInstalling&&updateCandidate!=null&&verifiedInstaller==null;UpdateInstallButton.IsEnabled=!updateBusy&&!updateInstalling&&verifiedInstaller!=null;
  UpdateCancelButton.IsEnabled=updateBusy;UpdateChannel.IsEnabled=!updateBusy&&!updateInstalling;
 }
 void ForgetVerified(){
  if(verifiedInstaller!=null){try{File.Delete(verifiedInstaller);Directory.Delete(Path.GetDirectoryName(verifiedInstaller)!);}catch{}}
  verifiedInstaller=null;verifiedPackage=null;UpdateProgress.Value=0;
 }
 void RecordUpdate(string message){
  UpdateStatus.Text=message;
  try{Directory.CreateDirectory(UpdateRoot);string path=Path.Combine(UpdateRoot,"history.log");if(File.Exists(path)&&new FileInfo(path).Length>128*1024)File.Move(path,path+".previous",true);File.AppendAllText(path,$"{DateTimeOffset.UtcNow:O} {message.Replace('\r',' ').Replace('\n',' ')}\n");}catch{}
 }
 void OpenUpdateHistory(object s,RoutedEventArgs e){try{Directory.CreateDirectory(UpdateRoot);Process.Start(new ProcessStartInfo(UpdateRoot){UseShellExecute=true});}catch(Exception ex){RecordUpdate(ex.Message);}}
 async Task CheckUpdates(bool manual){
  if(updateBusy||updateInstalling||updateShutdown.IsCancellationRequested)return;
  updateBusy=true;RefreshUpdateButtons();UpdateProgress.IsIndeterminate=true;
  using var op=CancellationTokenSource.CreateLinkedTokenSource(updateShutdown.Token);updateOperation=op;op.CancelAfter(TimeSpan.FromMinutes(2));var token=op.Token;
  bool fetch=false;
  try{
   UpdateStatus.Text="Checking official releases...";
   UpdatePolicy.Candidate? best=null;
   for(int page=1;page<=10;page++){
    using var req=new HttpRequestMessage(HttpMethod.Get,UpdatePolicy.Api+"?per_page=100&page="+page);req.Headers.UserAgent.ParseAdd("BDM-PC-Control-Hub/1.0");
    using var response=await UpdateHttp.SendAsync(req,token);response.EnsureSuccessStatusCode();
    using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
    var found=UpdatePolicy.Select(doc.RootElement,best?.Tag??CurrentRelease,UpdateChannel.SelectedIndex);if(found!=null)best=found;
    if(doc.RootElement.GetArrayLength()<100)break;
   }
   if(updateCandidate?.Tag!=best?.Tag||updateCandidate?.InstallerUrl!=best?.InstallerUrl)ForgetVerified();
   updateCandidate=best;UpdateNotes.Text=best?.Notes??"";
   if(best==null)RecordUpdate("No newer eligible installer release found.");
   else{
    RecordUpdate(verifiedInstaller==null?"Available: "+best.Tag:"Verified and ready: "+best.Tag);
    if(!manual&&notifiedTag!=best.Tag){notifiedTag=best.Tag;tray?.ShowBalloonTip(5000,"BDM update",best.Tag+" available. Open Updates.",System.Windows.Forms.ToolTipIcon.Info);}
    fetch=UpdateAutoDownload.IsChecked==true&&verifiedInstaller==null;
   }
   UpdateLastChecked.Text="Last successful check: "+DateTime.Now.ToString("g");
  }catch(OperationCanceledException){RecordUpdate("Update check cancelled or timed out.");}
   catch(Exception ex){RecordUpdate("Update check failed: "+ex.Message);}
  finally{updateOperation=null;updateBusy=false;UpdateProgress.IsIndeterminate=false;RefreshUpdateButtons();}
  if(fetch&&!updateShutdown.IsCancellationRequested)await DownloadUpdate();
 }
 async void DownloadUpdateClick(object s,RoutedEventArgs e)=>await DownloadUpdate();
 async Task DownloadUpdate(){
  if(updateShutdown.IsCancellationRequested||updateBusy||updateInstalling||updateCandidate is not {} c)return;
  updateBusy=true;RefreshUpdateButtons();string? dir=null;
  using var op=CancellationTokenSource.CreateLinkedTokenSource(updateShutdown.Token);updateOperation=op;op.CancelAfter(TimeSpan.FromMinutes(15));var token=op.Token;
  try{
   ForgetVerified();RecordUpdate("Downloading "+c.Tag+"...");
   if(!File.Exists(Path.Combine(AppContext.BaseDirectory,"update-publisher.sha256")))throw new InvalidDataException("Publisher pin missing; install a locally signed/pinned build first.");
   using var manifest=JsonDocument.Parse((await UpdateHttp.GetStringAsync(c.ManifestUrl,token)).TrimStart('\uFEFF'));var package=UpdatePolicy.ReadManifest(manifest.RootElement,c.Tag);
   dir=Path.Combine(UpdateRoot,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);string file=Path.Combine(dir,UpdatePolicy.Installer);
   using(var res=await UpdateHttp.GetAsync(c.InstallerUrl,HttpCompletionOption.ResponseHeadersRead,token)){
    res.EnsureSuccessStatusCode();if(res.Content.Headers.ContentLength is long length&&length!=package.Bytes)throw new InvalidDataException("Content length mismatch");
    using var input=await res.Content.ReadAsStreamAsync(token);using var output=File.Create(file);byte[] buffer=new byte[65536];long total=0;int n;var progress=Stopwatch.StartNew();
    while((n=await input.ReadAsync(buffer.AsMemory(),token))>0){total+=n;if(total>package.Bytes)throw new InvalidDataException("Installer exceeds manifest size");await output.WriteAsync(buffer.AsMemory(0,n),token);if(progress.ElapsedMilliseconds>=150){UpdateProgress.Value=100.0*total/package.Bytes;progress.Restart();}}
    if(total!=package.Bytes)throw new InvalidDataException("Installer size mismatch");
   }
   UpdateProgress.Value=100;await VerifyPackage(file,package,token);
   verifiedPackage=package;verifiedInstaller=file;dir=null;RecordUpdate("Verified and ready: "+c.Tag+". Install when convenient.");
  }catch(OperationCanceledException){RecordUpdate("Download cancelled or timed out.");}
   catch(Exception ex){RecordUpdate("Download rejected: "+ex.Message);}
  finally{if(dir!=null)try{Directory.Delete(dir,true);}catch{}updateOperation=null;updateBusy=false;RefreshUpdateButtons();}
 }
 static async Task VerifyPackage(string file,UpdatePolicy.Package package,CancellationToken token){
  using var stream=File.OpenRead(file);
  if(stream.Length!=package.Bytes||!Convert.ToHexString(await SHA256.HashDataAsync(stream,token)).Equals(package.Hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Installer hash or size mismatch");
  await VerifyUpdatePublisher(file,token);
  string? signedVersion=FileVersionInfo.GetVersionInfo(file).ProductVersion?.Trim();
  if(!string.Equals(signedVersion,package.Version,StringComparison.Ordinal))throw new InvalidDataException("Signed installer version mismatch");
 }
 async void InstallUpdateClick(object s,RoutedEventArgs e){
  if(updateBusy||updateInstalling||verifiedInstaller is not {} file||verifiedPackage is not {} package)return;
  if(System.Windows.MessageBox.Show("Install the verified update now? BDM will save settings, back them up, close, and open the installer. Audio will stop.","BDM update",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
  updateBusy=true;RefreshUpdateButtons();
  using var op=CancellationTokenSource.CreateLinkedTokenSource(updateShutdown.Token);updateOperation=op;op.CancelAfter(TimeSpan.FromMinutes(2));
  try{
   await VerifyPackage(file,package,op.Token);PersistMixerSettings();string backup=BackupUpdateSettings();
   await VerifyPackage(file,package,op.Token);
   using var process=Process.Start(new ProcessStartInfo(file){UseShellExecute=true})??throw new IOException("Installer could not start");
   updateInstalling=true;RecordUpdate("Installer launched. Settings backup: "+backup);explicitExit=true;Close();
  }catch(Exception ex){RecordUpdate("Installation not started: "+ex.Message);}
  finally{updateOperation=null;updateBusy=false;RefreshUpdateButtons();}
 }
}
