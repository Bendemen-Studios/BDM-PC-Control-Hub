namespace Bdm;
internal static class VendorFanPackets {
 internal static byte[] Packet(int length,params byte[] prefix){if(length<prefix.Length||length>1024)throw new ArgumentException("Report length");var p=new byte[length];prefix.CopyTo(p,0);return p;}
 internal static byte[] TtRead(int port)=>Packet(65,0,0x33,0x51,TtPort(port));
 internal static byte[] TtInit()=>Packet(65,0,0xfe,0x33);
 static byte TtPort(int p)=>p is >=1 and <=5?(byte)p:throw new ArgumentOutOfRangeException(nameof(p));
 internal static byte[] TtSpeed(int port,int duty)=>duty is >=20 and <=100?Packet(65,0,0x32,0x51,TtPort(port),1,(byte)duty):throw new ArgumentOutOfRangeException(nameof(duty));
 internal static (int Rpm,int Duty) TtStatus(byte[] p,int port){
  if(p.Length!=65||p[0]!=0||p[1]!=0x33||p[2]!=0x51||p[3]!=TtPort(port)||p[5]>100)throw new InvalidOperationException("Invalid fan reply.");
  int rpm=p[6]|p[7]<<8;if(rpm>10000)throw new InvalidOperationException("Invalid RPM.");
  return (rpm,p[5]);
 }
 internal static bool TtAck(byte[] p,byte command,byte register)=>p.Length==65&&p[0]==0&&p[1]==command&&p[2]==register&&p[3]==0xfc;
 internal static byte[] TtRgb(int port,int count,Func<int,(byte R,byte G,byte B)> color){
  if(count<1||count>20)throw new ArgumentOutOfRangeException(nameof(count));var p=Packet(65,0,0x32,0x52,TtPort(port),0x18);
  for(int i=0;i<count;i++){var c=color(i);p[5+i*3]=c.G;p[6+i*3]=c.R;p[7+i*3]=c.B;}return p;
 }
 internal static bool LiKnown(int pid)=>pid is >=0xa100 and <=0xa106 or 0x5254;
 static int LiCh(int port)=>port is >=1 and <=4?port-1:throw new ArgumentOutOfRangeException(nameof(port));
 static byte LiReg(int pid)=>pid switch{0xa100 or 0xa106=>49,0xa101=>66,0xa102 or 0x5254 or 0xa103 or 0xa104 or 0xa105=>98,_=>throw new ArgumentOutOfRangeException(nameof(pid))};
 internal static byte[] LiSpeed(int port)=>Packet(65,0xe0,(byte)(0x20+LiCh(port)),0,100);
 internal static byte[] LiMode(int pid,int port,bool sync)=>Packet(65,0xe0,0x10,LiReg(pid),(byte)((sync?0x11:0x10)<<LiCh(port)),0,0);
 internal static byte[] LiRead()=>Packet(65,0xe0,0x50,0);
 internal static int LiRpm(byte[] p,int pid,int port){
  if(!LiKnown(pid)||p.Length!=65||p[0]!=0xe0)throw new InvalidOperationException("Invalid UNI reply.");
  int i=(pid is 0xa103 or 0xa104 or 0xa105?2:1)+LiCh(port)*2;int rpm=p[i]<<8|p[i+1];if(rpm>6000)throw new InvalidOperationException("Invalid RPM.");return rpm;
 }
}
