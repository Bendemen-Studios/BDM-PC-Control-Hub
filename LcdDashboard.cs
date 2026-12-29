using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using D=System.Drawing;
using DI=System.Drawing.Imaging;
namespace Bdm;
public partial class MainWindow {
 Window? lcdWindow;
 DispatcherTimer? lcdTimer;
 string? lcdMediaPath,lcdPreferredDisplay;
 bool lcdScanning;
 record LegacyLcdPreference(int Mode,string? Display,string? Media,bool Fit,int Size);
 record LcdPreferences(string? Media,string? Display);
 string LcdPreferencePath=>Path.Combine(Path.GetDirectoryName(settings)!,"lcd-preferences.json");
 void InitializeLcdPreferences(){
  try{if(File.Exists(LcdPreferencePath)&&System.Text.Json.JsonSerializer.Deserialize<LcdPreferences>(File.ReadAllText(LcdPreferencePath)) is { } p){lcdMediaPath=p.Media;lcdPreferredDisplay=p.Display;if(lcdMediaPath!=null)LcdMediaLabel.Text=Path.GetFileName(lcdMediaPath);}}catch(Exception ex){LcdStatus.Text=ex.Message;}
  try{var legacy=Path.Combine(Path.GetDirectoryName(settings)!,"lcd-settings.json");if(!File.Exists(LcdPreferencePath)&&File.Exists(legacy)&&System.Text.Json.JsonSerializer.Deserialize<LegacyLcdPreference>(File.ReadAllText(legacy)) is { } old){lcdMediaPath=old.Media;lcdPreferredDisplay=old.Display;LcdMode.SelectedIndex=Math.Clamp(old.Mode,0,LcdMode.Items.Count-1);LcdFit.IsChecked=old.Fit;LcdImageSize.SelectedIndex=Math.Clamp(old.Size,0,LcdImageSize.Items.Count-1);if(lcdMediaPath!=null)LcdMediaLabel.Text=Path.GetFileName(lcdMediaPath);}}catch(Exception ex){LcdStatus.Text=ex.Message;}
  LcdDisplays.SelectionChanged+=(_,_)=>{if(!CanSavePreferences||lcdScanning)return;lcdPreferredDisplay=(LcdDisplays.SelectedItem as LcdDisplay)?.Name;SaveLcdPreferences();};
  ScanLcd(this,new RoutedEventArgs());
 }
 void SaveLcdPreferences(){try{WritePreferences(LcdPreferencePath,new LcdPreferences(lcdMediaPath,lcdPreferredDisplay));}catch(Exception ex){LcdStatus.Text=ex.Message;}}
 LcdGif? lcdGif;
 MediaElement? lcdVideo;
 sealed record LcdDisplay(string Name,System.Drawing.Rectangle Bounds,bool Primary){
  public override string ToString()=>Name+$" · {Bounds.Width}×{Bounds.Height}"+(Primary?" (primary)":"");
 }
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
 static string ValidateLcdImage(string path){
  var file=new FileInfo(path);
  if(!file.Exists||file.Length<1||file.Length>40*1024*1024||!new[]{".png",".jpg",".jpeg",".bmp",".gif"}.Contains(file.Extension.ToLowerInvariant())||file.FullName.StartsWith(@"\",StringComparison.Ordinal)||new DriveInfo(Path.GetPathRoot(file.FullName)!).DriveType!=DriveType.Fixed)throw new InvalidOperationException("Choose a local image / GIF (up to 40 MB).");
  for(FileSystemInfo? item=file;item!=null;item=item is FileInfo fi?fi.Directory:((DirectoryInfo)item).Parent)
   if((item.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Linked media paths are not supported.");
  return file.FullName;
 }
 void ChooseLcdMedia(object sender,RoutedEventArgs e){
  var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Media (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.mp4;*.wmv;*.m4v)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.mp4;*.wmv;*.m4v",CheckFileExists=true};
  if(dialog.ShowDialog()!=true)return;
  try{
   string ext=Path.GetExtension(dialog.FileName).ToLowerInvariant();
   bool video=ext is ".mp4" or ".wmv" or ".m4v";
   lcdMediaPath=video?ValidateWallpaperVideo(dialog.FileName):ValidateLcdImage(dialog.FileName);
   LcdMode.SelectedIndex=video?3:2;LcdMediaLabel.Text=Path.GetFileName(lcdMediaPath);SaveLcdPreferences();LcdStatus.Text="Media selected.";
  }catch(Exception ex){LcdStatus.Text=ex.Message;}
 }
 void ScanLcd(object sender,RoutedEventArgs e){
  var displays=Forms.Screen.AllScreens.Select(s=>new LcdDisplay(s.DeviceName,s.Bounds,s.Primary)).ToArray();
  lcdScanning=true;try{LcdDisplays.ItemsSource=displays;lcdPreferredDisplay??=displays.FirstOrDefault(x=>!x.Primary)?.Name;LcdDisplays.SelectedItem=displays.FirstOrDefault(x=>x.Name==lcdPreferredDisplay);}finally{lcdScanning=false;}LcdStatus.Text=$"{displays.Length} Windows displays.";
 }
 static BitmapSource DecodeLcdImage(string file){
  using var input=File.OpenRead(ValidateLcdImage(file));
  var decoder=BitmapDecoder.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
  var frame=decoder.Frames[0];if(frame.PixelWidth<1||frame.PixelHeight<1||frame.PixelWidth>4096||frame.PixelHeight>4096)throw new InvalidOperationException("Image exceeds 4096 pixels per side.");
  frame.Freeze();return frame;
 }
 void OpenLcd(object sender,RoutedEventArgs e){
  if(LcdDisplays.SelectedItem is not LcdDisplay selected){LcdStatus.Text="Select a display.";return;}
  if(!Forms.Screen.AllScreens.Any(s=>s.DeviceName==selected.Name&&s.Bounds==selected.Bounds)){LcdStatus.Text="Display changed; scan again.";return;}
  if(selected.Primary&&System.Windows.MessageBox.Show("Use your main display? Press Esc to close.","LCD",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  CloseLcd();
  try{
   var window=new Window{Title="BDM LCD",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.Manual,Background=Brushes.Black,ShowInTaskbar=false,Topmost=true,Left=-10000,Top=-10000,Width=1,Height=1,Content=new Border{Background=Brushes.Black}};
   lcdWindow=window;window.PreviewKeyDown+=(_,key)=>{if(key.Key==System.Windows.Input.Key.Escape)window.Close();};
   window.Closed+=(_,_)=>{if(lcdWindow==window){lcdWindow=null;lcdTimer?.Stop();lcdTimer=null;lcdGif?.Dispose();lcdGif=null;lcdVideo?.Close();lcdVideo=null;LcdStatus.Text="LCD closed.";}};
   Action refresh=()=>{};
   var stretch=LcdFit.IsChecked==true?Stretch.Uniform:Stretch.UniformToFill;
   switch(LcdMode.SelectedIndex){
    case 1:
     var panel=new StackPanel{Margin=new Thickness(24),VerticalAlignment=VerticalAlignment.Center};
     var heading=new TextBlock{Text="BDM",Foreground=Brushes.IndianRed,FontSize=40,FontWeight=FontWeights.Bold};
     var readout=new TextBlock{Foreground=Brushes.White,FontSize=22,TextWrapping=TextWrapping.Wrap};
     var time=new TextBlock{Foreground=Brushes.Gray,FontSize=18};
     panel.Children.Add(heading);panel.Children.Add(readout);panel.Children.Add(time);window.Content=new Viewbox{Stretch=Stretch.Uniform,Child=panel};
     refresh=()=>{readout.Text=string.IsNullOrWhiteSpace(CoolingHardwareReadings.Text)?"Cooling sensors not running":CoolingHardwareReadings.Text;time.Text=DateTime.Now.ToString("HH:mm:ss");};break;
    case 2:
     var file=ValidateLcdImage(lcdMediaPath??throw new InvalidOperationException("Choose an image or GIF."));
     var picture=new System.Windows.Controls.Image{Stretch=stretch};
     if(Path.GetExtension(file).Equals(".gif",StringComparison.OrdinalIgnoreCase)){
      lcdGif=new LcdGif(file);picture.Source=lcdGif.Frame();refresh=()=>{if(lcdGif?.Advance()==true)picture.Source=lcdGif.Frame();};
     }else picture.Source=DecodeLcdImage(file);
     window.Content=picture;break;
    case 3:
     var video=ValidateWallpaperVideo(lcdMediaPath??throw new InvalidOperationException("Choose a video."));
     var player=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,IsMuted=true,Volume=0,Stretch=stretch,Source=new Uri(video,UriKind.Absolute)};
     lcdVideo=player;player.MediaEnded+=(_,_)=>{player.Position=TimeSpan.Zero;player.Play();};
     player.MediaFailed+=(_,args)=>{CloseLcd();LcdStatus.Text="Video unavailable: "+args.ErrorException.Message;};window.Content=player;break;
   }
   lcdTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(lcdGif!=null?33:1000)};
   int ticks=0;
   lcdTimer.Tick+=(_,_)=>{try{if(++ticks%(lcdGif!=null?30:1)==0&&!Forms.Screen.AllScreens.Any(s=>s.DeviceName==selected.Name&&s.Bounds==selected.Bounds)){CloseLcd();return;}refresh();}catch(Exception ex){CloseLcd();LcdStatus.Text=ex.Message;}};
   window.Show();var b=selected.Bounds;var hwnd=new System.Windows.Interop.WindowInteropHelper(window).Handle;
   if(!SetWindowPos(hwnd,new IntPtr(-1),b.X,b.Y,b.Width,b.Height,0x0010)){CloseLcd();LcdStatus.Text="Could not position LCD window.";return;}
   if(lcdWindow==window){refresh();lcdVideo?.Play();lcdTimer?.Start();LcdStatus.Text="LCD active · Esc to close.";}
  }catch(Exception ex){CloseLcd();LcdStatus.Text=ex.Message;}
 }
 void StopLcd(object sender,RoutedEventArgs e)=>CloseLcd();
 void CloseLcd(){lcdWindow?.Close();}
 void ExportCustomLcd(object sender,RoutedEventArgs e){
  var (w,h)=LcdImageSize.SelectedIndex switch{1=>(480,480),2=>(128,480),_=>(400,400)};
  var dialog=new Microsoft.Win32.SaveFileDialog{Filter="JPEG image|*.jpg",FileName=$"BDM-LCD-{w}x{h}.jpg",DefaultExt=".jpg",AddExtension=true};
  if(dialog.ShowDialog()!=true)return;
  try{
   using var result=new D.Bitmap(w,h);using var graphics=D.Graphics.FromImage(result);graphics.Clear(D.Color.Black);
   if(LcdMode.SelectedIndex==2){
    var file=ValidateLcdImage(lcdMediaPath??throw new InvalidOperationException("Choose an image."));
    using var source=D.Image.FromFile(file);
    if(source.Width<1||source.Height<1||source.Width>4096||source.Height>4096)throw new InvalidOperationException("Image exceeds 4096 pixels per side.");
    float factor=LcdFit.IsChecked==true?Math.Min((float)w/source.Width,(float)h/source.Height):Math.Max((float)w/source.Width,(float)h/source.Height);
    graphics.DrawImage(source,(w-source.Width*factor)/2,(h-source.Height*factor)/2,source.Width*factor,source.Height*factor);
   }else if(LcdMode.SelectedIndex!=0)throw new InvalidOperationException("Choose black or image/GIF to export a still.");
   result.Save(dialog.FileName,DI.ImageFormat.Jpeg);VendorLcdStatus.Text="JPEG exported · import in vendor LCD software.";
  }catch(Exception ex){VendorLcdStatus.Text=ex.Message;}
 }
}
internal sealed class LcdGif:IDisposable {
 readonly D.Image image;
 readonly MemoryStream data;
 readonly DI.FrameDimension dimension=DI.FrameDimension.Time;
 readonly int count;
 readonly int[] delays;
 readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
 int index;
 internal LcdGif(string file){
  data=new MemoryStream(File.ReadAllBytes(file),false);
  try{
   image=D.Image.FromStream(data,false,true);
   if(image.Width<1||image.Height<1||image.Width>2048||image.Height>2048)throw new InvalidOperationException("GIF exceeds 2048 pixels per side.");
   count=image.GetFrameCount(dimension);if(count<1||count>1000)throw new InvalidOperationException("GIF frame count unsupported.");
   delays=Enumerable.Repeat(100,count).ToArray();
   if(image.PropertyIdList.Contains(0x5100)&&image.GetPropertyItem(0x5100)?.Value is byte[] values)
    for(int i=0;i<count&&i*4+4<=values.Length;i++){long ms=(long)BitConverter.ToUInt32(values,i*4)*10;delays[i]=(int)Math.Clamp(ms,20,60000);}
  }catch{image?.Dispose();data.Dispose();throw;}
 }
 internal bool Advance(){if(clock.ElapsedMilliseconds<delays[index])return false;index=(index+1)%count;clock.Restart();return true;}
 internal BitmapSource Frame(){
  image.SelectActiveFrame(dimension,index);
  // GDI+ composites the animated GIF into a full frame before passing it to WPF.
  using var bitmap=new D.Bitmap(image.Width,image.Height,DI.PixelFormat.Format32bppPArgb);
  using(var g=D.Graphics.FromImage(bitmap)){g.Clear(D.Color.Transparent);g.DrawImage(image,0,0,image.Width,image.Height);}
  var data=bitmap.LockBits(new D.Rectangle(0,0,bitmap.Width,bitmap.Height),DI.ImageLockMode.ReadOnly,DI.PixelFormat.Format32bppPArgb);
  try{if(data.Stride<=0)throw new InvalidOperationException("Unsupported GIF frame layout.");var frame=BitmapSource.Create(bitmap.Width,bitmap.Height,96,96,PixelFormats.Pbgra32,null,data.Scan0,data.Stride*bitmap.Height,data.Stride);frame.Freeze();return frame;}finally{bitmap.UnlockBits(data);}
 }
 public void Dispose(){image.Dispose();data.Dispose();}
}
