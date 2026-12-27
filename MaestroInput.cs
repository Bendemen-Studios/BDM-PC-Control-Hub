namespace Bdm;
internal static class MaestroInput
{
    // SDL sticks: negative left/up, positive right/down. SDK normalized HID axes.
    internal static float Stick(short v)=>v<0?0.5f+v/65536f:0.5f+v/65534f;
    internal static float Trigger(short v)=>Math.Clamp((int)v,0,32767)/32767f;
    // HMButton A/B/X/Y/LB/RB/Back/Start/L3/R3/Guide.
    internal static uint Buttons(ControllerFrame f)
    {
        uint b=f.Buttons&15u;
        int[] bits={6,10,7,8,9,4,5};
        for(int i=0;i<bits.Length;i++)if(f.Down(i+4))b|=1u<<bits[i];
        return b;
    }
    // HMHat: neutral 0, N=1 clockwise to NW=8.
    internal static int Hat(ControllerFrame f)
    {
        bool u=f.Down(11),d=f.Down(12),l=f.Down(13),r=f.Down(14);
        if(u&&d)u=d=false;if(l&&r)l=r=false;
        return u?(r?2:l?8:1):d?(r?4:l?6:5):r?3:l?7:0;
    }
}
