namespace Bdm;
// Viper 8KHz (1532:0091), extended matrix static logo command.
// Protocol reference: OpenRazer driver/razermouse_driver.c and razerchromacommon.c.
internal static class ViperRgbPackets {
 internal static byte[] StaticLogo(string hex,int brightness){
  var rgb=LightingColor.Rgb(LightingColor.Static(hex,brightness));
  var b=new byte[91];b[2]=0x1f;b[6]=9;b[7]=0x0f;b[8]=2;
  b[9]=1;b[10]=4;b[11]=1;b[14]=1;b[15]=(byte)rgb[0];b[16]=(byte)rgb[1];b[17]=(byte)rgb[2];
  b[89]=Checksum(b);return b;
 }
 static byte Checksum(byte[] b){byte c=0;for(int i=3;i<=88;i++)c^=b[i];return c;}
 internal static bool Accepted(byte[] b)=>b.Length==91&&b[0]==0&&b[1]==2&&b[2]==0x1f&&b[3]==0&&b[4]==0&&b[5]==0&&b[7]==0x0f&&b[8]==2&&b[89]==Checksum(b);
}
