using System.Security.Principal;
namespace Bdm;
internal static class AdminLaunch {
 internal static bool Elevated {
  get { try { using var identity=WindowsIdentity.GetCurrent(); return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator); } catch { return false; } }
 }
}
public partial class MainWindow {
 void InitializeAdminLaunch()=>CoolingAdminState.Text="Administrator active";
}
