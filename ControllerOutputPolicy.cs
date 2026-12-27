namespace Bdm;
internal static class ControllerOutputPolicy
{
    // Only the two equivalent ViGEm personas may fall back automatically.
    internal static bool HasFallback(int target)=>target is 1 or 2;
    internal static int MaestroTarget(int target)=>target switch {1=>7,2=>6,3 or 4 or 5=>target,_=>0};
    internal static bool IsPs4(int target)=>target is 2 or 6;
    internal static string Name(int target)=>target switch {1 or 7=>"Xbox 360",2 or 6=>"DualShock 4",3=>"DualSense",4=>"Xbox Series",5=>"Switch Pro",_=>"Native"};
    internal static string InputName(ushort vendor,ushort product,string name)
    {
        if(vendor==0x18d1&&product==0x9400)return "Google Stadia Controller";
        // Preserve SDL's specific model name for Valve devices (including newer variants).
        if(vendor==0x28de&&!name.Contains("Steam",StringComparison.OrdinalIgnoreCase))return "Valve · "+name;
        return name;
    }
}
