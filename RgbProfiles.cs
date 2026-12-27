using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
namespace Bdm;
public partial class MainWindow {
 sealed record LightingProfile(string Hex,int Effect,int Brightness,int Speed,int Source=0,int Sensitivity=8);
 readonly DispatcherTimer rgbPreviewTimer=new(){Interval=TimeSpan.FromMilliseconds(50)};
 readonly System.Diagnostics.Stopwatch rgbClock=new();
 string RgbProfilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BDM PC Control Hub","lighting-profile.json");
 LightingProfile ReadLighting(){var hex=RgbHex.Text.Trim();if(!System.Text.RegularExpressions.Regex.IsMatch(hex,"^#[0-9a-fA-F]{6}$"))throw new FormatException("Use #RRGGBB.");return new(hex,Math.Clamp(RgbEffect.SelectedIndex,0,6),(int)RgbBrightness.Value,(int)RgbSpeed.Value,Math.Clamp(RgbAudioSource.SelectedIndex,0,6),(int)RgbSensitivity.Value);}
 void StartLightingPreview(object sender,RoutedEventArgs e){try{ReadLighting();rgbPreviewTimer.Stop();rgbPreviewTimer.Tick-=LightingTick;rgbPreviewTimer.Tick+=LightingTick;rgbClock.Restart();rgbPreviewTimer.Start();RgbStatus.Text="Animated preview only; no hardware writes.";}catch(Exception ex){RgbStatus.Text=ex.Message;}}
 void StopLightingPreview(object sender,RoutedEventArgs e){rgbPreviewTimer.Stop();rgbClock.Stop();RgbStatus.Text="Preview stopped. Hardware unchanged.";}
 void LightingTick(object? sender,EventArgs e){try{var p=ReadLighting();var c=(Color)ColorConverter.ConvertFromString(p.Hex);double t=rgbClock.Elapsed.TotalSeconds*p.Speed/50.0;double b=p.Brightness/100.0;for(int i=0;i<8;i++){double r=c.R,g=c.G,bl=c.B;double gain=b;if(p.Effect>=4)gain*=ReactiveLevel(p);if(p.Effect==1||p.Effect==2){double h=t+(p.Effect==2?i/8.0:0);r=127.5*(1+Math.Cos(h*2*Math.PI));g=127.5*(1+Math.Cos((h-1.0/3)*2*Math.PI));bl=127.5*(1+Math.Cos((h-2.0/3)*2*Math.PI));}else if(p.Effect==3)gain*=0.15+0.85*(1+Math.Sin(t*2*Math.PI))/2;var rgb=p.Effect==6?LightingColor.Rgb(SakuraPattern.Hex(i,8,rgbClock.Elapsed.TotalSeconds,p.Speed,p.Brightness)):p.Effect==0?LightingColor.Rgb(LightingColor.Static(p.Hex,p.Brightness)):new[]{(int)(r*gain),(int)(g*gain),(int)(bl*gain)};((System.Windows.Controls.Border)RgbPreviewZones.Children[i]).Background=new SolidColorBrush(Color.FromRgb((byte)rgb[0],(byte)rgb[1],(byte)rgb[2]));}}catch(Exception ex){rgbPreviewTimer.Stop();RgbStatus.Text=ex.Message;}}
 void SaveLightingProfile(object sender,RoutedEventArgs e){try{var p=ReadLighting();Directory.CreateDirectory(Path.GetDirectoryName(RgbProfilePath)!);File.WriteAllText(RgbProfilePath,JsonSerializer.Serialize(p));RgbStatus.Text="Preview profile saved locally. No control permission saved.";}catch(Exception ex){RgbStatus.Text=ex.Message;}}
 void LoadLightingProfile(object sender,RoutedEventArgs e){try{var p=JsonSerializer.Deserialize<LightingProfile>(File.ReadAllText(RgbProfilePath))??throw new FormatException("Invalid profile.");if(p.Sensitivity==0)p=p with {Sensitivity=8};if(p.Hex==null||!System.Text.RegularExpressions.Regex.IsMatch(p.Hex,"^#[0-9a-fA-F]{6}$")||p.Effect<0||p.Effect>6||p.Source<0||p.Source>6||p.Sensitivity<1||p.Sensitivity>20||p.Brightness<0||p.Brightness>100||p.Speed<1||p.Speed>100)throw new FormatException("Invalid profile values.");RgbHex.Text=p.Hex;RgbEffect.SelectedIndex=p.Effect;RgbBrightness.Value=p.Brightness;RgbSpeed.Value=p.Speed;RgbAudioSource.SelectedIndex=p.Source;RgbSensitivity.Value=p.Sensitivity;RgbExclusive.IsChecked=false;RgbStatus.Text="Profile loaded. Hardware unchanged.";}catch(Exception ex){RgbStatus.Text=ex.Message;}}
}
