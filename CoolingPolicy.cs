using System.Text.RegularExpressions;
namespace Bdm;
internal static class CoolingPolicy {
 internal const int BoostSeconds=30;
 // Only unambiguous motherboard case headers. No CPU, GPU, pump, generic or USB channels.
 internal static bool CaseHeader(string name)=>Regex.IsMatch(name.Trim(),@"^(?:System|Chassis|Case|SYS)\s*Fan\s*#?\s*[1-9][0-9]*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 internal static bool GpuHeader(string name)=>Regex.IsMatch(name.Trim(),@"^(?:GPU\s*)?Fan(?:\s*#?\s*[1-9][0-9]*)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 internal static bool CanGpuBoost(string name,float? rpm,float? pwm,float min,float max,bool externalSoftwareMode)=>
  GpuHeader(name)&&rpm is >0&&float.IsFinite(rpm.Value)&&pwm is >=0 and <=100&&float.IsFinite(pwm.Value)&&float.IsFinite(min)&&float.IsFinite(max)&&min>=0&&min<=100&&max>=100&&!externalSoftwareMode;
 internal static bool MatchesAutoScope(string scope,bool gpu)=>scope=="auto"||(scope=="auto-gpu"&&gpu)||(scope=="auto-case"&&!gpu);
 // Never delay an increase; limit falling PWM after a temperature drop.
 internal static float SmoothDuty(float target,float last)=>target>=last?target:Math.Max(target,last-3);
 internal const string AutoCurve="30:70,50:70,60:80,70:90,75:100";
 internal static bool CanBoost(string name,float? rpm,float? pwm,float min,float max,bool externalSoftwareMode)=>
  CaseHeader(name) && rpm is >0 && float.IsFinite(rpm.Value) &&
  pwm is >=0 and <=100 && float.IsFinite(pwm.Value) &&
  float.IsFinite(min)&&float.IsFinite(max)&&min>=0&&min<=100&&max>=100&&!externalSoftwareMode;
 internal static (int T,int D)[] ParseCurve(string value){
  var points=value.Split(',').Select(s=>{var a=s.Split(':');if(a.Length!=2)throw new FormatException("Invalid curve.");return(T:int.Parse(a[0]),D:int.Parse(a[1]));}).ToArray();
  if(points.Length<2||points.Length>12||points.Any(p=>p.T<30||p.T>100||p.D<20||p.D>100)||points[^1].D!=100||points[^1].T>85)throw new FormatException("Invalid curve.");
  for(int i=1;i<points.Length;i++)if(points[i].T<=points[i-1].T||points[i].D<points[i-1].D)throw new FormatException("Invalid curve.");
  return points;
 }
 internal static float LiveDuty((int T,int D)[] points,float temp,float initial,float minimum=0){
  if(!float.IsFinite(temp)||temp<=0||temp>=150||!float.IsFinite(initial)||initial<0||initial>100||!float.IsFinite(minimum)||minimum<0||minimum>100)throw new InvalidOperationException("Invalid live sensor.");
  if(temp>=75)return 100;
  float duty=points[0].D;
  for(int i=1;i<points.Length;i++){var a=points[i-1];var b=points[i];if(temp>=b.T){duty=b.D;continue;}if(temp>a.T)duty=a.D+(b.D-a.D)*(temp-a.T)/(b.T-a.T);break;}
  return Math.Clamp(Math.Max(duty,Math.Max(70,Math.Max(initial,minimum))),70,100);
 }
}
