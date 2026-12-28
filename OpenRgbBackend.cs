using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace Bdm;
// Separate, unmodified OpenRGB executable. Only connect to the private loopback
// listener started by this session; no LAN connection, remote discovery or firmware commands.
internal sealed class OpenRgbBackend:IDisposable {
 readonly Process process;
 internal int ProcessId=>process.Id;
 readonly TcpClient client;
 readonly NetworkStream stream;
 readonly string config;
 readonly SafeFileHandle job;
 OpenRgbBackend(Process p,TcpClient c,string configPath,SafeFileHandle jobHandle){process=p;client=c;config=configPath;job=jobHandle;stream=c.GetStream();stream.ReadTimeout=3000;stream.WriteTimeout=3000;}
 internal static async Task<OpenRgbBackend> Start(string config,CancellationToken token){
  string exe=Path.Combine(AppContext.BaseDirectory,"openrgb","OpenRGB.exe");
  if(!File.Exists(exe))throw new FileNotFoundException("Bundled OpenRGB backend missing. Install the complete BDM package.");
  var existing=Process.GetProcessesByName("OpenRGB");foreach(var other in existing)other.Dispose();
  if(existing.Length>0)throw new InvalidOperationException("Close other OpenRGB instances first.");
  Directory.CreateDirectory(config);
  var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
  var info=new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe)!,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  foreach(var arg in new[]{"--server","--server-host","127.0.0.1","--server-port",port.ToString(System.Globalization.CultureInfo.InvariantCulture),"--config",config,"--noautoconnect"})info.ArgumentList.Add(arg);
  var p=Process.Start(info)??throw new InvalidOperationException("Could not start bundled backend.");
  SafeFileHandle? job=null;
  try{
   job=AttachJob(p);
   p.OutputDataReceived+=(_,_)=>{};p.ErrorDataReceived+=(_,_)=>{};p.BeginOutputReadLine();p.BeginErrorReadLine();
   var end=Stopwatch.StartNew();
   while(end.Elapsed<TimeSpan.FromSeconds(60)){
    token.ThrowIfCancellationRequested();if(p.HasExited)throw new InvalidOperationException("OpenRGB exited. Device detection or driver may be unavailable.");
    if(!OwnsListener(p.Id,port)){await Task.Delay(500,token);continue;}
    var c=new TcpClient(AddressFamily.InterNetwork){NoDelay=true};
    try{await c.ConnectAsync(IPAddress.Loopback,port,token);var backend=new OpenRgbBackend(p,c,config,job);try{await Task.Run(backend.Negotiate,token);return backend;}catch{c.Dispose();throw;}}
    catch(SocketException){c.Dispose();await Task.Delay(500,token);}
   }
   throw new TimeoutException("OpenRGB device discovery did not start its local server.");
  }catch{job?.Dispose();StopProcess(p);CleanupConfig(config);throw;}
 }
 void Negotiate(){var bytes=Request(0,OpenRgbProtocol.Negotiate,OpenRgbProtocol.UInt(OpenRgbProtocol.Version));if(bytes.Length!=4||BinaryPrimitives.ReadUInt32LittleEndian(bytes)<OpenRgbProtocol.Version)throw new InvalidOperationException("SDK 6 required.");}
 int listGeneration;
 byte[] Request(uint device,uint command,byte[] payload,bool ackOnly=false,bool detect=false){
  if(process.HasExited)throw new InvalidOperationException("Bundled backend exited.");
  stream.Write(OpenRgbProtocol.Packet(device,command,payload));
  // A v6 server may emit progress or acknowledgements before the data response.
  for(int i=0;i<128;i++){
   var response=OpenRgbProtocol.Read(stream);
   if(response.Command==OpenRgbProtocol.ListChanged){if(!detect)throw new InvalidOperationException("Device list changed. Stop and rescan.");listGeneration++;continue;}
   if(response.Command==OpenRgbProtocol.Ack){
    if(response.Payload.Length!=8)throw new InvalidDataException("Invalid SDK acknowledgement.");
    uint acknowledged=BinaryPrimitives.ReadUInt32LittleEndian(response.Payload);uint status=BinaryPrimitives.ReadUInt32LittleEndian(response.Payload.AsSpan(4));
    if(status!=0)throw new InvalidOperationException($"SDK command {acknowledged} rejected ({status}).");
    if(ackOnly&&acknowledged==command&&response.Device==device)return Array.Empty<byte>();
   }else if(!ackOnly&&response.Command==command&&response.Device==device)return response.Payload;
  }
  throw new InvalidDataException("No matching SDK reply.");
 }
 internal OpenRgbDevice[] Discover()=>Discover(false,CancellationToken.None);
 internal OpenRgbDevice[] Discover(bool refresh,CancellationToken token){
  for(int attempt=0;attempt<(refresh?3:1);attempt++){
   token.ThrowIfCancellationRequested();
   var ids=OpenRgbProtocol.Ids(Request(0,OpenRgbProtocol.Count,Array.Empty<byte>(),detect:refresh));
   int generation=listGeneration;
   var devices=new List<OpenRgbDevice>();
   foreach(var id in ids){token.ThrowIfCancellationRequested();devices.Add(OpenRgbProtocol.Describe(id,Request(id,OpenRgbProtocol.DeviceData,OpenRgbProtocol.UInt(OpenRgbProtocol.Version),detect:refresh)));}
   var finalIds=OpenRgbProtocol.Ids(Request(0,OpenRgbProtocol.Count,Array.Empty<byte>(),detect:refresh));
   if(generation==listGeneration&&ids.SequenceEqual(finalIds))return devices.ToArray();
  }
  throw new InvalidOperationException("Device list changed during discovery. Stop and rescan.");
 }
 internal void Enable(OpenRgbDevice d){if(!d.Direct)throw new InvalidOperationException("Device has no confirmed direct mode.");Request(d.Id,OpenRgbProtocol.CustomMode,Array.Empty<byte>(),true);}
 internal void Send(OpenRgbDevice d,int? zone,int? led,Func<int,string> color){
  if(!d.Direct)throw new InvalidOperationException("Device has no direct mode.");
  if(led.HasValue){if(led<0||led>=d.Leds)throw new InvalidOperationException("Invalid LED index.");Request(d.Id,OpenRgbProtocol.UpdateSingle,OpenRgbProtocol.Single(led.Value,color(led.Value)),true);}
  else if(zone.HasValue){if(zone<0||zone>=d.Zones.Length)throw new InvalidOperationException("Invalid zone.");Request(d.Id,OpenRgbProtocol.UpdateZone,OpenRgbProtocol.Colors(d.Zones[zone.Value].Count,color,zone),true);}
  else Request(d.Id,OpenRgbProtocol.UpdateLeds,OpenRgbProtocol.Colors(d.Leds,color),true);
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateJobObject(IntPtr attributes,string? name);
 [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool SetInformationJobObject(SafeFileHandle job,int info,IntPtr data,uint size);
 [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
 [StructLayout(LayoutKind.Sequential)] struct BasicLimits {
  internal long PerProcessUserTimeLimit,PerJobUserTimeLimit;
  internal uint LimitFlags;
  internal UIntPtr MinimumWorkingSetSize,MaximumWorkingSetSize;
  internal uint ActiveProcessLimit;
  internal UIntPtr Affinity;
  internal uint PriorityClass,SchedulingClass;
 }
 [StructLayout(LayoutKind.Sequential)] struct IoCounters { internal ulong ReadOperationCount,WriteOperationCount,OtherOperationCount,ReadTransferCount,WriteTransferCount,OtherTransferCount; }
 [StructLayout(LayoutKind.Sequential)] struct ExtendedLimits {
  internal BasicLimits BasicLimitInformation;
  internal IoCounters IoInfo;
  internal UIntPtr ProcessMemoryLimit,JobMemoryLimit,PeakProcessMemoryUsed,PeakJobMemoryUsed;
 }
 static SafeFileHandle AttachJob(Process process){
  var job=CreateJobObject(IntPtr.Zero,null);
  if(job.IsInvalid){job.Dispose();throw new InvalidOperationException("Cannot create isolated process lifetime.");}
  var limits=new ExtendedLimits{BasicLimitInformation=new BasicLimits{LimitFlags=0x2000}};
  int size=Marshal.SizeOf<ExtendedLimits>();var ptr=Marshal.AllocHGlobal(size);
  try{
   Marshal.StructureToPtr(limits,ptr,false);
   if(!SetInformationJobObject(job,9,ptr,(uint)size)||!AssignProcessToJobObject(job,process.Handle))throw new InvalidOperationException("Cannot bind RGB backend lifetime to BDM.");
   return job;
  }catch{job.Dispose();throw;}finally{Marshal.FreeHGlobal(ptr);}
 }
 [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr table,ref int length,bool sort,int family,int tableClass,uint reserved);
 static bool OwnsListener(int pid,int port){
  int size=0;GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,3,0);
  if(size<4||size>16*1024*1024)return false;
  IntPtr data=Marshal.AllocHGlobal(size);
  try{
   if(GetExtendedTcpTable(data,ref size,false,2,3,0)!=0)return false;
   int count=Marshal.ReadInt32(data);
   if(count<0||count>(size-4)/24)return false;
   for(int i=0;i<count;i++){
    int offset=4+i*24;
    if(Marshal.ReadInt32(data,offset)==2&&Marshal.ReadInt32(data,offset+4)==0x0100007f&&Marshal.ReadByte(data,offset+8)*256+Marshal.ReadByte(data,offset+9)==port&&Marshal.ReadInt32(data,offset+20)==pid)return true;
   }
   return false;
  }finally{Marshal.FreeHGlobal(data);}
 }
 static void CleanupConfig(string config){try{Directory.Delete(config,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
 static void StopProcess(Process p){try{if(!p.HasExited){p.Kill(entireProcessTree:true);p.WaitForExit(2000);}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}finally{p.Dispose();}}
 public void Dispose(){client.Dispose();job.Dispose();StopProcess(process);CleanupConfig(config);}
}
