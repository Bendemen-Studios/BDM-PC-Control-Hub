namespace Bdm;
internal static class NolliePackets {
 internal static IEnumerable<byte[]> Gen1(int channels,int capacity,int[] counts,Func<int,int,(byte R,byte G,byte B)> color){
  if(!((channels==1&&capacity==630)||(channels==8&&capacity==126)))throw new ArgumentException("Unsupported model.");
  Validate(channels,capacity,counts);
  for(int ch=0;ch<channels;ch++){
   if(counts[ch]==0)continue;
   for(int packet=0;packet<capacity/21;packet++){
    var report=new byte[65];report[1]=(byte)(ch*(capacity/21)+packet);
    for(int l=0;l<21;l++){int index=packet*21+l;if(index>=counts[ch])continue;var rgb=color(ch,index);int i=2+3*l;report[i]=rgb.G;report[i+1]=rgb.R;report[i+2]=rgb.B;}
    yield return report;
   }
  }
  if(channels==8){var commit=new byte[65];commit[1]=255;yield return commit;}
 }
 // Gen-2 physical channel maps; cable rows are deliberately excluded.
 internal static IEnumerable<byte[]> Gen2(int channels,int[] counts,bool nos2,Func<int,int,(byte R,byte G,byte B)> color){
  if(channels!=16&&channels!=20)throw new ArgumentException("Unsupported model.");
  Validate(channels,256,counts);
  int[] map=channels==20?new[]{5,4,3,2,1,0,15,14,26,27,28,29,30,31,8,9,13,12,11,10}:nos2?
   new[]{3,2,1,0,8,9,10,11,4,5,6,7,15,14,13,12}:new[]{19,18,17,16,24,25,26,27,20,21,22,23,31,30,29,28};
  var active=Enumerable.Range(0,channels).Where(ch=>counts[ch]>0).OrderBy(ch=>map[ch]).ToArray();
  int lower=active.Where(ch=>map[ch]<16).Select(ch=>map[ch]).DefaultIfEmpty(-1).Max();
  int upper=active.Where(ch=>map[ch]>=16).Select(ch=>map[ch]).DefaultIfEmpty(-1).Max();
  foreach(int ch in active){
   int physical=map[ch];var report=new byte[1024];
   if(nos2){report[1]=(byte)physical;report[2]=(byte)(physical==upper?2:physical==lower?1:0);}
   else if(channels==16){report[1]=0x40;report[2]=report[3]=(byte)physical;report[4]=(byte)(physical==upper?2:0);}
   else{report[1]=(byte)physical;report[3]=(byte)(counts[ch]>>8);report[4]=(byte)counts[ch];}
   for(int l=0;l<counts[ch];l++){var rgb=color(ch,l);int i=5+3*l;report[i]=rgb.G;report[i+1]=rgb.R;report[i+2]=rgb.B;}
   yield return report;
  }
 }
 internal static void Validate(int channels,int capacity,int[] counts){
  if(counts.Length!=channels||counts.Any(x=>x<0||x>capacity)||counts.All(x=>x==0))throw new ArgumentException($"Enter {channels} LED counts, 0–{capacity}; at least one nonzero.");
 }
}
