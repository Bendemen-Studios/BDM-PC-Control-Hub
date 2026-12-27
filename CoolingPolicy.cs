using System.Text.RegularExpressions;
namespace Bdm;
internal static class CoolingPolicy {
 internal const int BoostSeconds=30;
 // Only unambiguous motherboard case headers. No CPU, GPU, pump, generic or USB channels.
 internal static bool CaseHeader(string name)=>Regex.IsMatch(name.Trim(),@"^(?:System|Chassis|Case|SYS)\s*Fan\s*#?\s*[1-9][0-9]*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 internal static bool CanBoost(string name,float? rpm,float? pwm,float min,float max,bool externalSoftwareMode)=>
  CaseHeader(name) && rpm is >0 && float.IsFinite(rpm.Value) &&
  pwm is >=0 and <=100 && float.IsFinite(pwm.Value) &&
  float.IsFinite(min)&&float.IsFinite(max)&&min>=0&&min<=100&&max>=100&&!externalSoftwareMode;
}
