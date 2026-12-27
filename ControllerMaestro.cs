using HIDMaestro;
using System.Security.Principal;

namespace Bdm;
internal interface IControllerOutput : IDisposable
{
    void Update(ControllerFrame frame);
}
internal sealed class ControllerMaestro : IControllerOutput
{
    HMContext? context;
    HMController? controller;
    internal static bool IsAdministrator
    {
        get
        {
            using var identity=WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }
    internal static string Name(int target)=>target switch
    {
        3=>"DualSense",4=>"Xbox Series",5=>"Switch Pro",6=>"DualShock 4",7=>"Xbox 360",
        _=>throw new ArgumentOutOfRangeException(nameof(target))
    };
    internal static string ProfileId(int target)=>target switch
    {
        3=>"dualsense",4=>"xbox-series-xs-bt",5=>"switch-pro-usb",
        6=>"dualshock-4-v2",7=>"xbox-360-wired",
        _=>throw new ArgumentOutOfRangeException(nameof(target))
    };
    internal ControllerMaestro(int target)
    {
        if(!IsAdministrator)throw new UnauthorizedAccessException("Run BDM as administrator.");
        try
        {
            // Explicit USB/IP only. Never invoke the UMDF installer or trust a new root.
            context=new HMContext(HMBackend.Usbip);
            context.LoadDefaultProfiles();
            var profile=context.GetProfile(ProfileId(target))??throw new InvalidOperationException("HIDMaestro profile missing.");
            controller=context.CreateController(profile,null,HMBackend.Usbip);
            Update(default);
        }
        catch {Dispose();throw;}
    }
    public void Update(ControllerFrame f)
    {
        if(controller==null)return;
        var state=new HMGamepadState
        {
            Axes=HMGamepadStateHelpers.StandardAxes(controller.Profile,
                MaestroInput.Stick(f.LX),MaestroInput.Stick(f.LY),
                MaestroInput.Stick(f.RX),MaestroInput.Stick(f.RY),
                MaestroInput.Trigger(f.LT),MaestroInput.Trigger(f.RT)),
            Buttons=(HMButton)MaestroInput.Buttons(f),
            Hat=(HMHat)MaestroInput.Hat(f)
        };
        controller.SubmitState(in state);
    }
    public void Dispose()
    {
        try{Update(default);}catch{}
        try{controller?.Dispose();}catch{}finally{controller=null;}
        try{context?.Dispose();}catch{}finally{context=null;}
    }
}
