using System.Management;
using System.Windows;
using D=System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using HidSharp;
namespace Bdm;
public partial class MainWindow {
 static string? KnownUsbDisplay(string id){
  string u=id.ToUpperInvariant();
  foreach(var (vid,pid,label) in new (string,string,string)[]{
   ("264A","233C","Thermaltake round LCD"),("264A","233D","Thermaltake 3.9 panel"),("264A","2347","Thermaltake 6-inch panel"),
   ("0416","7391","Lian Li Galahad II LCD"),("0416","7395","Lian Li Galahad II LCD"),("0416","7398","Lian Li HydroShift LCD"),("0416","7399","Lian Li HydroShift RGB LCD"),("0416","739A","Lian Li HydroShift TL LCD"),("04FC","7393","Lian Li UNI TL LCD"),("0416","7372","Lian Li UNI TL hub"),("0416","7371","Lian Li Galahad II Trinity Performance"),("0416","7373","Lian Li Galahad II Trinity")})
   if(u.Contains($"VID_{vid}&PID_{pid}"))return $"{label} ({vid}:{pid})";
  return null;
 }
 async void ScanVendorLcd(object sender,RoutedEventArgs e){
  VendorLcdStatus.Text="Scanning…";
  try{var found=await Task.Run(()=>{
   using var search=new ManagementObjectSearcher("SELECT PNPDeviceID FROM Win32_PnPEntity WHERE Present=True");using var result=search.Get();
   var names=new HashSet<string>();
   foreach(ManagementObject device in result){using(device){if(KnownUsbDisplay(device["PNPDeviceID"]?.ToString()??"") is string name)names.Add(name);}}
   return names.OrderBy(x=>x).ToArray();
  });VendorLcdStatus.Text=found.Length==0?"No known vendor LCD / AIO detected.":string.Join("\n",found)+"\nUSB screen upload not yet validated.";}catch(Exception ex){VendorLcdStatus.Text=ex.Message;}
 }
 void ExportSakuraLcd(object sender,RoutedEventArgs e){
  var (w,h)=LcdImageSize.SelectedIndex switch{1=>(480,480),2=>(128,480),_=>(400,400)};
  var dialog=new Microsoft.Win32.SaveFileDialog{Filter="JPEG image|*.jpg",FileName=$"BDM-Sakura-{w}x{h}.jpg",DefaultExt=".jpg",AddExtension=true};
  if(dialog.ShowDialog()!=true)return;
  try{
   using var bmp=new D.Bitmap(w,h);using var g=D.Graphics.FromImage(bmp);g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(D.Color.Black);
   g.ScaleTransform(w/400f,h/400f);using var branch=new D.Pen(D.Color.FromArgb(155,155,155),4);
   g.DrawBezier(branch,402,0,290,45,375,150,182,178);g.DrawBezier(branch,347,52,291,68,263,60,220,25);
   g.DrawBezier(branch,0,400,73,340,56,255,158,236);g.DrawBezier(branch,72,320,120,350,195,349,224,309);
   using var white=new D.SolidBrush(D.Color.White);using var gray=new D.SolidBrush(D.Color.FromArgb(165,165,165));var random=new Random(2402);
   for(int i=0;i<34;i++){float x=random.Next(14,387),y=random.Next(8,393);var state=g.Save();g.TranslateTransform(x,y);g.RotateTransform(random.Next(0,360));g.FillEllipse(i%3==0?gray:white,-3,-9,6,18);g.Restore(state);}
   using var font=new D.Font("Segoe UI",24,D.FontStyle.Bold);using var small=new D.Font("Segoe UI",11);using var format=new D.StringFormat{Alignment=D.StringAlignment.Center};
   g.FillRectangle(D.Brushes.Black,112,174,176,62);g.DrawString("SAKURA",font,white,new D.RectangleF(0,176,400,35),format);g.DrawString("BDM",small,gray,new D.RectangleF(0,214,400,25),format);
   bmp.Save(dialog.FileName,ImageFormat.Jpeg);VendorLcdStatus.Text="Sakura JPEG exported. Import using your LCD software.";
  }catch(Exception ex){VendorLcdStatus.Text=ex.Message;}
 }
 async void ReadVendorAio(object sender,RoutedEventArgs e){
  if(vendorFanScan||vendorFanStop!=null)return;vendorFanScan=true;
  try{VerifyVendorExclusive();VendorLcdStatus.Text=await Task.Run(()=>{
   var candidates=DeviceList.Local.GetHidDevices().Where(d=>d.VendorID==0x0416&&(d.ProductID is 0x7391 or 0x7395 or 0x7398 or 0x7399 or 0x739a)&&d.GetMaxOutputReportLength()==1024&&d.GetMaxInputReportLength()==512).ToArray();
   if(candidates.Length!=1)throw new InvalidOperationException("Expected one compatible Galahad / HydroShift LCD interface.");
   using var stream=OpenVendorStream(new VendorUsbFan(candidates[0],false));var command=VendorFanPackets.Packet(1024,1,0x81);stream.Write(command,0,command.Length);var p=new byte[512];
   if(stream.Read(p,0,p.Length)!=512||p[0]!=1||p[1]!=0x81||p[5]<4||p[5]>58)throw new InvalidOperationException("No valid AIO reply.");
   int fan=p[6]<<8|p[7],pump=p[8]<<8|p[9];if(fan>6000||pump>6000)throw new InvalidOperationException("Invalid RPM.");
   return $"Fan {fan} RPM · Pump {pump} RPM"+(p[5]>=7&&p[10]!=0&&p[11]<=100?$" · Coolant {p[11]+(p[12]%10)/10.0:F1} °C":"");
  });}catch(Exception ex){VendorLcdStatus.Text=ex.Message;}finally{vendorFanScan=false;}
 }
}
