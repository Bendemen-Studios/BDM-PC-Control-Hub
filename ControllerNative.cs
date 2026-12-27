using System.Runtime.InteropServices;
namespace Bdm;
internal static class ControllerNative
{
    const string Lib="SDL2.dll";
    const uint Flags=0x00002000|0x00000200;
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int SDL_InitSubSystem(uint flags);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern void SDL_QuitSubSystem(uint flags);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int SDL_SetHint([MarshalAs(UnmanagedType.LPUTF8Str)] string name,[MarshalAs(UnmanagedType.LPUTF8Str)] string value);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern int SDL_NumJoysticks();
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern int SDL_IsGameController(int index);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SDL_GameControllerNameForIndex(int index);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern int SDL_JoystickGetDeviceInstanceID(int index);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr SDL_GameControllerOpen(int index);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern void SDL_GameControllerClose(IntPtr pad);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern int SDL_GameControllerGetAttached(IntPtr pad);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern void SDL_GameControllerUpdate();
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern short SDL_GameControllerGetAxis(IntPtr pad,int axis);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern byte SDL_GameControllerGetButton(IntPtr pad,int button);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern int SDL_GameControllerHasLED(IntPtr pad);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern int SDL_GameControllerSetLED(IntPtr pad,byte r,byte g,byte b);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern int SDL_GameControllerHasRumble(IntPtr pad);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] internal static extern int SDL_GameControllerRumble(IntPtr pad,ushort low,ushort high,uint ms);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SDL_GameControllerGetJoystick(IntPtr pad);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickCurrentPowerLevel(IntPtr joystick);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SDL_GetError();
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickInstanceID(IntPtr joystick);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SDL_GameControllerPath(IntPtr pad);
    internal static string? PathFor(IntPtr pad)=>Marshal.PtrToStringUTF8(SDL_GameControllerPath(pad));
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern ushort SDL_JoystickGetDeviceVendor(int index);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern ushort SDL_JoystickGetDeviceProduct(int index);
    internal static string Name(int index)=>ControllerOutputPolicy.InputName(
        SDL_JoystickGetDeviceVendor(index),SDL_JoystickGetDeviceProduct(index),
        Marshal.PtrToStringUTF8(SDL_GameControllerNameForIndex(index))??"Controller");
    internal static string Error()=>Marshal.PtrToStringUTF8(SDL_GetError())??"Controller unavailable";
    internal static int Instance(IntPtr pad)=>SDL_JoystickInstanceID(SDL_GameControllerGetJoystick(pad));
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int SDL_JoystickEventState(int state);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int SDL_GameControllerEventState(int state);
    internal static void Init()
    {
        SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS","1");
        SDL_SetHint("SDL_JOYSTICK_HIDAPI_STEAM","1");
        SDL_SetHint("SDL_JOYSTICK_HIDAPI_STADIA","1");
        SDL_SetHint("SDL_JOYSTICK_HIDAPI_PS4_RUMBLE","1");
        SDL_SetHint("SDL_JOYSTICK_HIDAPI_PS5_RUMBLE","1");
        if(SDL_InitSubSystem(Flags)!=0)throw new InvalidOperationException(Error());
        SDL_JoystickEventState(0);SDL_GameControllerEventState(0);
    }
    internal static void Quit()=>SDL_QuitSubSystem(Flags);
    internal static ControllerFrame Read(IntPtr pad)
    {
        uint b=0;
        for(int i=0;i<15;i++)if(SDL_GameControllerGetButton(pad,i)!=0)b|=1u<<i;
        return new(b,SDL_GameControllerGetAxis(pad,0),SDL_GameControllerGetAxis(pad,1),SDL_GameControllerGetAxis(pad,2),SDL_GameControllerGetAxis(pad,3),SDL_GameControllerGetAxis(pad,4),SDL_GameControllerGetAxis(pad,5));
    }
    internal static string Battery(IntPtr pad)=>SDL_JoystickCurrentPowerLevel(SDL_GameControllerGetJoystick(pad)) switch {0=>"Empty",1=>"Low",2=>"Medium",3=>"Full",4=>"Wired",_=>"Unknown"};
}
