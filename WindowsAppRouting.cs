using System.Runtime.InteropServices;
namespace Bdm;
// Private Windows WinRT audio policy ABI. Only known modern interface; no global audio changes.
internal sealed class WindowsAppRouting : IDisposable {
 const string ClassName="Windows.Media.Internal.AudioPolicyConfig";
 static readonly Guid FactoryId=new("ab3d4648-e242-459f-b02f-541c70306324");
 IntPtr factory;
 bool initialized;
 [DllImport("combase.dll")] static extern int RoInitialize(uint type);
 [DllImport("combase.dll")] static extern void RoUninitialize();
 [DllImport("combase.dll",CharSet=CharSet.Unicode)] static extern int WindowsCreateString(string value,uint length,out IntPtr handle);
 [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr handle);
 [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr handle,out uint length);
 [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr name,ref Guid iid,out IntPtr result);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetEndpoint(IntPtr self,uint pid,int flow,int role,IntPtr endpoint);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetEndpoint(IntPtr self,uint pid,int flow,int role,out IntPtr endpoint);
 static IntPtr HString(string s){Marshal.ThrowExceptionForHR(WindowsCreateString(s,(uint)s.Length,out var h));return h;}
 T Slot<T>(int index) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(factory),index*IntPtr.Size));
 public WindowsAppRouting(){
  if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))throw new PlatformNotSupportedException("Automatic assignment requires Windows 11.");
  Marshal.ThrowExceptionForHR(RoInitialize(1));initialized=true;
  try {var h=HString(ClassName);try{var id=FactoryId;Marshal.ThrowExceptionForHR(RoGetActivationFactory(h,ref id,out factory));if(factory==IntPtr.Zero)throw new InvalidOperationException("Windows audio policy unavailable.");}finally{WindowsDeleteString(h);}}
  catch{Dispose();throw;}
 }
 static string DevicePath(string id)=>@"\\?\SWD#MMDEVAPI#"+id+@"#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
 string? Read(uint pid,int role){
  IntPtr h=IntPtr.Zero;
  try{Marshal.ThrowExceptionForHR(Slot<GetEndpoint>(26)(factory,pid,0,role,out h));
   if(h==IntPtr.Zero)return null;var ptr=WindowsGetStringRawBuffer(h,out var size);return Marshal.PtrToStringUni(ptr,(int)size);}
  finally{if(h!=IntPtr.Zero)WindowsDeleteString(h);}
 }
 public void Assign(int pid,string id,Action verifyLive){
  string target=DevicePath(id);
  var h=HString(target);
  try{
   // Console and multimedia only; microphone/communications are never changed.
   foreach(int role in new[]{0,1}){
    verifyLive();
    // An unset policy may return an HRESULT; setting the explicitly selected rule is still allowed.
    string? current=null;try{current=Read((uint)pid,role);}catch(COMException){}
    if(!string.Equals(current,target,StringComparison.OrdinalIgnoreCase)){
     verifyLive();Marshal.ThrowExceptionForHR(Slot<SetEndpoint>(25)(factory,(uint)pid,0,role,h));
    }
    if(!string.Equals(Read((uint)pid,role),target,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Windows did not confirm the requested output.");
   }
  }finally{WindowsDeleteString(h);}
 }
 public void Dispose(){if(factory!=IntPtr.Zero){Marshal.Release(factory);factory=IntPtr.Zero;}if(initialized){RoUninitialize();initialized=false;}}
}
