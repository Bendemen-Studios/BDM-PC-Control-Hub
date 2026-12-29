using System.Windows;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace Bdm;
public partial class MainWindow {
 WasapiCapture? microphoneCapture;
 MMDevice? microphoneMeterDevice;
 void RefreshMicrophones(){
  StopMicrophoneTest();
  var mics=devices.EnumerateAudioEndPoints(DataFlow.Capture,DeviceState.Active).ToList();
  Microphones.ItemsSource=mics;
  if(preferredMicId==null){
   try{using var def=devices.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Communications);preferredMicId=mics.FirstOrDefault(d=>d.ID==def.ID)?.ID;}catch{}
   preferredMicId??=mics.FirstOrDefault()?.ID;
  }
  Microphones.SelectedItem=mics.FirstOrDefault(d=>d.ID==preferredMicId);
  MicStatus.Text=Microphones.SelectedItem==null?"Saved microphone unavailable. Connect it and refresh devices.":"Microphone selected. Test locally; no recording or playback.";
 }
 void ToggleMicrophoneTest(object sender,RoutedEventArgs e){
  if(microphoneCapture!=null){StopMicrophoneTest();MicStatus.Text="Microphone test stopped.";return;}
  if(Microphones.SelectedItem is not MMDevice mic){MicStatus.Text="Select an available microphone first.";return;}
  try{
   var capture=new WasapiCapture(mic);microphoneCapture=capture;microphoneMeterDevice=mic;
   // The data callback deliberately discards all audio. No recording, routing or speaker monitoring.
   capture.DataAvailable+=(_,_)=>{};
   capture.RecordingStopped+=(_,args)=>Dispatcher.BeginInvoke(new Action(()=>{if(microphoneCapture!=capture)return;StopMicrophoneTest();MicStatus.Text=args.Exception==null?"Microphone test stopped.":"Microphone test failed: "+args.Exception.Message;}));
   capture.StartRecording();MicStatus.Text="Testing mic level only. Click Test microphone again to stop.";
  }catch(Exception ex){StopMicrophoneTest();MicStatus.Text="Microphone test unavailable: "+ex.Message;}
 }
 void UpdateMicrophoneMeter(){
  if(microphoneCapture==null||microphoneMeterDevice==null)return;
  try{MicLevel.Value=Math.Clamp(microphoneMeterDevice.AudioMeterInformation.MasterPeakValue,0,1);}
  catch(Exception ex){StopMicrophoneTest();MicStatus.Text="Microphone unavailable: "+ex.Message;}
 }
 void StopMicrophoneTest(){
  var capture=microphoneCapture;microphoneCapture=null;microphoneMeterDevice=null;
  if(capture!=null){try{capture.StopRecording();}catch{}try{capture.Dispose();}catch{}}
  if(MicLevel!=null)MicLevel.Value=0;
 }
 void OpenMicrophoneSettings(object sender,RoutedEventArgs e){
  try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:sound"){UseShellExecute=true});}
  catch(Exception ex){MicStatus.Text=ex.Message;}
 }
}