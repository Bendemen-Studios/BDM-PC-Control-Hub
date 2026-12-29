using NAudio.CoreAudioApi;
using System.Windows.Controls;
namespace Bdm;
public partial class MainWindow {
 bool BackendMatches(MMDevice d,int i)=>AudioBackend.SelectedIndex==1?NativeEndpoints.Matches(d,i):NativeEndpoints.CableMatches(d,i);
 void AudioBackendChanged(object sender,SelectionChangedEventArgs e){if(!ready)return;Stop();Refresh();Status.Text="Audio backend changed. Select output and start audio.";}
}
