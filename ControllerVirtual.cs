using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
namespace Bdm;
internal sealed class ControllerVirtual : IControllerOutput
{
    readonly ViGEmClient client;
    IXbox360Controller? xbox;
    IDualShock4Controller? ps4;
    internal ControllerVirtual(bool playstation)
    {
        client=new ViGEmClient();
        try
        {
            if(playstation){ps4=client.CreateDualShock4Controller();ps4.AutoSubmitReport=false;ps4.Connect();}
            else{xbox=client.CreateXbox360Controller();xbox.AutoSubmitReport=false;xbox.Connect();}
        }
        catch{Dispose();throw;}
    }
    public void Update(ControllerFrame f)
    {
        if(xbox!=null)
        {
            xbox.SetButtonsFull(f.XboxButtons());
            xbox.LeftThumbX=f.LX;xbox.LeftThumbY=ControllerFrame.Invert(f.LY);
            xbox.RightThumbX=f.RX;xbox.RightThumbY=ControllerFrame.Invert(f.RY);
            xbox.LeftTrigger=ControllerFrame.Trigger(f.LT);xbox.RightTrigger=ControllerFrame.Trigger(f.RT);
            xbox.SubmitReport();
        }
        if(ps4!=null)
        {
            ps4.SetButtonsFull(f.Ps4Buttons());ps4.SetSpecialButtonsFull((byte)(f.Down(5)?1:0));
            ps4.LeftThumbX=ControllerFrame.Stick(f.LX);ps4.LeftThumbY=ControllerFrame.Stick(f.LY);
            ps4.RightThumbX=ControllerFrame.Stick(f.RX);ps4.RightThumbY=ControllerFrame.Stick(f.RY);
            ps4.LeftTrigger=ControllerFrame.Trigger(f.LT);ps4.RightTrigger=ControllerFrame.Trigger(f.RT);
            ps4.SubmitReport();
        }
    }
    public void Dispose()
    {
        try{Update(default);}catch{}
        try{xbox?.Disconnect();}catch{}try{ps4?.Disconnect();}catch{}
        try{(xbox as IDisposable)?.Dispose();}catch{}try{ps4?.Dispose();}catch{}
        xbox=null;ps4=null;client.Dispose();
    }
}
