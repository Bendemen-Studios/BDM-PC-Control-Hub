namespace Bdm;
// Missing properties from older background.json retain their original values,
// while new read-only monitors default to enabled.
internal sealed record StartupServicesOptions(
 bool Minimized=false,bool AutoAudio=false,bool CloseToTray=false,bool Recover=false,
 bool MonitorHardware=true,bool MonitorCooling=true,bool ScanFanSensors=false,bool AutoFanControl=false,int FanScope=0){
 [System.Text.Json.Serialization.JsonIgnore]
 internal int SafeFanScope=>FanScope is >=0 and <=2?FanScope:0;
 internal bool CanStartFanControl(bool recovery,bool elevated,bool competing)=>AutoFanControl&&FanScope is >=0 and <=2&&!recovery&&elevated&&!competing;
}
