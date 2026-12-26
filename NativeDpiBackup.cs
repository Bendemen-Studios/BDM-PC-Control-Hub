using System.Windows;
using System.IO;
using System.Text.Json;
namespace Bdm;
public partial class MainWindow {
 public sealed record DpiStageSnapshot(int Stage,int X,int Y);
 public sealed record DpiSlotSnapshot(int Slot,int Active,DpiStageSnapshot[] Stages);
 public sealed record DpiBackupDocument(int Schema,string Device,DpiSlotSnapshot[] Slots);
 static DpiSlotSnapshot DecodeDpiSnapshot(byte[] r,byte slot){
  int count=r[11],active=r[10];if(count<1||count>5||active<1||active>count)throw new InvalidOperationException("Unknown DPI stage layout.");
  var stages=new List<DpiStageSnapshot>();for(int i=0;i<count;i++){int j=12+i*7;int x=(r[j+1]<<8)|r[j+2],y=(r[j+3]<<8)|r[j+4];if(r[j]!=i+1||x<100||x>20000||y<100||y>20000)throw new InvalidOperationException("Unknown DPI encoding.");stages.Add(new(i+1,x,y));}return new(slot,active,stages.ToArray());
 }
 DpiBackupDocument ReadDpiBackup(){
  if(VendorProcesses().Any(n=>new[]{"razer","synapse","signalrgb"}.Any(x=>n.Contains(x,StringComparison.OrdinalIgnoreCase))))throw new InvalidOperationException("Close competing software first.");
  using var h=OpenViper();var slots=new List<DpiSlotSnapshot>();for(byte slot=1;slot<=5;slot++)slots.Add(DecodeDpiSnapshot(ReadViperDpiReport(h,slot),slot));return new(1,"1532:0091",slots.ToArray());
 }
 async void ExportNativeDpiBackup(object sender,RoutedEventArgs e){
  if(viperBusy)return;var dialog=new Microsoft.Win32.SaveFileDialog{Filter="BDM DPI backup (*.json)|*.json",FileName="Viper-DPI-backup.json"};if(dialog.ShowDialog()!=true)return;
  viperBusy=true;try{var backup=await Task.Run(ReadDpiBackup);File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(backup,new JsonSerializerOptions{WriteIndented=true}));ViperStatus.Text="Five slots exported. Read-only backup; no hardware restore or write performed.";}catch(Exception ex){ViperStatus.Text=ex.Message;}finally{viperBusy=false;}
 }
 async void CompareNativeDpiBackup(object sender,RoutedEventArgs e){
  if(viperBusy)return;var dialog=new Microsoft.Win32.OpenFileDialog{Filter="BDM DPI backup (*.json)|*.json"};if(dialog.ShowDialog()!=true)return;
  viperBusy=true;try{if(new FileInfo(dialog.FileName).Length>65536)throw new InvalidOperationException("Backup too large.");var old=JsonSerializer.Deserialize<DpiBackupDocument>(File.ReadAllText(dialog.FileName));if(old is null||old.Schema!=1||old.Device!="1532:0091"||old.Slots is null||old.Slots.Length!=5||old.Slots.Any(s=>s is null||s.Stages is null||s.Stages.Length<1||s.Stages.Length>5||s.Active<1||s.Active>s.Stages.Length||s.Stages.Any(t=>t is null||t.X<100||t.X>20000||t.Y<100||t.Y>20000))||!old.Slots.Select(s=>s.Slot).OrderBy(n=>n).SequenceEqual(Enumerable.Range(1,5)))throw new InvalidOperationException("Invalid backup.");var current=await Task.Run(ReadDpiBackup);var lines=current.Slots.Select(s=>{var before=old.Slots.Single(t=>t.Slot==s.Slot);return $"Slot {s.Slot}: "+(before.Active==s.Active&&before.Stages.SequenceEqual(s.Stages)?"matches":"changed");});ViperStatus.Text=string.Join("\n",lines)+"\nRead-only comparison; no hardware changes.";}catch(Exception ex){ViperStatus.Text=ex.Message;}finally{viperBusy=false;}
 }
}
