using System;
using System.Globalization;
using System.Text.Json;
namespace Bdm;
internal static class LightingColor {
 internal static string Static(string hex,int brightness){
  if(hex.StartsWith("#",StringComparison.Ordinal))hex=hex[1..];
  if(hex.Length!=6||!uint.TryParse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var n))throw new FormatException("Use #RRGGBB.");
  int Scale(uint v)=>(int)Math.Round(v*Math.Clamp(brightness,0,100)/100.0,MidpointRounding.AwayFromZero);
  return $"{Scale((n>>16)&255):X2}{Scale((n>>8)&255):X2}{Scale(n&255):X2}";
 }
 internal static int[] Rgb(string hex){
  uint n=uint.Parse(Static(hex,100),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
  return new[]{(int)((n>>16)&255),(int)((n>>8)&255),(int)(n&255)};
 }
 internal static int Chroma(string hex){var rgb=Rgb(hex);return rgb[0]|rgb[1]<<8|rgb[2]<<16;}
 internal static bool SupportsWhite(JsonElement info){
  if(!info.TryGetProperty("leds",out var leds))return false;
  return leds.TryGetProperty("seglc",out var caps)&&caps.ValueKind==JsonValueKind.Array&&caps.GetArrayLength()>0&&caps[0].TryGetInt32(out int lc)&&(lc&2)!=0;
 }
 internal static int[] Wled(string hex,bool white){
  var rgb=Rgb(hex);
  if(!white)return rgb;
  // Neutral shades use only the dedicated white emitter. Explicitly clear white for colors.
  return rgb[0]==rgb[1]&&rgb[1]==rgb[2]?new[]{0,0,0,rgb[0]}:new[]{rgb[0],rgb[1],rgb[2],0};
 }
}
