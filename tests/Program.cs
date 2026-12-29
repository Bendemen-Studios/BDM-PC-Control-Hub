using Bdm;
using System.Text.Json;
static void Assert(bool condition,string test){if(!condition)throw new Exception(test);}
static object Release(string tag,bool draft=false,bool pre=true,bool assets=true,string? url=null)=>new {tag_name=tag,draft,prerelease=pre,body="notes",assets=assets?new[]{new{name=UpdatePolicy.Installer,browser_download_url=url??UpdatePolicy.Repository+"/download/"+tag+"/"+UpdatePolicy.Installer},new{name=UpdatePolicy.Manifest,browser_download_url=UpdatePolicy.Repository+"/download/"+tag+"/"+UpdatePolicy.Manifest}}:Array.Empty<object>()};
Assert(UpdatePolicy.ParseRelease("v1.0.0-rc.23.0").CompareTo(UpdatePolicy.ParseRelease("1.0.0-rc.22.9.1"))>0,"RC order");
Assert(UpdatePolicy.ParseRelease("1.0.0").CompareTo(UpdatePolicy.ParseRelease("1.0.0-rc.500"))>0,"stable order");
using var releases=JsonDocument.Parse(JsonSerializer.Serialize(new[]{Release("v1.0.0-rc.23.0"),Release("v1.0.0-rc.99.0",draft:true),Release("v1.0.0-rc.98.0",assets:false),Release("v1.0.0-rc.97.0",url:"https://example.com/installer.exe"),Release("v1.0.0"),Release("v1.0.1-dev.1")}));
Assert(UpdatePolicy.Select(releases.RootElement,"1.0.0-rc.22.9.1",1)?.Tag=="v1.0.0","beta selection");
Assert(UpdatePolicy.Select(releases.RootElement,"1.0.0-rc.22.9.1",0)==null,"stable rejects prerelease flag");
Assert(UpdatePolicy.Select(releases.RootElement,"1.0.0-rc.22.9.1",2)?.Tag=="v1.0.1-dev.1","development channel");
Assert(UpdatePolicy.Select(releases.RootElement,"1.1.0",2)==null,"no downgrade");
string hash=new string('A',64);
object Manifest(string version="1.0.0-rc.23.0",bool driver=false,string signature="Valid",long bytes=100,string? digest=null)=>new {Version=version,File=UpdatePolicy.Installer,SHA256=digest??hash,Bytes=bytes,Signature=signature,DriverIncluded=driver};
using var good=JsonDocument.Parse(JsonSerializer.Serialize(Manifest()));
Assert(UpdatePolicy.ReadManifest(good.RootElement,"v1.0.0-rc.23.0").Bytes==100,"manifest accepted");
foreach(var bad in new[]{Manifest(driver:true),Manifest(signature:"NotSigned"),Manifest(version:"1.0.0-rc.22.9.1"),Manifest(bytes:0),Manifest(bytes:500_000_001),Manifest(digest:"bad")}){
 using var d=JsonDocument.Parse(JsonSerializer.Serialize(bad));bool rejected=false;try{UpdatePolicy.ReadManifest(d.RootElement,"v1.0.0-rc.23.0");}catch(InvalidDataException){rejected=true;}Assert(rejected,"bad manifest rejected");
}
Console.WriteLine("Update policy tests passed");

Assert(UpdatePolicy.ParseRelease("1.0.0-rc.22.9.2").CompareTo(UpdatePolicy.ParseRelease("1.0.0-rc.22.9.1"))>0,"patch order");
Assert(RouteRules.Validate(new Dictionary<string,int>{{"Sonic.exe",1}})["sonic"]==1,"normalized exact match");
var defaults=RouteRules.Defaults();
Assert(RouteRules.ResolveChannel(defaults,"unknown",true)==0,"unknown active audio defaults to Gaming");
Assert(RouteRules.ResolveChannel(defaults,"unknown",false)==null,"unknown inactive process is untouched");
Assert(RouteRules.ResolveChannel(defaults,"Spotify",true)==5,"Music rule overrides Gaming fallback");
Assert(RouteRules.ResolveChannel(defaults,"Discord",true)==3,"Chat rule overrides Gaming fallback");
Assert(RouteRules.ResolveChannel(defaults,"retroarch",false)==1,"explicit app rule can route before audio starts");
var custom=RouteRules.Validate(new Dictionary<string,int>{{"custom.exe",4}});
Assert(RouteRules.ResolveChannel(custom,"CUSTOM",true)==4,"custom rule overrides fallback");
Assert(RouteRules.ResolveChannel(custom,"other",true)==RouteRules.GamingChannel,"fallback remains with custom-only rules");
foreach(var badRule in new[]{new KeyValuePair<string,int>("*.exe",1),new KeyValuePair<string,int>("game",6)}){
 bool rejected=false;try{RouteRules.Validate(new[]{badRule});}catch(InvalidDataException){rejected=true;}Assert(rejected,"invalid route rejected");
}
Console.WriteLine("Routing policy tests passed");

Assert(LightingColor.Static("#FFFFFF",100)=="FFFFFF","full white");
Assert(LightingColor.Static("#FFFFFF",50)=="808080","neutral dim white");
Assert(LightingColor.Static("#FFFFFF",0)=="000000","zero brightness");
Assert(LightingColor.Chroma("FFFFFF")==0xFFFFFF,"Chroma white");
Assert(LightingColor.Chroma("FF0000")==0x0000FF,"Chroma red order");
Assert(LightingColor.Wled("FFFFFF",true).SequenceEqual(new[]{0,0,0,255}),"RGBW white emitter");
Assert(LightingColor.Wled("FF0000",true).SequenceEqual(new[]{255,0,0,0}),"clear white when switching to red");
Assert(LightingColor.Wled("FFFFFF",false).SequenceEqual(new[]{255,255,255}),"RGB white");
using var rgbwInfo=JsonDocument.Parse("{\"leds\":{\"seglc\":[3]}}");
using var rgbInfo=JsonDocument.Parse("{\"leds\":{\"seglc\":[1]}}");
Assert(LightingColor.SupportsWhite(rgbwInfo.RootElement)&&!LightingColor.SupportsWhite(rgbInfo.RootElement),"segment capabilities");
Console.WriteLine("Lighting color tests passed");
var inventory=DeviceInventory.Summarize(new[]{
 new CompatibilityDevice("HID device","1532:0091","Razer","test","OK"),
 new CompatibilityDevice("HID mouse","1532:0091","Razer","test","OK"),
 new CompatibilityDevice("Keyboard","03F0:0591","HP","test","Error")
});
Assert(inventory.Length==2,"device models grouped");
Assert(inventory.Single(x=>x.Id=="1532:0091").Entries==2,"interfaces retained");
Assert(inventory.Single(x=>x.Id=="1532:0091").Name=="Razer Viper 8KHz","friendly model");
Assert(!inventory.Single(x=>x.Id=="03F0:0591").Healthy,"non-OK status retained");
Console.WriteLine("Device inventory tests passed");

// SDL normalized input and virtual report conversion (no driver required).
Assert(default(ControllerFrame).Ps4Buttons()==8,"PS4 neutral D-pad");
Assert(ControllerFrame.Stick(0)==128&&ControllerFrame.Stick(short.MinValue)==0&&ControllerFrame.Stick(short.MaxValue)==255,"PS4 stick encoding");
Assert(ControllerFrame.Trigger(-1)==0&&ControllerFrame.Trigger(32767)==255,"trigger clamp");
var pad=new ControllerFrame((1u<<0)|(1u<<11)|(1u<<14),400,32767,0,0,0,32767);
Assert(pad.XboxButtons()==0x1009,"Xbox cross and diagonal");
Assert(pad.Ps4Buttons()==0x821,"PS4 cross, diagonal, R2");
Assert(pad.WithProfile(10,true).LX==0&&pad.WithProfile(10,true).Down(1)&&!pad.WithProfile(10,true).Down(0),"controller deadzone and remap");
Assert(ControllerFrame.Invert(short.MinValue)==short.MaxValue,"axis inversion saturation");
Assert(ControllerFrame.Axis(short.MinValue,10)==-32768,"axis saturation");
Console.WriteLine("Controller mapping tests passed");
var instance=HidHidePolicy.InstanceFromPath(@"\\?\HID#VID_054C&PID_0CE6#7&123&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}");
Assert(instance==@"HID\VID_054C&PID_0CE6\7&123&0&0000","exact HID instance path");
Assert(HidHidePolicy.InstanceFromPath("Xbox") is null&&HidHidePolicy.InstanceFromPath(@"\\?\USB#VID_054C#foo#{4d1e55b2-f16f-11cf-88cb-001111000030}") is null,"no approximate or USB parent match");
Assert(HidHidePolicy.ValidInstance(instance!)&&!HidHidePolicy.ValidInstance("HID\\*"),"recovery instance validity");
string gamingJson=JsonSerializer.Serialize(new[]{new{devices=new[]{new{present=true,deviceInstancePath=instance}}}});
Assert(HidHidePolicy.PresentGaming(gamingJson,instance!)&&!HidHidePolicy.PresentGaming(gamingJson,instance+"X"),"exact gaming inventory match");
Assert(HidHidePolicy.List("--dev-hide \""+instance+"\"\r\n","--dev-hide").Single()==instance,"CLI list parse");
Assert(!HidHidePolicy.CanEnable(false,1)&&HidHidePolicy.CanEnable(false,0)&&HidHidePolicy.CanEnable(true,1),"preserve existing disabled cloak");
Console.WriteLine("HidHide policy tests passed");

Assert(MaestroInput.Stick(short.MinValue)==0f&&MaestroInput.Stick(0)==0.5f&&MaestroInput.Stick(short.MaxValue)==1f,"Maestro sticks");
Assert(MaestroInput.Trigger(-1)==0f&&MaestroInput.Trigger(32767)==1f,"Maestro triggers");
Assert(MaestroInput.Hat(default)==0&&MaestroInput.Hat(pad)==2,"Maestro neutral and NE");
Assert(MaestroInput.Hat(new ControllerFrame((1u<<11)|(1u<<12),0,0,0,0,0,0))==0,"Maestro opposite D-pad");
Assert(MaestroInput.Buttons(new ControllerFrame(0x7ff,0,0,0,0,0,0))==0x7ff,"Maestro all standard buttons");
Assert(MaestroInput.Buttons(new ControllerFrame(1u<<5,0,0,0,0,0,0))==1024,"Maestro Guide");
Console.WriteLine("HIDMaestro mapping tests passed");

Assert(ControllerOutputPolicy.HasFallback(1)&&ControllerOutputPolicy.HasFallback(2),"equivalent fallback available");
Assert(!ControllerOutputPolicy.HasFallback(3)&&!ControllerOutputPolicy.HasFallback(4)&&!ControllerOutputPolicy.HasFallback(5),"no silent persona downgrade");
Assert(ControllerOutputPolicy.MaestroTarget(1)==7&&ControllerOutputPolicy.MaestroTarget(2)==6,"automatic primary persona");
Assert(ControllerOutputPolicy.MaestroTarget(6)==0&&ControllerOutputPolicy.IsPs4(6),"manual ViGEm DS4");
Assert(ControllerOutputPolicy.InputName(0x18d1,0x9400,"HID")=="Google Stadia Controller","Stadia VID/PID");
Assert(ControllerOutputPolicy.InputName(0x28de,0x1102,"Steam Controller")=="Steam Controller","Steam model preserved");
Console.WriteLine("Controller backend policy tests passed");

Assert(CoolingPolicy.CaseHeader("System Fan #1"),"system fan accepted");
Assert(CoolingPolicy.CaseHeader("Chassis Fan 2"),"chassis fan accepted");
foreach(var label in new[]{"CPU Fan #1","Pump Fan #1","GPU Fan #1","Fan #1","System Fan #1 Pump"})
 Assert(!CoolingPolicy.CanBoost(label,1000,45,0,100,false),"unsafe header excluded");
Assert(CoolingPolicy.CanBoost("System Fan #1",1200,45,0,100,false),"safe boost eligibility");
Assert(!CoolingPolicy.CanBoost("System Fan #1",0,45,0,100,false),"stopped fan excluded");
Assert(!CoolingPolicy.CanBoost("System Fan #1",1200,null,0,100,false),"missing PWM excluded");
Assert(!CoolingPolicy.CanBoost("System Fan #1",1200,45,0,90,false),"no 100% excluded");
Assert(!CoolingPolicy.CanBoost("System Fan #1",1200,45,0,100,true),"software mode excluded");
Console.WriteLine("Cooling policy tests passed");

var liveCurve=CoolingPolicy.ParseCurve("30:20,60:50,85:100");
Assert(CoolingPolicy.LiveDuty(liveCurve,40,35)==70,"live fan floor");
Assert(CoolingPolicy.LiveDuty(liveCurve,40,90)==90,"live fan starting PWM floor");
Assert(CoolingPolicy.LiveDuty(liveCurve,75,35)==100,"live fan hot protection");
int[] nollieCounts={0,1,0,0,0,0,0,0};
var nollieReports=NolliePackets.Gen1(8,126,nollieCounts,(ch,led)=>(255,128,64)).ToArray();
Assert(nollieReports.Length==7&&nollieReports[0][1]==6&&nollieReports[0][2]==128&&nollieReports[0][3]==255&&nollieReports[0][4]==64&&nollieReports[0][5]==0&&nollieReports[^1][1]==255,"Nollie Gen1 GRB and skip outputs");
var g2=new int[16];g2[0]=1;g2[15]=1;
var g2Reports=NolliePackets.Gen2(16,g2,false,(ch,led)=>(255,255,255)).ToArray();
Assert(g2Reports.Length==2&&g2Reports[0][1]==0x40&&g2Reports[0][2]==19&&g2Reports[1][2]==28&&g2Reports[1][4]==2&&g2Reports[1][5]==255,"Nollie16 grouped remap and latch");
var n2Reports=NolliePackets.Gen2(16,g2,true,(ch,led)=>(255,255,255)).ToArray();
Assert(n2Reports.Length==2&&n2Reports[0][1]==3&&n2Reports[1][1]==12&&n2Reports[1][2]==1,"Nollie16 NOS2 remap and marker");

var sakura=Enumerable.Range(0,96).Select(i=>SakuraPattern.Hex(i,96,0,25,100,false)).ToArray();
Assert(sakura.All(x=>x[..2]==x[2..4]&&x[..2]==x[4..])&&sakura.Contains("000000")&&sakura.Any(x=>x!="000000"),"Sakura monochrome petals and black background");
Assert(SakuraPattern.Hex(0,1,0,25,0)=="000000"&&!sakura.SequenceEqual(Enumerable.Range(0,96).Select(i=>SakuraPattern.Hex(i,96,3,25,100,false))),"Sakura motion and brightness");
var tt=VendorFanPackets.TtRgb(1,1,_=>(255,128,64));
Assert(tt.Length==65&&tt[4]==0x18&&tt[5]==128&&tt[6]==255&&tt[7]==64,"Thermaltake GRB packet");
var sample=VendorFanPackets.Packet(65,0,0x33,0x51,1,0,45,0xdc,0x05);
Assert(VendorFanPackets.TtStatus(sample,1)==(1500,45),"Thermaltake RPM little endian");
Assert(VendorFanPackets.LiMode(0xa102,4,true)[3]==0x88&&VendorFanPackets.LiSpeed(4)[3]==100,"UNI restore sync and full duty");
Assert(VendorFanPackets.LiRpm(VendorFanPackets.Packet(65,0xe0,0x05,0xdc),0xa102,1)==1500,"UNI RPM big endian");
Console.WriteLine("Sakura and vendor protocol tests passed");

Assert(CoolingPolicy.CanGpuBoost("GPU Fan #1",1200,45,0,100,false),"GPU eligible");
Assert(CoolingPolicy.CanGpuBoost("Fan 2",900,40,0,100,false),"GPU numbered fan");
Assert(!CoolingPolicy.CanGpuBoost("Pump",1200,45,0,100,false),"GPU pump excluded");
Assert(!CoolingPolicy.CanGpuBoost("GPU Fan",0,45,0,100,false),"GPU zero RPM excluded");
Assert(!CoolingPolicy.CanGpuBoost("GPU Fan",1200,45,0,100,true),"GPU external mode excluded");
var autoCurve=CoolingPolicy.ParseCurve(CoolingPolicy.AutoCurve);
Assert(CoolingPolicy.LiveDuty(autoCurve,50,45)==70&&CoolingPolicy.LiveDuty(autoCurve,60,45)==80&&CoolingPolicy.LiveDuty(autoCurve,75,45)==100,"automatic cooling curve");

Assert(CoolingPolicy.MatchesAutoScope("auto",true)&&CoolingPolicy.MatchesAutoScope("auto",false),"all auto scope");
Assert(CoolingPolicy.MatchesAutoScope("auto-gpu",true)&&!CoolingPolicy.MatchesAutoScope("auto-gpu",false),"GPU-only scope");
Assert(CoolingPolicy.MatchesAutoScope("auto-case",false)&&!CoolingPolicy.MatchesAutoScope("auto-case",true),"case-only scope");
Assert(!CoolingPolicy.MatchesAutoScope("unknown",true),"unknown scope rejected");
Assert(CoolingPolicy.SmoothDuty(70,100)==97&&CoolingPolicy.SmoothDuty(100,70)==100&&CoolingPolicy.SmoothDuty(80,81)==80,"gradual fan slowdown and immediate thermal response");

var viperWhite=ViperRgbPackets.StaticLogo("#FFFFFF",100);
Assert(viperWhite.Length==91&&viperWhite[2]==0x1f&&viperWhite[6]==9&&viperWhite[7]==0x0f&&viperWhite[8]==2&&viperWhite[9]==1&&viperWhite[10]==4&&viperWhite[11]==1&&viperWhite[14]==1&&viperWhite[15]==255&&viperWhite[16]==255&&viperWhite[17]==255,"Viper RGB static white packet");
var viperRed=ViperRgbPackets.StaticLogo("#FF0000",50);
Assert(viperRed[15]==128&&viperRed[16]==0&&viperRed[17]==0,"Viper native brightness and RGB order");
byte viperCrc=0;for(int i=3;i<=88;i++)viperCrc^=viperWhite[i];
Assert(viperWhite[89]==viperCrc&&!ViperRgbPackets.Accepted(viperWhite),"Viper command not mistaken for acknowledgement");
viperWhite[1]=2;Assert(ViperRgbPackets.Accepted(viperWhite),"Viper valid ACK");
viperWhite[15]=0;Assert(!ViperRgbPackets.Accepted(viperWhite),"Viper corruption rejected");

var hyperXPath=@"\\?\hid#vid_03f0&pid_0591&mi_00#7&test#{guid}";
Assert(HyperXRgbPackets.Matches(0x03f0,0x0591,hyperXPath,65),"HyperX exact interface");
Assert(!HyperXRgbPackets.Matches(0x0951,0x16e5,hyperXPath,65)&&!HyperXRgbPackets.Matches(0x03f0,0x0591,hyperXPath.Replace("mi_00","mi_03"),65)&&!HyperXRgbPackets.Matches(0x03f0,0x0591,hyperXPath,64),"HyperX rejects wrong model, interface or length");
var hyperXFrame=HyperXRgbPackets.Frame(i=>((byte)(i+1), (byte)128, (byte)255));
Assert(hyperXFrame.Length==9&&hyperXFrame.All(p=>p.Length==65)&&hyperXFrame[0][1]==4&&hyperXFrame[0][2]==0xf2&&hyperXFrame[0][9]==9,"HyperX direct-mode frame");
Assert(hyperXFrame[1][1]==0x81&&hyperXFrame[1][2]==1&&hyperXFrame[1][3]==128&&hyperXFrame[1][4]==255,"HyperX RGB order");
Assert(hyperXFrame[2][29]==0x81&&hyperXFrame[2][30]==0&&hyperXFrame[2][31]==0&&hyperXFrame[2][32]==0,"HyperX empty slot zeroed");
Assert(hyperXFrame[^1][53]==0x81&&hyperXFrame[^1][54]==107&&hyperXFrame[^1].Skip(57).All(x=>x==0),"HyperX final LED and padding");
Assert(HyperXRgbPackets.Frame(_=>(0,0,0)).Skip(1).All(p=>p.Where((_,i)=>i==0||(i-1)%4!=0).All(b=>b==0)),"HyperX black frame");
Console.WriteLine("HyperX native RGB protocol tests passed");

var orPayload=OpenRgbProtocol.Colors(2,i=>i==0?"#FF0000":"#00FF80");
Assert(orPayload.SequenceEqual(new byte[]{14,0,0,0,2,0,255,0,0,0,0,255,128,0}),"OpenRGB LED packet data");
var orZone=OpenRgbProtocol.Colors(1,_=>"#0000FF",3);
Assert(orZone.SequenceEqual(new byte[]{14,0,0,0,3,0,0,0,1,0,0,0,255,0}),"OpenRGB zone data");
Assert(OpenRgbProtocol.Single(4,"#FFFFFF").SequenceEqual(new byte[]{4,0,0,0,255,255,255,0}),"OpenRGB single LED");
using(var wire=new MemoryStream(OpenRgbProtocol.Packet(99,1050,orPayload))){
 var reply=OpenRgbProtocol.Read(wire);Assert(reply.Device==99&&reply.Command==1050&&reply.Payload.SequenceEqual(orPayload),"OpenRGB framing");
}
byte[] SdkAck(uint device,uint command,uint status)=>OpenRgbProtocol.Packet(device,OpenRgbProtocol.Ack,OpenRgbProtocol.UInt(command).Concat(OpenRgbProtocol.UInt(status)).ToArray());
using(var wire=new MemoryStream(OpenRgbProtocol.Packet(0,40,OpenRgbProtocol.UInt(6)).Concat(SdkAck(0,40,0)).Concat(SdkAck(99,1050,0)).ToArray())){
 Assert(OpenRgbProtocol.ReadReply(wire,0,40,false,()=>{}).SequenceEqual(OpenRgbProtocol.UInt(6)),"SDK consumes negotiation data and acknowledgement");
 Assert(OpenRgbProtocol.ReadReply(wire,99,1050,true,()=>{}).Length==0&&wire.Position==wire.Length,"SDK write acknowledgement ambiguity prevented");
}
using(var wire=new MemoryStream(SdkAck(99,1050,5))){
 bool rejected=false;try{OpenRgbProtocol.ReadReply(wire,99,1050,true,()=>{});}catch(InvalidOperationException){rejected=true;}Assert(rejected,"SDK write rejection detected");
}
using(var wire=new MemoryStream(SdkAck(0,52,0).Concat(OpenRgbProtocol.Packet(0,53,OpenRgbProtocol.UInt(1))).ToArray())){
 Assert(OpenRgbProtocol.ReadReply(wire,0,52,false,()=>{},53).SequenceEqual(OpenRgbProtocol.UInt(1)),"SDK server capability negotiation accepts ACK before response");
}
Assert(OpenRgbProtocol.Ids(new byte[]{2,0,0,0,4,0,0,0,9,0,0,0}).SequenceEqual(new uint[]{4,9}),"OpenRGB stable IDs");
using(var fixture=new MemoryStream()){
 using var writer=new BinaryWriter(fixture,System.Text.Encoding.UTF8,true);
 void Str(string value){var b=System.Text.Encoding.UTF8.GetBytes(value+"\0");writer.Write((ushort)b.Length);writer.Write(b);}
 writer.Write(0u);writer.Write(1u);Str("Test device");Str("BDM");Str("Description");Str("1");Str("Serial");Str("USB");writer.Write((ushort)1);writer.Write(0u);
 Str("Direct");writer.Write(48u);writer.Write(0u);writer.Write(0u);writer.Write(0u);writer.Write(100u);writer.Write(0u);writer.Write(0u);writer.Write(0u);writer.Write(0u);writer.Write(0u);writer.Write(1u);writer.Write((ushort)0);
 writer.Write((ushort)1);Str("Zone");writer.Write(0u);writer.Write(1u);writer.Write(1u);writer.Write(1u);writer.Write((ushort)0);writer.Write((ushort)0);writer.Write(0u);writer.Write(0u);writer.Write((ushort)0);Str("");
 writer.Write((ushort)1);Str("LED");writer.Write((ushort)1);writer.Write(0u);writer.Write((ushort)0);writer.Write(0u);Str("");writer.Write(0u);
 writer.Flush();var data=fixture.ToArray();System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(data,(uint)data.Length);
 var d=OpenRgbProtocol.Describe(99,data);Assert(d.Direct&&d.Leds==1&&d.Zones.Single().Count==1&&d.Name=="Test device","OpenRGB v6 device description");
 var mode=d.StreamingMode!;Assert(mode.PerLed&&mode.AdjustableBrightness&&mode.BrightnessMax==100&&!OpenRgbProtocol.ModeReady(d,mode),"OpenRGB hardware brightness detected");
 var mp=OpenRgbProtocol.ModePayload(mode);int offset=10+System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(mode.Data);
 Assert(System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(mp.AsSpan(offset+32))==100&&System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(mp.AsSpan(offset+40))==1,"OpenRGB mode update sets brightness and per-LED colors");
 Assert(OpenRgbProtocol.ModeReady(d with {Modes=new[]{mode with {Brightness=100}}},mode),"OpenRGB mode readback");
 Assert(OpenRgbProtocol.SelectMode(new[]{mode with {Name="Static"},mode with {Name="Custom"}})?.Name=="Custom","OpenRGB compatible custom fallback");
 Assert(OpenRgbProtocol.SelectMode(new[]{mode with {Flags=64},mode with {Flags=32|512}})==null,"OpenRGB mode-specific and auto-save modes excluded");
 Assert(OpenRgbProtocol.ColorReadback(d with {CurrentColors=new uint[]{255}},OpenRgbProtocol.Colors(1,_=>"FF0000"),null),"OpenRGB RGB readback matches");
 Assert(!OpenRgbProtocol.ColorReadback(d,OpenRgbProtocol.Colors(1,_=>"FF0000"),null),"OpenRGB RGB mismatch diagnosed");
 bool failed=false;try{OpenRgbProtocol.Describe(99,data[..^1]);}catch(InvalidDataException){failed=true;}Assert(failed,"OpenRGB truncated data rejected");
}
Console.WriteLine("OpenRGB SDK protocol tests passed");

var managedDevice=new OpenRgbDevice(4,"Keyboard","Example","serial","USB port",2,true,new[]{new OpenRgbZone("Keys",2)});
var managedKey=RgbDeviceProfileStore.Identity(managedDevice)!;
Assert(managedKey.Length==64&&managedKey==RgbDeviceProfileStore.Identity(managedDevice with {Id=17}),"Device profile independent of session ID");
Assert(managedKey!=RgbDeviceProfileStore.Identity(managedDevice with {Serial="other"})&&managedKey!=RgbDeviceProfileStore.Identity(managedDevice with {Location="other"})&&managedKey!=RgbDeviceProfileStore.Identity(managedDevice with {Zones=new[]{new OpenRgbZone("Other",2)}}),"Device profile identity changes with physical identity or geometry");
Assert(RgbDeviceProfileStore.UniqueKey(managedDevice,new[]{managedDevice,managedDevice with {Id=17}})==null,"Ambiguous identity cannot restore");
Assert(RgbDeviceProfileStore.Identity(managedDevice with {Serial="",Location=""})==null&&RgbDeviceProfileStore.Identity(managedDevice with {Direct=false})==null,"Missing identity and detection-only rejected");
var managedSettings=new RgbDeviceSettings("#FFFFFF",6,80,40,0,8);
Assert(managedSettings.Valid&&!(managedSettings with {Hex="#010203\n"}).Valid&&!(managedSettings with {Brightness=101}).Valid&&!(managedSettings with {Sensitivity=0}).Valid,"Device profile input bounds");
var managedPath=Path.Combine(Path.GetTempPath(),"bdm-rgb-test-"+Guid.NewGuid().ToString("N"),"profiles.json");
try{
 Assert(RgbDeviceProfileStore.Load(managedPath).Count==0,"Missing profile store");
 RgbDeviceProfileStore.Save(managedPath,new(){[managedKey]=managedSettings});
 Assert(RgbDeviceProfileStore.Load(managedPath)[managedKey]==managedSettings,"Device profile atomic roundtrip");
 bool rejected=false;try{RgbDeviceProfileStore.Save(managedPath,new(){[managedKey]=managedSettings with {Speed=0}});}catch(InvalidDataException){rejected=true;}
 Assert(rejected&&RgbDeviceProfileStore.Load(managedPath)[managedKey]==managedSettings,"Invalid save leaves existing profile intact");
 File.WriteAllText(managedPath,"{\"Version\":99,\"Profiles\":{}}");rejected=false;try{RgbDeviceProfileStore.Load(managedPath);}catch(InvalidDataException){rejected=true;}Assert(rejected,"Unknown schema rejected");
}finally{Directory.Delete(Path.GetDirectoryName(managedPath)!,true);}
Console.WriteLine("RGB device manager persistence and identity tests passed");

var migrationRoot=Path.Combine(Path.GetTempPath(),"bdm-migrate-"+Guid.NewGuid().ToString("N"));
try{
 var oldRoot=Path.Combine(migrationRoot,SettingsMigration.OldName);var newRoot=Path.Combine(migrationRoot,SettingsMigration.NewName);
 Directory.CreateDirectory(Path.Combine(oldRoot,"games"));Directory.CreateDirectory(Path.Combine(oldRoot,"Updates"));Directory.CreateDirectory(newRoot);
 File.WriteAllText(Path.Combine(oldRoot,"native-settings.json"),"legacy");
 File.WriteAllText(Path.Combine(oldRoot,"games","game.json"),"old game");
 File.WriteAllText(Path.Combine(oldRoot,"Updates","cached.exe"),"ignored");
 File.WriteAllText(Path.Combine(newRoot,"native-settings.json"),"new");
 SettingsMigration.Transfer(migrationRoot);
 Assert(File.ReadAllText(Path.Combine(newRoot,"native-settings.json"))=="new","Migration keeps current settings");
 Assert(File.ReadAllText(Path.Combine(newRoot,"games","game.json"))=="old game"&&File.Exists(Path.Combine(oldRoot,"games","game.json")),"Migration copies profile and retains original");
 Assert(!Directory.Exists(Path.Combine(newRoot,"Updates")),"Migration skips update cache");
 File.Delete(Path.Combine(newRoot,"games","game.json"));SettingsMigration.Transfer(migrationRoot);
 Assert(!File.Exists(Path.Combine(newRoot,"games","game.json")),"Completed migration does not resurrect deleted settings");
}finally{Directory.Delete(migrationRoot,true);}
Console.WriteLine("Legacy settings migration tests passed");

var goldFrames=Enumerable.Range(0,96).Select(i=>SakuraPattern.Hex(i,96,0,25,100,true)).ToArray();
Assert(goldFrames.Any(c=>c.Substring(0,2)!=c.Substring(4,2)),"Sakura gold has colored accents");
Assert(goldFrames.Any(c=>c=="000000")&&goldFrames.Any(c=>c.Substring(0,2)==c.Substring(4,2)&&c!="000000"),"Sakura gold keeps black and white");
Assert(SakuraPattern.Hex(0,1,1,25,0,true)=="000000","Sakura gold brightness zero");
Assert(RgbDeviceProfileStore.Target(managedDevice,0,0)==((int?)null,(int?)null),"All LEDs target");
Assert(RgbDeviceProfileStore.Target(managedDevice,1,0)==((int?)0,(int?)null),"Saved zone target");
Assert(RgbDeviceProfileStore.Target(managedDevice,2,1)==((int?)null,(int?)1),"Saved individual LED target");
bool invalidScope=false;try{RgbDeviceProfileStore.Target(managedDevice,2,2);}catch(InvalidDataException){invalidScope=true;}
Assert(invalidScope,"Invalid saved geometry stops writes");
var scopePath=Path.Combine(Path.GetTempPath(),"bdm-rgb-scope-"+Guid.NewGuid().ToString("N"),"profiles.json");
try{
 Directory.CreateDirectory(Path.GetDirectoryName(scopePath)!);
 File.WriteAllText(scopePath,System.Text.Json.JsonSerializer.Serialize(new {Version=1,Profiles=new Dictionary<string,object>{[managedKey]=new {managedSettings.Hex,managedSettings.Effect,managedSettings.Brightness,managedSettings.Speed,managedSettings.Source,managedSettings.Sensitivity}}}));
 Assert(RgbDeviceProfileStore.Load(scopePath)[managedKey]==managedSettings,"RC24.9 profile loads with existing effect and all LEDs");
 var goldProfile=managedSettings with {Effect=7,Scope=2,Index=1};
 RgbDeviceProfileStore.Save(scopePath,new(){[managedKey]=goldProfile});
 Assert(RgbDeviceProfileStore.Load(scopePath)[managedKey]==goldProfile,"Gold and scope survive save/load");
 Assert(!(goldProfile with {Scope=3}).Valid&&!(goldProfile with {Index=-1}).Valid&&!(goldProfile with {Effect=8}).Valid,"Studio profile bounds");
}finally{Directory.Delete(Path.GetDirectoryName(scopePath)!,true);}
Console.WriteLine("Unified RGB Studio regression tests passed");

var startupDefaults=new StartupServicesOptions();
Assert(startupDefaults.MonitorHardware&&startupDefaults.MonitorCooling&&!startupDefaults.ScanFanSensors&&!startupDefaults.AutoFanControl,"Safe startup monitoring defaults");
var oldStartup=JsonSerializer.Deserialize<StartupServicesOptions>(JsonSerializer.Serialize(new{Minimized=true,AutoAudio=true,CloseToTray=true,Recover=false}))!;
Assert(oldStartup.Minimized&&oldStartup.AutoAudio&&oldStartup.CloseToTray&&oldStartup.MonitorHardware&&oldStartup.MonitorCooling&&!oldStartup.AutoFanControl,"Legacy background options retain settings and enable read-only monitoring");
var futureStartup=startupDefaults with {AutoFanControl=true,FanScope=1,MonitorHardware=false};
Assert(futureStartup.CanStartFanControl(false,true,false)&&!futureStartup.CanStartFanControl(true,true,false)&&!futureStartup.CanStartFanControl(false,false,false)&&!futureStartup.CanStartFanControl(false,true,true),"Startup fan control requires opt-in, normal launch, elevation and no conflict");
Assert(JsonSerializer.Deserialize<StartupServicesOptions>(JsonSerializer.Serialize(futureStartup))==futureStartup&&futureStartup.SafeFanScope==1,"Startup options persist");
Assert((futureStartup with {FanScope=99}).SafeFanScope==0&&!(futureStartup with {FanScope=99}).CanStartFanControl(false,true,false),"Invalid saved fan scope prevents startup writes");
Console.WriteLine("Startup service settings tests passed");

var autosavePath=Path.Combine(Path.GetTempPath(),"bdm-settings-"+Guid.NewGuid().ToString("N"),"ui.json");
try{
 Assert(SettingsFile.ReadPreferences(autosavePath).Count==0,"Missing UI preferences");
 SettingsFile.Write(autosavePath,new Dictionary<string,string>{{"StudioBackend","2"},{"OpenRgbAutoRefresh","False"}});
 var data=SettingsFile.ReadPreferences(autosavePath);
 Assert(data["StudioBackend"]=="2"&&data["OpenRgbAutoRefresh"]=="False","UI choices persist atomically");
 data["StudioBackend"]="7";SettingsFile.Write(autosavePath,data);
 Assert(SettingsFile.ReadPreferences(autosavePath)["StudioBackend"]=="7"&&Directory.GetFiles(Path.GetDirectoryName(autosavePath)!).Length==1,"Updated choice and no temporary files");
 File.WriteAllText(autosavePath,JsonSerializer.Serialize(new Dictionary<string,string>{{"bad",new string('x',4097)}}));
 bool invalidPreference=false;try{SettingsFile.ReadPreferences(autosavePath);}catch(InvalidDataException){invalidPreference=true;}
 Assert(invalidPreference,"Oversized preference rejected");
}finally{Directory.Delete(Path.GetDirectoryName(autosavePath)!,true);}
Console.WriteLine("Immediate settings persistence tests passed");

Assert(SakuraPattern.CanonicalEffect(6)==6&&SakuraPattern.CanonicalEffect(7)==6,"Both saved Sakura effects restore to gold");
Assert(Enumerable.Range(0,96).Any(i=>{var c=SakuraPattern.Hex(i,96,0,25,100);return c[..2]!=c[4..];}),"Default Sakura has gold");
Assert(ScreenSaverPolicy.IdleMilliseconds(100, uint.MaxValue-99)==200,"Idle clock rollover");
Assert(ScreenSaverPolicy.Minutes(1)==5&&ScreenSaverPolicy.Minutes(99)==60,"Idle delay bounds");
Assert(ScreenSaverPolicy.Color("D4AF37",true)=="000000"&&ScreenSaverPolicy.Color("D4AF37",false)=="D4AF37","Blackout masks color without changing restored frame");
Console.WriteLine("Screensaver and blackout policy tests passed");

var saverActivation=new ScreenSaverActivation();
Assert(saverActivation.CanAutoStart(true,false,null,60000,0,0),"Idle interval reached");
Assert(!saverActivation.CanAutoStart(false,false,null,60000,0,0)&&!saverActivation.CanAutoStart(true,true,null,60000,0,0)&&!saverActivation.CanAutoStart(true,false,0,60000,0,0),"Disabled/fullscreen/duplicate input inhibited");
saverActivation.SetLocked(true,60000);
saverActivation.SetSuspended(true,61000);
saverActivation.SetSuspended(false,120000);
Assert(!saverActivation.CanStart&&!saverActivation.CanAutoStart(true,false,null,180000,0,0),"Resume must not clear session lock");
saverActivation.SetLocked(false,180000);
Assert(saverActivation.CanStart&&!saverActivation.CanAutoStart(true,false,null,239999,0,0)&&saverActivation.CanAutoStart(true,false,null,240000,0,0),"Unlock waits full fresh idle interval");
Assert(!saverActivation.CanAutoStart(true,false,null,240000,230000,0),"Recent real input also inhibits activation");
saverActivation.SetSuspended(true,250000);
saverActivation.SetLocked(true,250001);saverActivation.SetLocked(false,250002);
Assert(!saverActivation.CanStart,"Unlock must not clear suspend");
saverActivation.SetSuspended(false,260000);saverActivation.RestartIdle(300000);
Assert(!saverActivation.CanAutoStart(true,false,null,359999,0,0)&&saverActivation.CanAutoStart(true,false,null,360000,0,0),"Explicit stop or display change postpones auto activation");
Assert(new ScreenSaverActivation().CanAutoStart(true,false,null,(ulong)uint.MaxValue+60001,uint.MaxValue,0),"Activation supports tick rollover");
Console.WriteLine("Screensaver session activation tests passed");
var preferenceRoot=Path.Combine(Path.GetTempPath(),"bdm-settings-"+Guid.NewGuid().ToString("N"));
try{
 var preferenceFile=Path.Combine(preferenceRoot,"native-settings.json");
 PreferenceStore.Write(preferenceFile,new{Output="physical-1",Microphone="mic-1",WindowsSync=true,Spatial=3,Inputs=new string?[]{"gaming",null}});
 using(var read=JsonDocument.Parse(File.ReadAllText(preferenceFile))){
  Assert(read.RootElement.GetProperty("Output").GetString()=="physical-1"&&read.RootElement.GetProperty("Microphone").GetString()=="mic-1"&&read.RootElement.GetProperty("WindowsSync").GetBoolean()&&read.RootElement.GetProperty("Inputs")[1].ValueKind==JsonValueKind.Null,"Immediate settings preserve endpoint IDs, toggle and explicit disconnect");
 }
 PreferenceStore.Write(preferenceFile,new{Output="physical-2",Microphone="mic-1",WindowsSync=false,Spatial=5});
 using(var read=JsonDocument.Parse(File.ReadAllText(preferenceFile)))Assert(read.RootElement.GetProperty("Output").GetString()=="physical-2"&&read.RootElement.GetProperty("Spatial").GetInt32()==5,"Preference replacement persists changed fields");
 var before=File.ReadAllText(preferenceFile);
 bool bad=false;try{PreferenceStore.Write(preferenceFile,new{Value=double.NaN});}catch(ArgumentException){bad=true;}
 Assert(bad&&File.ReadAllText(preferenceFile)==before,"Invalid settings cannot replace previous file");
 Assert(Directory.GetFiles(preferenceRoot).Length==1,"No abandoned settings temporary files");
}finally{if(Directory.Exists(preferenceRoot))Directory.Delete(preferenceRoot,true);}
Console.WriteLine("Atomic settings persistence tests passed");

Assert(SignalRgbApi.EffectUrl("BDM Sakura Black White Gold")=="signalrgb://effect/apply/BDM%20Sakura%20Black%20White%20Gold","SignalRGB application URI encodes effect name");
Assert(SignalRgbApi.EffectUrl("A/?#&")=="signalrgb://effect/apply/A%2F%3F%23%26","SignalRGB URI cannot inject route or query");
Assert(SignalRgbApi.ResolveEngine(10,true)==9&&SignalRgbApi.ResolveEngine(10,false)==0&&SignalRgbApi.ResolveEngine(3,true)==3,"Auto selection prefers running SignalRGB; explicit choice remains stable");
using(var mock=new SignalRgbTestHandler())
using(var http=new HttpClient(mock)){
 var api=new SignalRgbApi(http);await api.Apply(SignalRgbApi.Sakura);
 var signalCurrent=await api.Current();Assert(signalCurrent.Enabled&&signalCurrent.Brightness==75,"SignalRGB current effect parsed");
 await api.Enable(false);await api.Enable(signalCurrent.Enabled);await api.Brightness(101);
 Assert(mock.Requests.Any(x=>x.Contains("/lighting/effects/sakura-id/apply"))&&mock.Requests.Any(x=>x.Contains("\"enabled\":false"))&&mock.Requests.Any(x=>x.Contains("\"enabled\":true"))&&mock.Requests.Any(x=>x.Contains("\"global_brightness\":100")),"SignalRGB documented REST routes and restoration");
 mock.Forbid=true;bool requiresPro=false;try{await api.Current();}catch(SignalRgbApi.ProRequired){requiresPro=true;}Assert(requiresPro,"SignalRGB 403 handled");
}
Assert(SignalRgbApi.StartupAllowed(true,true,false,9)&&SignalRgbApi.StartupAllowed(true,true,false,10),"SignalRGB startup opt-in and Auto");
Assert(!SignalRgbApi.StartupAllowed(false,true,false,9)&&!SignalRgbApi.StartupAllowed(true,false,false,9)&&!SignalRgbApi.StartupAllowed(true,true,true,9)&&!SignalRgbApi.StartupAllowed(true,true,false,0),"No startup hardware writes on manual launch, crash recovery, disabled or native engine");
Assert(SignalRgbApi.StartupSeconds(0)==5&&SignalRgbApi.StartupSeconds(1)==10&&SignalRgbApi.StartupSeconds(3)==30&&SignalRgbApi.StartupSeconds(99)==10,"Bounded startup phase duration");
Assert(SignalRgbApi.NeedsBlackout(true,false)&&SignalRgbApi.NeedsBlackout(false,true)&&!SignalRgbApi.NeedsBlackout(false,false),"Startup and screensaver masks overlap without premature restore");
Console.WriteLine("SignalRGB bridge policy and REST tests passed");

sealed class SignalRgbTestHandler:HttpMessageHandler{
 internal List<string> Requests=new();
 internal bool Forbid;
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken cancel){
  var uri=req.RequestUri!;if(uri.Host!="127.0.0.1"||uri.Port!=16038)throw new Exception("Non-local SignalRGB endpoint");
  Requests.Add(req.Method+" "+uri.AbsolutePath+" "+(req.Content==null?"":await req.Content.ReadAsStringAsync(cancel)));
  if(Forbid)return new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden);
  string content=uri.AbsolutePath.EndsWith("/effects")?
   """{"status":"ok","data":{"items":[{"id":"sakura-id","attributes":{"name":"BDM Sakura Black White Gold"}}]}}""":
   """{"status":"ok","data":{"id":"sakura-id","attributes":{"name":"BDM Sakura Black White Gold","enabled":true,"global_brightness":75}}}""";
  return new HttpResponseMessage(System.Net.HttpStatusCode.OK){Content=new StringContent(content)};
 }
}
