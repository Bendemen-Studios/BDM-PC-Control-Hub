namespace Bdm;
sealed record CompatibilityDevice(string Name,string Id,string Vendor,string Capability,string Status);
sealed record DeviceModel(string Name,string Id,string Capability,bool Healthy,int Entries);
static class DeviceInventory {
 public static DeviceModel[] Summarize(IEnumerable<CompatibilityDevice> entries) =>
  entries.GroupBy(x=>x.Id,StringComparer.OrdinalIgnoreCase).Select(g=>{
   var first=g.First();
   var known=g.Key.ToUpperInvariant() switch {
    "1532:0091"=>("Razer Viper 8KHz","Experimental DPI / polling"),
    "03F0:0591"=>("HyperX Alloy Origins","Diagnostics only"),
    "1462:7D14"=>("MSI motherboard","Detection only"),
    "1532:0524" or "1532:0F1B"=>("Razer Seiren Emote","Detection only"),
    _=>(string.Empty,"Detection only")
   };
   var name=known.Item1;
   if(name.Length==0) {
    var best=g.Select(x=>x.Name).OrderByDescending(n=>n.Contains(first.Vendor,StringComparison.OrdinalIgnoreCase)).ThenBy(n=>n.Contains("HID",StringComparison.OrdinalIgnoreCase)||n.Contains("USB",StringComparison.OrdinalIgnoreCase)).ThenByDescending(n=>n.Length).First();
    name=best.Contains(first.Vendor,StringComparison.OrdinalIgnoreCase)?best:first.Vendor+" · "+best;
   }
   return new DeviceModel(name,g.Key,known.Item2,g.All(x=>x.Status.Equals("OK",StringComparison.OrdinalIgnoreCase)),g.Count());
  }).OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();
}
