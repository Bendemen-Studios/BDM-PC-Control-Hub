using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
namespace Bdm;
public partial class MainWindow {
 readonly List<ProgressBar> channelPeaks=new();
 WaveFileWriter? diagnosticWriter;
 DispatcherTimer? diagnosticTimer;
 string? diagnosticPath;
 System.Diagnostics.Stopwatch? diagnosticClock;
 long diagnosticFrames;
 DataTemplate ChannelTemplate(int index){var template=new DataTemplate();var text=new FrameworkElementFactory(typeof(TextBlock));text.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("FriendlyName"));template.VisualTree=text;return template;}
 void UpdateDiagnosticMeters(){for(int i=0;i<channelPeaks.Count;i++)channelPeaks[i].Value=rgbMeters.TryGetValue(i,out var peak)?Math.Clamp(peak.Peak,0,1):0;}
 void DiagnosticClick(object sender,RoutedEventArgs e){if(MessageBox.Show("Record up to 60 seconds of mixed audio to a local WAV file? Play only test sounds. Stop Audio ends the recording.","BDM diagnostics",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;StartMixer(true);}
 void StartDiagnostic(ISampleProvider source){var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"BDM Diagnostics");Directory.CreateDirectory(folder);diagnosticPath=Path.Combine(folder,$"mix-{DateTime.Now:yyyyMMdd-HHmmss-fff}.wav");var provider=new SampleToWaveProvider16(source);diagnosticWriter=new WaveFileWriter(diagnosticPath,provider.WaveFormat);diagnosticFrames=0;diagnosticClock=System.Diagnostics.Stopwatch.StartNew();int rate=provider.WaveFormat.SampleRate;int align=provider.WaveFormat.BlockAlign;var bytes=new byte[rate*align/5];diagnosticTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};diagnosticTimer.Tick+=(_,_)=>{try{long target=Math.Min(60L*rate,(long)(diagnosticClock!.Elapsed.TotalSeconds*rate));int frames=(int)Math.Min(target-diagnosticFrames,bytes.Length/align);if(frames>0){int read=provider.Read(bytes,0,frames*align);diagnosticWriter!.Write(bytes,0,read);diagnosticFrames+=read/align;}if(diagnosticFrames>=60L*rate){var path=diagnosticPath;Stop();Status.Text="Diagnostic saved: "+path;}}catch(Exception ex){Stop();Status.Text="Diagnostic failed: "+ex.Message;}};diagnosticTimer.Start();}
 void StopDiagnostic(){diagnosticTimer?.Stop();diagnosticTimer=null;try{diagnosticWriter?.Dispose();}catch(Exception ex){Status.Text="WAV finalization failed: "+ex.Message;}finally{diagnosticWriter=null;diagnosticClock=null;}}
}
