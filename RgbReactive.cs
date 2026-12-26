namespace Bdm;
public partial class MainWindow {
 double ReactiveLevel(LightingProfile p){
  if(output==null||MasterMute.IsChecked==true)return 0;
  PeakMeter? source=p.Source==0?meter:rgbMeters.GetValueOrDefault(p.Source-1);
  return Math.Clamp((p.Effect==5?source?.Bass??0:source?.Peak??0)*p.Sensitivity,0,1);
 }
}
