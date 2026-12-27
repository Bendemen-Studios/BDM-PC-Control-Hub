namespace Bdm;
internal readonly record struct ControllerFrame(uint Buttons, short LX, short LY, short RX, short RY, short LT, short RT)
{
    internal bool Down(int button) => (Buttons & (1u << button)) != 0;
    internal ControllerFrame WithProfile(int deadzone, bool swapFaces)
    {
        uint buttons=Buttons;
        if(swapFaces)
        {
            buttons &= ~15u;
            buttons |= ((Buttons&1u)<<1)|((Buttons&2u)>>1)|((Buttons&4u)<<1)|((Buttons&8u)>>1);
        }
        return new(buttons, Axis(LX,deadzone),Axis(LY,deadzone),Axis(RX,deadzone),Axis(RY,deadzone),LT,RT);
    }
    internal static short Axis(short value,int percent)
    {
        int d=Math.Clamp(percent,0,50)*32767/100;
        int n=Math.Abs((int)value);
        if(n<=d)return 0;
        return (short)Math.Clamp(Math.Sign(value)*(n-d)*32767L/(32767-d),short.MinValue,short.MaxValue);
    }
    internal static short Invert(short v)=>(short)Math.Clamp(-(int)v,short.MinValue,short.MaxValue);
    internal static byte Stick(short value)=>(byte)((((int)value+32768)*255L+32767)/65535);
    internal static byte Trigger(short value)=>(byte)(Math.Clamp((int)value,0,32767)*255L/32767);
    internal ushort XboxButtons()
    {
        ushort result=0;
        int[] masks={0x1000,0x2000,0x4000,0x8000,0x20,0x400,0x10,0x40,0x80,0x100,0x200,1,2,4,8};
        for(int i=0;i<masks.Length;i++)if(Down(i))result|=(ushort)masks[i];
        return result;
    }
    internal ushort Ps4Buttons()
    {
        bool u=Down(11),d=Down(12),l=Down(13),r=Down(14);
        if(u&&d)u=d=false;if(l&&r)l=r=false;
        int hat=u?(r?1:l?7:0):d?(r?3:l?5:4):r?2:l?6:8;
        int[] masks={0x20,0x40,0x10,0x80,0x1000,0,0x2000,0x4000,0x8000,0x100,0x200};
        for(int i=0;i<masks.Length;i++)if(Down(i))hat|=masks[i];
        if(LT>0)hat|=0x400;if(RT>0)hat|=0x800;
        return (ushort)hat;
    }
}
