using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.IO;
using System.Text.Json;
using System.Diagnostics;
namespace Bdm;
public partial class MainWindow {
 readonly string[] canvasNames={"Razer mouse (Chroma)","HyperX keyboard (detect only)","MSI board (detect only)","WLED (LAN)","SteelSeries (GameSense)"};
 readonly Dictionary<string,Border> canvasCards=new();
 readonly DispatcherTimer canvasTimer=new(){Interval=TimeSpan.FromMilliseconds(100)};
 readonly Stopwatch canvasClock=Stopwatch.StartNew();
 string CanvasFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BDM PC Control Hub","lighting-canvas.json");
 record CanvasPosition(string Name,double X,double Y);
 void OpenLightingCanvas(object sender,RoutedEventArgs e){EnsureCanvas();CanvasStatus.Text="Preview active. Cards are layout placeholders, not proof of connected hardware.";}
 void EnsureCanvas(){if(canvasCards.Count!=0)return;for(int i=0;i<canvasNames.Length;i++){
 var name=canvasNames[i];var card=new Border{Width=220,Height=88,CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(3),BorderBrush=Brushes.Red,Background=new SolidColorBrush(Color.FromRgb(40,40,48)),Child=new TextBlock{Text=name,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(12),VerticalAlignment=VerticalAlignment.Center}};
 Point offset=new();card.MouseLeftButtonDown+=(_,e)=>{offset=e.GetPosition(card);card.CaptureMouse();e.Handled=true;};card.MouseMove+=(_,e)=>{if(!card.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed)return;var pos=e.GetPosition(LightingCanvas);PlaceCanvas(card,pos.X-offset.X,pos.Y-offset.Y);};card.MouseLeftButtonUp+=(_,e)=>{card.ReleaseMouseCapture();e.Handled=true;};canvasCards.Add(name,card);LightingCanvas.Children.Add(card);PlaceCanvas(card,20+(i%3)*245,20+(i/3)*110);}
 canvasTimer.Tick+=(_,_)=>{if(!LightingCanvas.IsVisible)return;try{var p=ReadLighting();foreach(var pair in canvasCards){double phase=p.Effect==2?Canvas.GetLeft(pair.Value)/250.0:0;var hex=LiveColor(p.Hex,p.Effect==2?1:p.Effect,p.Brightness,p.Speed,canvasClock.Elapsed.TotalSeconds+phase,ReactiveLevel(p));pair.Value.BorderBrush=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));}}catch{}};canvasTimer.Start();Closed+=(_,_)=>canvasTimer.Stop();}
 void PlaceCanvas(Border card,double x,double y){Canvas.SetLeft(card,Math.Clamp(x,0,LightingCanvas.Width-card.Width));Canvas.SetTop(card,Math.Clamp(y,0,LightingCanvas.Height-card.Height));}
 void CanvasPalette(object sender,RoutedEventArgs e){if(sender is Button b&&b.Tag is string hex){SelectSolidColor(hex);EnsureCanvas();}}
 void ResetLightingCanvas(object sender,RoutedEventArgs e){EnsureCanvas();int i=0;foreach(var card in canvasCards.Values){PlaceCanvas(card,20+(i%3)*245,20+(i/3)*110);i++;}CanvasStatus.Text="Layout reset (not saved).";}
 void SaveLightingCanvas(object sender,RoutedEventArgs e){try{EnsureCanvas();Directory.CreateDirectory(Path.GetDirectoryName(CanvasFile)!);File.WriteAllText(CanvasFile,JsonSerializer.Serialize(canvasCards.Select(p=>new CanvasPosition(p.Key,Canvas.GetLeft(p.Value),Canvas.GetTop(p.Value)))));CanvasStatus.Text="Layout saved locally.";}catch(Exception ex){CanvasStatus.Text=ex.Message;}}
 void LoadLightingCanvas(object sender,RoutedEventArgs e){try{EnsureCanvas();var positions=JsonSerializer.Deserialize<CanvasPosition[]>(File.ReadAllText(CanvasFile))??Array.Empty<CanvasPosition>();foreach(var p in positions)if(p.Name!=null&&canvasCards.TryGetValue(p.Name,out var card)&&double.IsFinite(p.X)&&double.IsFinite(p.Y))PlaceCanvas(card,p.X,p.Y);CanvasStatus.Text="Layout loaded.";}catch(Exception ex){CanvasStatus.Text=ex.Message;}}
}
