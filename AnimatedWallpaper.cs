using System.IO;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
namespace Bdm;
public partial class MainWindow {
 HwndSource? wallpaperWindow;
 DispatcherTimer? wallpaperTimer;
 string? wallpaperVideo,wallpaperPreferredDisplay;
 bool wallpaperRefreshing;
 MediaElement? wallpaperMedia;
 bool wallpaperPaused;
 IntPtr wallpaperParent;
 record WallpaperSettings(int Mode,string? Video,string? Display,bool Pause,bool AutoStart,int Speed,int Density,bool Fit);
 string WallpaperSettingsPath=>Path.Combine(Path.GetDirectoryName(settings)!,"wallpaper.json");
 sealed record WallpaperScreen(string Id,string Label){public override string ToString()=>Label;}
 void RefreshWallpaperDisplays(object? sender=null,RoutedEventArgs? e=null){
  wallpaperRefreshing=true;
  try{
   var screens=Forms.Screen.AllScreens.Select(s=>new WallpaperScreen(s.DeviceName,$"{s.DeviceName} · {s.Bounds.Width} × {s.Bounds.Height}"+(s.Primary?" · Primary":""))).ToArray();
   WallpaperDisplay.ItemsSource=screens;
   wallpaperPreferredDisplay??=screens.FirstOrDefault(x=>x.Id==Forms.Screen.PrimaryScreen?.DeviceName)?.Id;
   WallpaperDisplay.SelectedItem=screens.FirstOrDefault(x=>x.Id==wallpaperPreferredDisplay);
  }finally{wallpaperRefreshing=false;}
 }
 static string ValidateWallpaperVideo(string path){
  var f=new FileInfo(path);
  if(!f.Exists||f.Length==0||!new[]{".mp4",".wmv",".m4v"}.Contains(f.Extension.ToLowerInvariant())||f.FullName.StartsWith(@"\\",StringComparison.Ordinal)||new DriveInfo(Path.GetPathRoot(f.FullName)!).DriveType!=DriveType.Fixed)throw new InvalidOperationException("Select a local video on a fixed drive.");
  for(FileSystemInfo? item=f;item!=null;item=item is FileInfo fi?fi.Directory:((DirectoryInfo)item).Parent)
   if((item.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Linked video paths are not supported.");
  return f.FullName;
 }
 void InitializeWallpaper(){
  RefreshWallpaperDisplays();
  try{
   if(File.Exists(WallpaperSettingsPath)&&JsonSerializer.Deserialize<WallpaperSettings>(File.ReadAllText(WallpaperSettingsPath)) is { } saved){
    WallpaperMode.SelectedIndex=Math.Clamp(saved.Mode,0,1);WallpaperPause.IsChecked=saved.Pause;WallpaperAuto.IsChecked=saved.AutoStart;
    WallpaperSpeed.Value=Math.Clamp(saved.Speed,10,200);WallpaperDensity.Value=Math.Clamp(saved.Density,20,180);WallpaperFit.IsChecked=saved.Fit;
    if(saved.Video!=null){wallpaperVideo=saved.Video;WallpaperFileLabel.Text=Path.GetFileName(saved.Video);}
    if(saved.Display!=null){wallpaperPreferredDisplay=saved.Display;RefreshWallpaperDisplays();}
    if(saved.AutoStart&&!Environment.GetCommandLineArgs().Contains("--recovery-attempt"))Loaded+=AutoWallpaperLoaded;
   }
  }catch(Exception ex){WallpaperStatus.Text="Profile unavailable: "+ex.Message;}
  foreach(var control in new FrameworkElement[]{WallpaperMode,WallpaperSpeed,WallpaperDensity,WallpaperFit,WallpaperAuto,WallpaperPause})Watch(control,()=>{if(CanSavePreferences)SaveWallpaperSettings(this,new RoutedEventArgs());});
  WallpaperDisplay.SelectionChanged+=(_,_)=>{if(!CanSavePreferences||wallpaperRefreshing)return;wallpaperPreferredDisplay=(WallpaperDisplay.SelectedItem as WallpaperScreen)?.Id;SaveWallpaperSettings(this,new RoutedEventArgs());};
  // Supports newly enabled auto-start even if the existing file did not request it.
  if(Environment.GetCommandLineArgs().Contains("--startup")){Loaded-=AutoWallpaperLoaded;Loaded+=AutoWallpaperLoaded;}
 }
 async void AutoWallpaperLoaded(object sender,RoutedEventArgs e){Loaded-=AutoWallpaperLoaded;await Task.Delay(3000);if(!hardwareClosed&&!lifecycleClosing&&WallpaperAuto.IsChecked==true&&wallpaperWindow==null)StartWallpaperCore();}
 void SaveWallpaperSettings(object sender,RoutedEventArgs e){try{PersistWallpaperSettings();WallpaperStatus.Text="Profile saved.";}catch(Exception ex){WallpaperStatus.Text=ex.Message;}}
 void PersistWallpaperSettings(){
  var screen=WallpaperDisplay.SelectedItem as WallpaperScreen;
  var opts=new WallpaperSettings(WallpaperMode.SelectedIndex,wallpaperVideo,wallpaperPreferredDisplay,WallpaperPause.IsChecked==true,WallpaperAuto.IsChecked==true,(int)WallpaperSpeed.Value,(int)WallpaperDensity.Value,WallpaperFit.IsChecked==true);
  SettingsFile.Write(WallpaperSettingsPath,opts);
 }
 // Desktop attachment is an Explorer compatibility technique, not a public wallpaper API.
 delegate bool DesktopEnum(IntPtr hwnd,IntPtr data);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern IntPtr FindWindowW(string cls,string? title);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern IntPtr FindWindowExW(IntPtr parent,IntPtr after,string cls,string? title);
 [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] static extern bool EnumWindows(DesktopEnum callback,IntPtr data);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SendMessageTimeoutW(IntPtr hwnd,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [StructLayout(LayoutKind.Sequential)] struct WallpaperRect{public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)] struct WallpaperPoint{public int X,Y;}
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out WallpaperRect rect);
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out WallpaperRect rect);
 [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hwnd,ref WallpaperPoint point);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int GetClassNameW(IntPtr hwnd,System.Text.StringBuilder cls,int length);
 static string WindowClass(IntPtr hwnd){var b=new System.Text.StringBuilder(128);GetClassNameW(hwnd,b,b.Capacity);return b.ToString();}
 record DesktopLayer(IntPtr Parent,IntPtr Icons,uint Explorer);
 static bool SameExplorer(IntPtr hwnd,uint pid)=>hwnd!=IntPtr.Zero&&IsWindow(hwnd)&&GetWindowThreadProcessId(hwnd,out uint owner)!=0&&owner==pid;
 static DesktopLayer? FindWallpaperParent(){
  var prog=FindWindowW("Progman",null);if(prog==IntPtr.Zero||GetWindowThreadProcessId(prog,out uint explorerPid)==0)return null;
  // Explorer's private wallpaper-layer request, old and new parameter variants.
  SendMessageTimeoutW(prog,0x052c,new IntPtr(0xD),IntPtr.Zero,2,1000,out _);
  SendMessageTimeoutW(prog,0x052c,new IntPtr(0xD),new IntPtr(1),2,1000,out _);
  SendMessageTimeoutW(prog,0x052c,IntPtr.Zero,IntPtr.Zero,2,1000,out _);
  // Raised desktop (Windows 11): icons and wallpaper are sibling children of Progman.
  var icons=FindWindowExW(prog,IntPtr.Zero,"SHELLDLL_DefView",null);
  var worker=FindWindowExW(prog,IntPtr.Zero,"WorkerW",null);
  if(SameExplorer(icons,explorerPid)&&SameExplorer(worker,explorerPid)&&GetParent(icons)==prog&&GetParent(worker)==prog)
   return new DesktopLayer(prog,icons,explorerPid);
  // Legacy desktop: an empty, top-level WorkerW behind the top-level icon host.
  DesktopLayer? behind=null;
  EnumWindows((hwnd,_)=>{
   var iconHost=FindWindowExW(hwnd,IntPtr.Zero,"SHELLDLL_DefView",null);
   if(SameExplorer(hwnd,explorerPid)&&SameExplorer(iconHost,explorerPid)){
    var candidate=FindWindowExW(IntPtr.Zero,hwnd,"WorkerW",null);
    if(SameExplorer(candidate,explorerPid)&&FindWindowExW(candidate,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero){behind=new DesktopLayer(candidate,IntPtr.Zero,explorerPid);return false;}
   }return true;
  },IntPtr.Zero);
  return behind;
 }
 static bool PlaceWallpaper(IntPtr hwnd,DesktopLayer layer,System.Drawing.Rectangle bounds){
  if(!SameExplorer(layer.Parent,layer.Explorer)||GetParent(hwnd)!=layer.Parent||
     (layer.Icons!=IntPtr.Zero&&(!SameExplorer(layer.Icons,layer.Explorer)||GetParent(layer.Icons)!=layer.Parent)))return false;
  var position=new WallpaperPoint{X=bounds.Left,Y=bounds.Top};
  if(!ScreenToClient(layer.Parent,ref position)||!GetClientRect(layer.Parent,out var rect)||
     position.X<rect.Left||position.Y<rect.Top||(long)position.X+bounds.Width>rect.Right||(long)position.Y+bounds.Height>rect.Bottom)return false;
  return SetWindowPos(hwnd,layer.Icons,position.X,position.Y,bounds.Width,bounds.Height,0x0010|0x0040);
 }
 void ChooseWallpaperVideo(object sender,RoutedEventArgs e){
  var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Video (*.mp4;*.wmv;*.m4v)|*.mp4;*.wmv;*.m4v",CheckFileExists=true,Multiselect=false};
  if(dialog.ShowDialog()!=true)return;
  try{
   wallpaperVideo=ValidateWallpaperVideo(dialog.FileName);WallpaperFileLabel.Text=Path.GetFileName(wallpaperVideo);WallpaperMode.SelectedIndex=1;PersistWallpaperSettings();WallpaperStatus.Text="Video selected · silent. Profile saved.";
  }catch(Exception ex){WallpaperStatus.Text=ex.Message;}
 }
 void StartWallpaper(object sender,RoutedEventArgs e)=>StartWallpaperCore();
 void StartWallpaperCore(){
  StopWallpaperCore();
  try{
   var selected=WallpaperDisplay.SelectedItem as WallpaperScreen??throw new InvalidOperationException("Choose a display.");
   var screen=Forms.Screen.AllScreens.FirstOrDefault(x=>x.DeviceName==selected.Id)??throw new InvalidOperationException("Selected display unavailable.");
   var layer=FindWallpaperParent()??throw new InvalidOperationException("Explorer wallpaper layer unavailable. No overlay started.");
   // Create a genuine child HWND from the start. Avoid reparenting a layered
   // WPF Window (which can become invisible on current Explorer/DWM).
   var parameters=new HwndSourceParameters("BDM silent wallpaper",screen.Bounds.Width,screen.Bounds.Height){
    ParentWindow=layer.Parent,WindowStyle=0x40000000|0x02000000|0x04000000,
    ExtendedWindowStyle=0x08000000|0x00000080|0x00000020
   };
   var window=new HwndSource(parameters);
   wallpaperWindow=window;wallpaperParent=layer.Parent;
   FrameworkElement content;
   if(WallpaperMode.SelectedIndex==1){
    var video=ValidateWallpaperVideo(wallpaperVideo??throw new InvalidOperationException("Choose a local video."));
    var media=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,Stretch=WallpaperFit.IsChecked==true?Stretch.Uniform:Stretch.UniformToFill,IsMuted=true,Volume=0,Source=new Uri(video,UriKind.Absolute),IsHitTestVisible=false};
    wallpaperMedia=media;media.MediaEnded+=(_,_)=>{media.Position=TimeSpan.Zero;if(!wallpaperPaused)media.Play();};
    media.MediaFailed+=(_,args)=>{if(wallpaperWindow==window){StopWallpaperCore();WallpaperStatus.Text="Video unavailable: "+args.ErrorException.Message;}};
    content=media;
   }else content=new SakuraDesktop{IsHitTestVisible=false};
   var root=new Grid{Background=Brushes.Black,ClipToBounds=true,IsHitTestVisible=false};root.Children.Add(content);window.RootVisual=root;
   IntPtr hwnd=window.Handle;
   if(!PlaceWallpaper(hwnd,layer,screen.Bounds))throw new InvalidOperationException("Could not attach safely behind desktop icons. No overlay started.");
   wallpaperPaused=false;wallpaperMedia?.Play();wallpaperTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
   int ticks=0;
   wallpaperTimer.Tick+=(_,_)=>{
    if(++ticks%6!=0){if(!wallpaperPaused&&content is SakuraDesktop frame)frame.Advance((int)WallpaperSpeed.Value,(int)WallpaperDensity.Value);return;}
    if(!IsWindow(hwnd)||!Forms.Screen.AllScreens.Any(x=>x.DeviceName==screen.DeviceName&&x.Bounds==screen.Bounds)||!PlaceWallpaper(hwnd,layer,screen.Bounds)){StopWallpaperCore();WallpaperStatus.Text="Explorer or display changed; wallpaper stopped safely. Start again.";return;}
    bool pause=false;var fg=GetForegroundWindow();
    if(WallpaperPause.IsChecked==true&&fg!=IntPtr.Zero&&fg!=hwnd&&WindowClass(fg) is not ("Progman" or "WorkerW" or "Shell_TrayWnd")&&GetWindowRect(fg,out var r))
     pause=r.Left<=screen.Bounds.Left&&r.Top<=screen.Bounds.Top+8&&r.Right>=screen.Bounds.Right&&r.Bottom>=screen.Bounds.Bottom-64;
    if(pause!=wallpaperPaused){wallpaperPaused=pause;if(pause)wallpaperMedia?.Pause();else wallpaperMedia?.Play();}
    if(!pause&&content is SakuraDesktop sakura)sakura.Advance((int)WallpaperSpeed.Value,(int)WallpaperDensity.Value);
   };wallpaperTimer.Start();PersistWallpaperSettings();WallpaperStatus.Text="Wallpaper attached · silent. "+(layer.Icons!=IntPtr.Zero?"Modern Explorer layout.":"Legacy Explorer layout.");
  }catch(Exception ex){StopWallpaperCore();WallpaperStatus.Text=ex.Message;}
 }
 void StopWallpaper(object sender,RoutedEventArgs e){StopWallpaperCore();WallpaperStatus.Text="Wallpaper stopped.";}
 void StopWallpaperCore(){wallpaperTimer?.Stop();wallpaperTimer=null;try{wallpaperMedia?.Close();}catch{}wallpaperMedia=null;var window=wallpaperWindow;wallpaperWindow=null;try{window?.Dispose();}catch{}wallpaperParent=IntPtr.Zero;}
}
internal sealed class SakuraDesktop : FrameworkElement {
 double t;
 int density=100;
 internal void Advance(int speed,int count){t+=0.033*Math.Clamp(speed,10,200)/100.0;density=Math.Clamp(count,20,180);InvalidateVisual();}
 static readonly Brush[] petals={Brushes.White,Brushes.LightGray,Brushes.Gray,Brushes.White,new SolidColorBrush(Color.FromRgb(212,175,55))};
 static double Unit(int index,int salt){uint n=unchecked((uint)(index*374761393+salt*668265263));n=(n^(n>>13))*1274126177u;return (n^(n>>16))/(double)uint.MaxValue;}

 protected override void OnRender(DrawingContext dc){
  base.OnRender(dc);double w=ActualWidth,h=ActualHeight;if(w<=0||h<=0)return;dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,w,h));
  var branch=new Pen(new SolidColorBrush(Color.FromRgb(155,155,155)),Math.Max(1,w/650));
  PathGeometry MakeBranch(Point start,Point a,Point b,Point c){var figure=new PathFigure{StartPoint=start};figure.Segments.Add(new BezierSegment(a,b,c,true));return new PathGeometry(new[]{figure});}
  dc.DrawGeometry(null,branch,MakeBranch(new Point(w,0),new Point(w*.75,h*.08),new Point(w*.95,h*.25),new Point(w*.68,h*.38)));
  dc.DrawGeometry(null,branch,MakeBranch(new Point(0,h),new Point(w*.26,h*.85),new Point(w*.06,h*.65),new Point(w*.35,h*.55)));
  // Two drifting vortex fields, with a quiet central region for desktop icons.
  for(int i=0;i<density;i++){
   double phase=Unit(i,1)*2*Math.PI+t*(.15+.12*Unit(i,2))*(i%2==0?1:-1);
   double orbit=.04+.37*Unit(i,3);
   double x=w*(.5+orbit*Math.Cos(phase)+.10*Math.Sin(t*.1+i));
   double y=h*(.5+orbit*Math.Sin(phase)+.09*Math.Cos(t*.11+i));
   double size=(3+8*Unit(i,4))*Math.Clamp(h/1080,.65,2.0);
   var leaf=new StreamGeometry();using(var ctx=leaf.Open()){
    ctx.BeginFigure(new Point(0,-size),true,true);
    ctx.BezierTo(new Point(size*.95,-size*.45),new Point(size*.65,size*.65),new Point(0,size),true,false);
    ctx.BezierTo(new Point(-size*.65,size*.65),new Point(-size*.95,-size*.45),new Point(0,-size),true,false);
   }leaf.Freeze();
   dc.PushTransform(new TranslateTransform(x,y));dc.PushTransform(new RotateTransform((phase*180/Math.PI)+i*29));dc.DrawGeometry(petals[i%3],null,leaf);dc.Pop();dc.Pop();
  }
 }
}
