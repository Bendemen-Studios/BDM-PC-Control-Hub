namespace Bdm;
// Protocol adapted from HyperX Studio (MIT), pinned reference and license in docs/rc247.md.
internal static class HyperXRgbPackets {
 internal const int LedCount=107, SlotCount=126, ReportLength=65;
 static readonly HashSet<int> EmptySlots=new(){23,29,41,47,59,70,71,87,88,93,99,100,102,108,113,114,120,123,124};
 internal static bool Matches(int vid,int pid,string path,int featureLength) =>
  vid==0x03f0&&pid==0x0591&&featureLength==ReportLength&&
  System.Text.RegularExpressions.Regex.IsMatch(path,@"(?:^|#)vid_03f0&pid_0591&mi_00(?:&col[0-9a-f]{2})?#",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 internal static byte[][] Frame(Func<int,(byte R,byte G,byte B)> color){
  var packets=new byte[9][];
  packets[0]=new byte[ReportLength];packets[0][1]=4;packets[0][2]=0xf2;packets[0][9]=9;
  for(int p=1;p<packets.Length;p++)packets[p]=new byte[ReportLength];
  int led=0;
  for(int slot=0;slot<SlotCount;slot++){
   var report=packets[1+slot/16];int offset=1+4*(slot%16);
   var rgb=EmptySlots.Contains(slot)?(R:(byte)0,G:(byte)0,B:(byte)0):color(led++);
   report[offset]=0x81;report[offset+1]=rgb.R;report[offset+2]=rgb.G;report[offset+3]=rgb.B;
  }
  return packets;
 }
}
