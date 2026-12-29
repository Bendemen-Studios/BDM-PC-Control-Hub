using System.IO;
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace Bdm;
public partial class MainWindow
{
    sealed record ControllerChoice(int Index,int Instance,string Name){public override string ToString()=>Name+" · "+Instance;}
    sealed record ControllerProfile(int Deadzone,bool SwapFaces);
    IntPtr physicalController;
    bool controllerInitialized;
    IControllerOutput? virtualController;
    DispatcherTimer? controllerTimer;
    int controllerTicks;
    ControllerHidHide? controllerHidHide;
    string HidHideJournal=>Path.Combine(Path.GetDirectoryName(settings)!,"controller-hidhide-session.json");
    void InitializeControllerHidHide()
    {
        bool installed=ControllerHidHide.FindCli()!=null;
        ControllerHidePhysical.IsChecked=installed;
        ControllerHideStatus.Text=File.Exists(HidHideJournal)?"HidHide · recovery pending":installed?"HidHide detected · auto-hide selected":"HidHide not installed · optional";
    }
    void DetectHidHide(object sender,RoutedEventArgs e)
    {
        try{var h=new ControllerHidHide(HidHideJournal);ControllerHideStatus.Text=h.Pending?"HidHide · recovery pending":h.Status();}
        catch(Exception ex){ControllerHideStatus.Text=ex.Message;}
    }
    void RecoverHidHide(object sender,RoutedEventArgs e)
    {
        if(virtualController!=null){ControllerHideStatus.Text="Stop emulation first.";return;}
        try{new ControllerHidHide(HidHideJournal).Restore();ControllerHideStatus.Text="BDM hide session restored. Reconnect if needed.";}
        catch(Exception ex){ControllerHideStatus.Text="Restore failed · "+ex.Message;}
    }

    Dictionary<string,ControllerProfile> controllerProfiles=new(StringComparer.OrdinalIgnoreCase);
    ControllerProfile? manualControllerProfile;
    string? activeControllerProfile;
    string ControllerProfilePath=>Path.Combine(Path.GetDirectoryName(settings)!,"controller-profiles.json");
    void ScanControllers(object sender,RoutedEventArgs e)
    {
        if(physicalController!=IntPtr.Zero){ControllerStatus.Text="Disconnect the selected controller first.";return;}
        try
        {
            if(!controllerInitialized){ControllerNative.Init();controllerInitialized=true;LoadControllerProfiles();}
            ControllerNative.SDL_GameControllerUpdate();
            var list=new List<ControllerChoice>();
            int count=ControllerNative.SDL_NumJoysticks();
            if(count<0)throw new InvalidOperationException(ControllerNative.Error());
            for(int i=0;i<count;i++)if(ControllerNative.SDL_IsGameController(i)!=0)
            {
                int id=ControllerNative.SDL_JoystickGetDeviceInstanceID(i);
                if(id>=0)list.Add(new(i,id,ControllerNative.Name(i)));
            }
            ControllerList.ItemsSource=list;
            ControllerList.SelectedIndex=list.Count>0?0:-1;
            ControllerStatus.Text=list.Count==0?"No mapped controllers found. Check USB / Bluetooth.":list.Count+" mapped controller(s)";
        }
        catch(Exception ex){ControllerStatus.Text="Controller runtime: "+ex.Message;}
    }
    void ConnectController(object sender,RoutedEventArgs e)
    {
        if(physicalController!=IntPtr.Zero||ControllerList.SelectedItem is not ControllerChoice choice)return;
        try
        {
            if(ControllerNative.SDL_JoystickGetDeviceInstanceID(choice.Index)!=choice.Instance)throw new InvalidOperationException("Controller list changed. Scan again.");
            physicalController=ControllerNative.SDL_GameControllerOpen(choice.Index);
            if(physicalController==IntPtr.Zero||ControllerNative.Instance(physicalController)!=choice.Instance)throw new InvalidOperationException("Connection changed. Scan again.");
            ControllerTimerStart();ControllerStatus.Text="Connected · "+choice.Name;
        }
        catch(Exception ex){CloseControllerSession();ControllerStatus.Text=ex.Message;}
    }
    void ControllerTimerStart()
    {
        controllerTimer??=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(16)};
        controllerTimer.Tick-=PollController;controllerTimer.Tick+=PollController;controllerTicks=0;controllerTimer.Start();
    }
    void PollController(object? sender,EventArgs e)
    {
        if(physicalController==IntPtr.Zero)return;
        try
        {
            ControllerNative.SDL_GameControllerUpdate();
            if(ControllerNative.SDL_GameControllerGetAttached(physicalController)==0){CloseControllerSession();ControllerStatus.Text="Disconnected";return;}
            var raw=ControllerNative.Read(physicalController);
            var frame=raw.WithProfile((int)ControllerDeadzone.Value,ControllerSwap.IsChecked==true);
            virtualController?.Update(frame);
            if(++controllerTicks%6==0)
            {
                ControllerInput.Text=$"L {frame.LX}, {frame.LY}   R {frame.RX}, {frame.RY}   LT {frame.LT}   RT {frame.RT}\nButtons: {string.Join(" · ",new[]{"A / Cross","B / Circle","X / Square","Y / Triangle","Back","Guide","Start","L3","R3","LB","RB","Up","Down","Left","Right"}.Where((_,i)=>frame.Down(i)))}";
                ControllerBattery.Text=ControllerNative.Battery(physicalController)+" · LED "+(ControllerNative.SDL_GameControllerHasLED(physicalController)!=0?"available":"unavailable");
            }
            if(controllerTicks%60==0)RunTransientSettings(CheckControllerProfile);
        }
        catch(Exception ex){CloseControllerSession();ControllerStatus.Text="Controller stopped: "+ex.Message;}
    }
    void StartControllerEmulation(object sender,RoutedEventArgs e)
    {
        if(physicalController==IntPtr.Zero){ControllerStatus.Text="Connect a physical controller first.";return;}
        if(ControllerOutput.SelectedIndex<=0){StopEmulation();ControllerStatus.Text="Native input";return;}
        if(virtualController!=null){ControllerStatus.Text="Stop emulation before changing output.";return;}
        int target=ControllerOutput.SelectedIndex;
        int maestroTarget=ControllerOutputPolicy.MaestroTarget(target);
        bool auto=ControllerOutputPolicy.HasFallback(target);
        bool maestro=maestroTarget>0;
        bool admin=ControllerMaestro.IsAdministrator;
        bool hide=ControllerHidePhysical.IsChecked==true;
        if(maestro&&!admin&&!auto){ControllerStatus.Text="HIDMaestro needs administrator rights. Restart BDM as administrator.";return;}
        string prompt=maestro&&admin
            ?"Start experimental HIDMaestro USB/IP output? The SDK may install or update its signed USB/IP host driver."
            :"Start virtual controller? ViGEmBus must already be installed.";
        if(auto&&admin)prompt+="\nIf HIDMaestro cannot start, try the same output through ViGEmBus.";
        prompt+=hide?"\nHide only the selected physical controller using HidHide?":"\nDuplicate input may occur without HidHide.";
        if(MessageBox.Show(prompt,"Controller emulation",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        try
        {
            if(hide&&new ControllerHidHide(HidHideJournal).Pending)throw new InvalidOperationException("Recover the previous BDM hide session first.");
            string backend;
            if(maestro&&admin)
            {
                try{virtualController=new ControllerMaestro(maestroTarget);backend="HIDMaestro";}
                catch(Exception ex) when(auto)
                {
                    // Constructor failure releases the SDK session before starting the equivalent fallback.
                    try{virtualController=new ControllerVirtual(target==2);backend="ViGEmBus fallback";}
                    catch(Exception fallback){throw new InvalidOperationException("HIDMaestro: "+ex.Message+"; ViGEmBus: "+fallback.Message,fallback);}
                }
            }
            else
            {
                virtualController=new ControllerVirtual(ControllerOutputPolicy.IsPs4(target));
                backend=auto?"ViGEmBus fallback":"ViGEmBus";
            }
            if(hide)
            {
                var helper=new ControllerHidHide(HidHideJournal);
                if(helper.Pending)throw new InvalidOperationException("Recover the previous BDM hide session first.");
                controllerHidHide=helper;
                ControllerHideStatus.Text=helper.Hide(ControllerNative.PathFor(physicalController));
            }
            ControllerStatus.Text=ControllerOutputPolicy.Name(target)+" · "+backend;
        }
        catch(Exception ex){StopEmulation();ControllerStatus.Text="Virtual controller unavailable: "+ex.Message;}
    }
    void StopEmulation()
    {
        try{virtualController?.Dispose();}catch{}virtualController=null;
        if(controllerHidHide!=null)
        {
            try{controllerHidHide.Restore();ControllerHideStatus.Text="BDM hide session restored.";}
            catch(Exception ex){ControllerHideStatus.Text="Restore failed · use Recover: "+ex.Message;}
            finally{controllerHidHide=null;}
        }
    }
    void StopControllerEmulation(object sender,RoutedEventArgs e){StopEmulation();ControllerStatus.Text="Emulation stopped.";}
    void DisconnectController(object sender,RoutedEventArgs e){CloseControllerSession();ControllerStatus.Text="Disconnected";}
    void CloseControllerSession()
    {
        controllerTimer?.Stop();StopEmulation();
        if(physicalController!=IntPtr.Zero){try{ControllerNative.SDL_GameControllerClose(physicalController);}catch{}physicalController=IntPtr.Zero;}
        RestoreControllerProfile();
        if(ControllerInput!=null)ControllerInput.Text="—";
        if(ControllerBattery!=null)ControllerBattery.Text="—";
    }
    void ShutdownControllers(){CloseControllerSession();if(controllerInitialized){try{ControllerNative.Quit();}catch{}controllerInitialized=false;}}
    void ApplyControllerLed(object sender,RoutedEventArgs e)
    {
        try
        {
            if(physicalController==IntPtr.Zero||ControllerNative.SDL_GameControllerHasLED(physicalController)==0)throw new InvalidOperationException("No controllable LED.");
            string hex=ControllerHex.Text.Trim().TrimStart('#');
            if(hex.Length!=6||!uint.TryParse(hex,System.Globalization.NumberStyles.HexNumber,null,out uint color))throw new FormatException("Use RRGGBB.");
            if(ControllerNative.SDL_GameControllerSetLED(physicalController,(byte)(color>>16),(byte)(color>>8),(byte)color)!=0)throw new InvalidOperationException(ControllerNative.Error());
            ControllerStatus.Text="LED requested · #"+hex.ToUpperInvariant();
        }
        catch(Exception ex){ControllerStatus.Text=ex.Message;}
    }
    void TestControllerRumble(object sender,RoutedEventArgs e)
    {
        try{
            if(physicalController==IntPtr.Zero||ControllerNative.SDL_GameControllerHasRumble(physicalController)==0)throw new InvalidOperationException("Rumble unavailable.");
            if(ControllerNative.SDL_GameControllerRumble(physicalController,16000,16000,250)!=0)throw new InvalidOperationException(ControllerNative.Error());
            ControllerStatus.Text="Rumble test sent.";
        }catch(Exception ex){ControllerStatus.Text=ex.Message;}
    }
    ControllerProfile CurrentControllerProfile()=>new((int)ControllerDeadzone.Value,ControllerSwap.IsChecked==true);
    void SetControllerProfile(ControllerProfile p){using var pause=PausePreferenceWrites();ControllerDeadzone.Value=p.Deadzone;ControllerSwap.IsChecked=p.SwapFaces;}
    void RestoreControllerProfile(){if(manualControllerProfile!=null)SetControllerProfile(manualControllerProfile);manualControllerProfile=null;activeControllerProfile=null;}
    void LoadControllerProfiles()
    {
        if(!File.Exists(ControllerProfilePath))return;
        if(new FileInfo(ControllerProfilePath).Length>65536)return;
        try{var data=JsonSerializer.Deserialize<Dictionary<string,ControllerProfile>>(File.ReadAllText(ControllerProfilePath));if(data!=null)controllerProfiles=new(data.Where(x=>ValidGameName(x.Key)&&x.Value!=null&&x.Value.Deadzone is >=0 and <=50).ToDictionary(x=>x.Key,x=>x.Value),StringComparer.OrdinalIgnoreCase);}catch{}
    }
    void SaveControllerProfile(object sender,RoutedEventArgs e)
    {
        try
        {
            string name=ControllerGame.Text.Trim();if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name[..^4];
            if(!ValidGameName(name))throw new FormatException("Enter an executable name.");
            controllerProfiles[name]=CurrentControllerProfile();
            Directory.CreateDirectory(Path.GetDirectoryName(ControllerProfilePath)!);
            File.WriteAllText(ControllerProfilePath+".tmp",JsonSerializer.Serialize(controllerProfiles));
            File.Move(ControllerProfilePath+".tmp",ControllerProfilePath,true);
            ControllerStatus.Text="Profile saved · "+name;
        }catch(Exception ex){ControllerStatus.Text=ex.Message;}
    }
    void CheckControllerProfile()
    {
        if(ControllerAutoProfile.IsChecked!=true){RestoreControllerProfile();return;}
        string? match=null;
        foreach(string name in controllerProfiles.Keys.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase))
        {
            var processes=Process.GetProcessesByName(name);
            bool running=processes.Length!=0;foreach(var p in processes)p.Dispose();
            if(running){match=name;break;}
        }
        if(match==activeControllerProfile)return;
        if(match==null){RestoreControllerProfile();ControllerStatus.Text="Default controller profile";return;}
        manualControllerProfile??=CurrentControllerProfile();SetControllerProfile(controllerProfiles[match]);activeControllerProfile=match;
        ControllerStatus.Text="Profile · "+match;
    }
}
