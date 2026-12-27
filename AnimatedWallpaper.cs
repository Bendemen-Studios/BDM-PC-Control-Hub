using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
namespace Bdm;
public partial class MainWindow {
 Window? wallpaperWindow;
 DispatcherTimer? wallpaperTimer;
 string? wallpaperVideo;
 MediaElement? wallpaperMedia;
 bool wallpaperPaused;
 IntPtr wallpaperParent;
 // Desktop attachment is an Explorer compatibility technique, not a public wallpaper API.
 delegate bool DesktopEnum(IntPtr hwnd,IntPtr data);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern IntPtr FindWindowW(string cls,string? title);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern IntPtr FindWindowExW(IntPtr parent,IntPtr after,string cls,string? title);
 [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] static extern bool EnumWindows(DesktopEnum callback,IntPtr data);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SendMessageTimeoutW(IntPtr hwnd,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetParent(IntPtr child,IntPtr parent);
 [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll",SetLastError=true,EntryPoint="GetWindowLongPtrW")] static extern IntPtr WallpaperGetStyle(IntPtr hwnd,int index);
 [DllImport("user32.dll",SetLastError=true,EntryPoint="SetWindowLongPtrW")] static extern IntPtr WallpaperSetStyle(IntPtr hwnd,int index,IntPtr style);
 [StructLayout(LayoutKind.Sequential)] struct WallpaperRect{public int Left,Top,Right,Bottom;}
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out WallpaperRect rect);
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out WallpaperRect rect);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int GetClassNameW(IntPtr hwnd,System.Text.StringBuilder cls,int length);
 static string WindowClass(IntPtr hwnd){var b=new System.Text.StringBuilder(128);GetClassNameW(hwnd,b,b.Capacity);return b.ToString();}
 static IntPtr FindWallpaperParent(){
  var prog=FindWindowW("Progman",null);if(prog==IntPtr.Zero)return IntPtr.Zero;
  // Request Explorer's wallpaper worker; do not hide or modify any Explorer window.
  SendMessageTimeoutW(prog,0x052c,IntPtr.Zero,IntPtr.Zero,2,1000,out _);
  GetWindowThreadProcessId(prog,out uint explorerPid);if(explorerPid==0)return IntPtr.Zero;
  IntPtr behind=IntPtr.Zero;
  EnumWindows((hwnd,_)=>{
   if(FindWindowExW(hwnd,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero){
    var candidate=FindWindowExW(IntPtr.Zero,hwnd,"WorkerW",null);
    if(candidate!=IntPtr.Zero&&GetWindowThreadProcessId(candidate,out uint candidatePid)!=0&&candidatePid==explorerPid&&FindWindowExW(candidate,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero){behind=candidate;return false;}
   }return true;
  },IntPtr.Zero);
  return behind;
 }
 void ChooseWallpaperVideo(object sender,RoutedEventArgs e){
  var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Video (*.mp4;*.wmv;*.m4v)|*.mp4;*.wmv;*.m4v",CheckFileExists=true,Multiselect=false};
  if(dialog.ShowDialog()!=true)return;
  try{var file=new FileInfo(dialog.FileName);if(!file.Exists||file.Length==0||!new[]{".mp4",".wmv",".m4v"}.Contains(file.Extension.ToLowerInvariant())||file.FullName.StartsWith(@"\\",StringComparison.Ordinal)||!new DriveInfo(Path.GetPathRoot(file.FullName)!).DriveType.Equals(DriveType.Fixed))throw new InvalidOperationException("Select a local video on a fixed drive.");
   wallpaperVideo=file.FullName;WallpaperFileLabel.Text=file.Name;WallpaperMode.SelectedIndex=1;WallpaperStatus.Text="Video selected · silent.";
  }catch(Exception ex){WallpaperStatus.Text=ex.Message;}
 }
 void StartWallpaper(object sender,RoutedEventArgs e){
  StopWallpaperCore();
  try{
   var screen=Forms.Screen.PrimaryScreen??throw new InvalidOperationException("Primary display unavailable.");
   var parent=FindWallpaperParent();
   if(parent==IntPtr.Zero||!GetClientRect(parent,out var area)||area.Right-area.Left<screen.Bounds.Width||area.Bottom-area.Top<screen.Bounds.Height||!GetWindowRect(parent,out var origin))throw new InvalidOperationException("Explorer wallpaper layer unavailable on this Windows build. No overlay started.");
   var window=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,Background=Brushes.Black,WindowStartupLocation=WindowStartupLocation.Manual,Width=1,Height=1,Left=-10000,Top=-10000,Focusable=false,IsHitTestVisible=false,Opacity=0};
   wallpaperWindow=window;wallpaperParent=parent;
   if(WallpaperMode.SelectedIndex==1){
    if(wallpaperVideo is not { } video||!File.Exists(video))throw new InvalidOperationException("Choose a local video.");
    var media=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,Stretch=Stretch.UniformToFill,IsMuted=true,Volume=0,Source=new Uri(video,UriKind.Absolute)};
    wallpaperMedia=media;media.MediaEnded+=(_,_)=>{media.Position=TimeSpan.Zero;if(!wallpaperPaused)media.Play();};media.MediaFailed+=(_,args)=>{WallpaperStatus.Text="Video unavailable: "+args.ErrorException.Message;StopWallpaperCore();};window.Content=media;
   }else window.Content=new SakuraDesktop();
   window.Closed+=(_,_)=>{if(wallpaperWindow==window){wallpaperWindow=null;wallpaperTimer?.Stop();wallpaperTimer=null;wallpaperMedia?.Close();wallpaperMedia=null;}};
   window.Show();IntPtr hwnd=new WindowInteropHelper(window).Handle;
   // WS_CHILD, no popup; never reparent or hide Explorer's own windows.
   long style=WallpaperGetStyle(hwnd,-16).ToInt64();WallpaperSetStyle(hwnd,-16,new IntPtr((style&~0x80000000L)|0x40000000L));
   long ex=WallpaperGetStyle(hwnd,-20).ToInt64();WallpaperSetStyle(hwnd,-20,new IntPtr(ex|0x08000000|0x00000080));
   SetParent(hwnd,parent);
   if(GetParent(hwnd)!=parent||!SetWindowPos(hwnd,IntPtr.Zero,screen.Bounds.X-origin.Left,screen.Bounds.Y-origin.Top,screen.Bounds.Width,screen.Bounds.Height,0x0010|0x0020|0x0004))throw new InvalidOperationException("Could not attach safely behind desktop icons.");
   window.Opacity=1;wallpaperPaused=false;wallpaperMedia?.Play();wallpaperTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
   int ticks=0;
   wallpaperTimer.Tick+=(_,_)=>{
    if(++ticks%6!=0){if(!wallpaperPaused&&window.Content is SakuraDesktop frame)frame.InvalidateVisual();return;}
    if(!IsWindow(parent)||GetParent(hwnd)!=parent||Forms.Screen.PrimaryScreen?.Bounds!=screen.Bounds){StopWallpaperCore();WallpaperStatus.Text="Desktop changed. Start again.";return;}
    bool pause=false;var fg=GetForegroundWindow();
    if(WallpaperPause.IsChecked==true&&fg!=IntPtr.Zero&&fg!=hwnd&&WindowClass(fg) is not ("Progman" or "WorkerW" or "Shell_TrayWnd")&&GetWindowRect(fg,out var r))
     pause=r.Left<=screen.Bounds.Left&&r.Top<=screen.Bounds.Top+8&&r.Right>=screen.Bounds.Right&&r.Bottom>=screen.Bounds.Bottom-64;
    if(pause!=wallpaperPaused){wallpaperPaused=pause;if(pause)wallpaperMedia?.Pause();else wallpaperMedia?.Play();}
    if(!pause&&window.Content is SakuraDesktop sakura)sakura.InvalidateVisual();
   };wallpaperTimer.Start();WallpaperStatus.Text="Wallpaper running · silent.";
  }catch(Exception ex){StopWallpaperCore();WallpaperStatus.Text=ex.Message;}
 }
 void StopWallpaper(object sender,RoutedEventArgs e){StopWallpaperCore();WallpaperStatus.Text="Wallpaper stopped.";}
 void StopWallpaperCore(){wallpaperTimer?.Stop();wallpaperTimer=null;try{wallpaperMedia?.Close();}catch{}wallpaperMedia=null;var window=wallpaperWindow;wallpaperWindow=null;try{window?.Close();}catch{}wallpaperParent=IntPtr.Zero;}
}
internal sealed class SakuraDesktop : FrameworkElement {
 readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
 protected override void OnRender(DrawingContext dc){
  base.OnRender(dc);double w=ActualWidth,h=ActualHeight;if(w<=0||h<=0)return;dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,w,h));double t=clock.Elapsed.TotalSeconds;
  var branch=new Pen(new SolidColorBrush(Color.FromRgb(155,155,155)),Math.Max(1,w/650));
  PathGeometry MakeBranch(Point start,Point a,Point b,Point c){var figure=new PathFigure{StartPoint=start};figure.Segments.Add(new BezierSegment(a,b,c,true));return new PathGeometry(new[]{figure});}
  dc.DrawGeometry(null,branch,MakeBranch(new Point(w,0),new Point(w*.75,h*.08),new Point(w*.95,h*.25),new Point(w*.68,h*.38)));
  dc.DrawGeometry(null,branch,MakeBranch(new Point(0,h),new Point(w*.26,h*.85),new Point(w*.06,h*.65),new Point(w*.35,h*.55)));
  for(int i=0;i<64;i++){
   double x=((i*.61803398875+t*(.012+(i%7)*.001)+.035*Math.Sin(t*.4+i))%1+1)%1*w;
   double y=((i*.371+t*(.024+(i%5)*.003))%1)*h;
   double r=2+(i%5)*.8;dc.PushTransform(new RotateTransform((i*37+t*12)%360,x,y));dc.DrawEllipse(i%3==0?Brushes.Gray:Brushes.White,null,new Point(x,y),r,r*2.15);dc.Pop();
  }
 }
}
