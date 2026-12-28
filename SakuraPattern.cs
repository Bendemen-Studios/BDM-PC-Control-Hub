namespace Bdm;
internal static class SakuraPattern {
 internal static int CanonicalEffect(int effect)=>effect==7?6:effect;
 // Three drifting clusters, with different velocities and widths, on a dark field.
 internal static string Hex(int led,int count,double seconds,int speed,int brightness,bool gold=true){
  double position=(led+0.5)/Math.Max(1,count),t=seconds*Math.Clamp(speed,1,100)/100.0;
  static double Petal(double x,double center,double width){
   double d=x-center;d-=Math.Round(d);return Math.Pow(Math.Max(0,1-Math.Abs(d)/width),1.5);
  }
  double level=Math.Max(Petal(position,0.07+t*0.33,0.13),Math.Max(0.82*Petal(position,0.43+t*0.23,0.08),0.60*Petal(position,0.79+t*0.42,0.06)));
  int v=(int)Math.Round(255*level*Math.Clamp(brightness,0,100)/100.0);
  if(!gold)return $"{v:X2}{v:X2}{v:X2}";
  // Gold accents follow a separate drifting petal; monochrome remains unchanged.
  double accent=Petal(position,0.79+t*0.42,0.09);
  int g=(int)Math.Round(v*(1-0.25*accent)),b=(int)Math.Round(v*(1-0.78*accent));
  return $"{v:X2}{g:X2}{b:X2}";
 }
}
