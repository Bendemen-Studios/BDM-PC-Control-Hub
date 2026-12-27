using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
namespace Bdm;
internal sealed class ControllerHidHide
{
    readonly string cli;
    readonly string journal;
    sealed record Lease(string Instance,bool EnabledCloak);
    internal ControllerHidHide(string journalPath)
    {
        journal=journalPath;
        cli=FindCli()??throw new InvalidOperationException("HidHide CLI not installed.");
    }
    internal static string? FindCli()
    {
        foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)}.Distinct())
        {
            if(string.IsNullOrEmpty(root))continue;
            foreach(string vendor in new[]{"Nefarius Software Solutions","Nefarius"})
            foreach(string sub in new[]{"","x64","bin"})
            {
                string p=Path.Combine(root,vendor,"HidHide",sub,"HidHideCLI.exe");
                if(File.Exists(p))return p;
            }
        }
        return null;
    }
    string Run(params string[] args)
    {
        // HidHideCLI parses its raw command line; quoted arguments preserve the exact instance/path.
        if(args.Any(a=>a.Contains('"')||a.Contains('\r')||a.Contains('\n')))throw new InvalidOperationException("Invalid HidHide argument.");
        var psi=new ProcessStartInfo(cli,string.Join(" ",args.Select(a=>a.StartsWith("--",StringComparison.Ordinal)?a:"\""+a+"\"")))
        {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(cli)!};
        using var p=Process.Start(psi)??throw new InvalidOperationException("HidHide CLI could not start.");
        var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();
        if(!p.WaitForExit(5000)){try{p.Kill();}catch{}throw new TimeoutException("HidHide CLI timed out.");}
        if(!Task.WaitAll(new Task[]{output,error},1000)||p.ExitCode!=0||!string.IsNullOrWhiteSpace(error.Result))
            throw new InvalidOperationException("HidHide CLI failed. Open the HidHide configuration utility.");
        return output.Result.Trim().TrimStart('\ufeff');
    }
    bool Flag(string query,string on,string off)=>Run(query) switch {var s when s==on=>true,var s when s==off=>false,_=>throw new InvalidDataException("Unexpected HidHide state.")};
    string[] Hidden()=>HidHidePolicy.List(Run("--dev-list"),"--dev-hide");
    static bool Has(IEnumerable<string> a,string b)=>a.Contains(b,StringComparer.OrdinalIgnoreCase);
    internal string Status()=>Flag("--cloak-state","--cloak-on","--cloak-off")?"HidHide · enabled":"HidHide · available";
    internal bool Pending=>File.Exists(journal);
    internal string Hide(string? path)
    {
        if(Pending)throw new InvalidOperationException("Recover the previous BDM hide session first.");
        string id=HidHidePolicy.InstanceFromPath(path)??throw new InvalidOperationException("No exact HID path. Use HidHide utility manually.");
        if(!PhysicalBus(id)||!HidHidePolicy.PresentGaming(Run("--dev-gaming"),id))throw new InvalidOperationException("Physical gaming device not verified. Nothing hidden.");
        if(Flag("--inv-state","--inv-on","--inv-off"))throw new InvalidOperationException("HidHide inverse mode is enabled. No changes made.");
        bool active=Flag("--cloak-state","--cloak-on","--cloak-off");
        var hidden=Hidden();
        if(!HidHidePolicy.CanEnable(active,hidden.Length))throw new InvalidOperationException("Disabled HidHide has existing hidden devices. Enable manually first.");
        string exe=Environment.ProcessPath??throw new InvalidOperationException("BDM executable path unavailable.");
        if(!Has(HidHidePolicy.List(Run("--app-list"),"--app-reg"),exe))
        {
            Run("--app-reg",exe);
            if(!Has(HidHidePolicy.List(Run("--app-list"),"--app-reg"),exe))throw new InvalidOperationException("BDM registration not verified.");
        }
        if(Has(hidden,id))return "HidHide · already configured (unchanged)";
        Directory.CreateDirectory(Path.GetDirectoryName(journal)!);
        // Durable recovery record before any device change; no changes to other hid entries.
        using(var file=new FileStream(journal,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            JsonSerializer.Serialize(file,new Lease(id,!active));file.Flush(true);
        }
        try
        {
            if(active)Run("--dev-hide",id);else Run("--dev-hide",id,"--cloak-on");
            if(!Has(Hidden(),id)||!Flag("--cloak-state","--cloak-on","--cloak-off"))throw new InvalidOperationException("Hide request not verified.");
            return "HidHide · configured; game/controller may need reconnect";
        }
        catch{try{Restore();}catch{}throw;}
    }
    internal void Restore()
    {
        if(!Pending)return;
        if(new FileInfo(journal).Length>4096)throw new InvalidDataException("Invalid HidHide recovery record.");
        var lease=JsonSerializer.Deserialize<Lease>(File.ReadAllText(journal))??throw new InvalidDataException("Invalid HidHide recovery record.");
        if(!HidHidePolicy.ValidInstance(lease.Instance))throw new InvalidDataException("Invalid HidHide device instance.");
        if(Has(Hidden(),lease.Instance))Run("--dev-unhide",lease.Instance);
        var remaining=Hidden();
        if(Has(remaining,lease.Instance))throw new InvalidOperationException("HidHide restore not verified.");
        if(lease.EnabledCloak&&remaining.Length==0&&!Flag("--inv-state","--inv-on","--inv-off")&&Flag("--cloak-state","--cloak-on","--cloak-off"))
        {
            Run("--cloak-off");
            if(Flag("--cloak-state","--cloak-on","--cloak-off"))throw new InvalidOperationException("HidHide cloak restore not verified.");
        }
        File.Delete(journal);
    }
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
    [DllImport("cfgmgr32.dll")] static extern uint CM_Get_Parent(out uint parent,uint node,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern uint CM_Get_Device_IDW(uint node,StringBuilder id,uint length,uint flags);
    static bool PhysicalBus(string id)
    {
        if(CM_Locate_DevNodeW(out uint node,id,0)!=0)return false;
        bool physical=false;
        for(int i=0;i<32;i++)
        {
            var name=new StringBuilder(512);
            if(CM_Get_Device_IDW(node,name,512,0)!=0)return false;
            string s=name.ToString().ToUpperInvariant();
            if(s.Contains("VIGEM")||s.Contains("HIDMAESTRO")||s.Contains("USBIP")||s.Contains("VIRTUAL")||s.StartsWith("ROOT\\")||s.StartsWith("SWD\\"))return false;
            if(s.StartsWith("USB\\VID_")||s.StartsWith("BTHENUM\\")||s.StartsWith("BTHLEDEVICE\\"))physical=true;
            if(s.StartsWith("HTREE\\ROOT\\"))return physical;
            if(CM_Get_Parent(out uint next,node,0)!=0||next==node)return false;
            node=next;
        }
        return false;
    }
}
