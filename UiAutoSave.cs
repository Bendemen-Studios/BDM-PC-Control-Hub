namespace Bdm;
public partial class MainWindow {
 void RunTransientSettings(System.Action action){using var pause=PausePreferenceWrites();action();}
}
