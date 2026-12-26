using System.Windows;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace Bdm;
public partial class MainWindow {
 void InspectNativeFormats(object sender, RoutedEventArgs args) {
  var lines = new List<string>{"Windows shared mix formats (read-only; not exclusive-mode capabilities)."};
  try {
   var render = devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).ToList();
   for(int i=0;i<NativeEndpoints.Names.Length;i++) {
    var matches=render.Where(d=>NativeEndpoints.Matches(d,i)).ToList();
    if(matches.Count!=1){lines.Add($"{NativeEndpoints.Names[i]}: {(matches.Count==0?"missing":"ambiguous")}");continue;}
    try {
     var f=matches[0].AudioClient.MixFormat;
     bool valid=NativeFormatPolicy.Accept(i,f.Channels,f.SampleRate);
     lines.Add($"{NativeEndpoints.Names[i]}: {f.Channels}ch / {f.SampleRate} Hz / {f.BitsPerSample} bit | {(valid?"target format":"outside target")}");
    } catch(Exception ex){lines.Add($"{NativeEndpoints.Names[i]}: {ex.Message}");}
   }
   if(Outputs.SelectedItem is MMDevice dest){var f=dest.AudioClient.MixFormat;lines.Add($"Physical output: {f.Channels}ch / {f.SampleRate} Hz / {f.BitsPerSample} bit");}
  } catch(Exception ex){lines.Add(ex.Message);}
  NativeFormatReport.Text=string.Join(Environment.NewLine,lines);
 }
}
internal static class NativeFormatPolicy {
 internal static bool Accept(int index,int channels,int rate) => index switch {
  0 => (channels is 2 or 6 or 8) && (rate is 48000 or 96000),
  2 => (channels is 2 or 6 or 8) && (rate is 44100 or 48000 or 96000 or 192000),
  5 => channels==2 && (rate is 44100 or 48000 or 96000 or 192000),
  1 or 3 or 4 => channels==2 && rate==48000,
  _ => false
 };
}
