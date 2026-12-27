using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Bdm;
internal static class HidHidePolicy
{
    // Only Windows HID interface paths are accepted, never SDL names or broad VID/PID matches.
    internal static string? InstanceFromPath(string? path)
    {
        if(path==null)return null;
        var m=Regex.Match(path,@"^\\\\\?\\(HID#[A-Z0-9_&.-]+#[A-Z0-9_&.-]+)#\{[0-9a-f-]{36}\}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        return m.Success?m.Groups[1].Value.Replace('#','\\'):null;
    }
    internal static bool ValidInstance(string id)=>Regex.IsMatch(id,@"^HID\\[A-Z0-9_&.-]+\\[A-Z0-9_&.-]+$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool PresentGaming(string json,string id)
    {
        using var doc=JsonDocument.Parse(json);
        return doc.RootElement.EnumerateArray().SelectMany(c=>c.GetProperty("devices").EnumerateArray())
            .Count(d=>d.TryGetProperty("present",out var p)&&p.ValueKind==JsonValueKind.True&&d.TryGetProperty("deviceInstancePath",out var i)&&string.Equals(i.GetString(),id,StringComparison.OrdinalIgnoreCase))==1;
    }
    internal static string[] List(string output,string command)
    {
        var result=new List<string>();
        foreach(string raw in output.Split('\n',StringSplitOptions.RemoveEmptyEntries))
        {
            string line=raw.Trim();
            if(line.Length==0)continue;
            string prefix=command+" \"";
            if(!line.StartsWith(prefix,StringComparison.Ordinal)||!line.EndsWith('"'))throw new InvalidDataException("Unexpected HidHide response.");
            result.Add(line[prefix.Length..^1]);
        }
        return result.ToArray();
    }
    internal static bool CanEnable(bool active,int hiddenCount)=>active||hiddenCount==0;
}
