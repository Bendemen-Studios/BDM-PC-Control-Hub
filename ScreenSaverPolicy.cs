namespace Bdm;
internal static class ScreenSaverPolicy {
 internal static readonly int[] IdleMinutes={1,5,10,15,30,60};
 internal static int Minutes(int index)=>IdleMinutes[Math.Clamp(index,0,IdleMinutes.Length-1)];
 internal static uint IdleMilliseconds(uint current,uint lastInput)=>unchecked(current-lastInput);
 internal static string Color(string normal,bool blackout)=>blackout?"000000":normal;
}
internal sealed record ScreenSaverSettings(bool Enabled=false,int IdleIndex=1,int Mode=0,bool Blackout=true);

// Inhibit independently: a resume does not imply the Windows session is unlocked.
internal sealed class ScreenSaverActivation {
 internal bool Locked {get;private set;}
 internal bool Suspended {get;private set;}
 internal bool CanStart=>!Locked&&!Suspended;
 ulong? restartTick;
 internal void RestartIdle(ulong now)=>restartTick=now;
 internal void SetLocked(bool locked,ulong now){Locked=locked;RestartIdle(now);}
 internal void SetSuspended(bool suspended,ulong now){Suspended=suspended;RestartIdle(now);}
 internal bool CanAutoStart(bool enabled,bool fullscreen,uint? attemptedInput,ulong now,uint lastInput,int delayIndex){
  if(!CanStart||!enabled||fullscreen||attemptedInput==lastInput)return false;
  ulong delay=(ulong)ScreenSaverPolicy.Minutes(delayIndex)*60000;
  if(restartTick is ulong restart&&(now<restart||now-restart<delay))return false;
  return ScreenSaverPolicy.IdleMilliseconds(unchecked((uint)now),lastInput)>=delay;
 }
}
