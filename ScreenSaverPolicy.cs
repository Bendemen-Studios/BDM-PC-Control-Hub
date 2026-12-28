namespace Bdm;
internal static class ScreenSaverPolicy {
 internal static readonly int[] IdleMinutes={1,5,10,15,30,60};
 internal static int Minutes(int index)=>IdleMinutes[Math.Clamp(index,0,IdleMinutes.Length-1)];
 internal static uint IdleMilliseconds(uint current,uint lastInput)=>unchecked(current-lastInput);
 internal static string Color(string normal,bool blackout)=>blackout?"000000":normal;
}
internal sealed record ScreenSaverSettings(bool Enabled=false,int IdleIndex=1,int Mode=0,bool Blackout=true);
