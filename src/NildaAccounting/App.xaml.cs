using System.Windows;
using System.Windows.Media.Animation;
namespace NildaAccounting;
public partial class App : Application {
protected override async void OnStartup(StartupEventArgs e){
base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
var splash=new SplashWindow();splash.Show();
try{await Task.Delay(650);var store=await Task.Run(()=>new AccountingStore());var main=new MainWindow(store);MainWindow=main;main.Opacity=0;main.Show();main.BeginAnimation(Window.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(280)));splash.Close();ShutdownMode=ShutdownMode.OnMainWindowClose;}
catch(Exception ex){splash.Close();MessageBox.Show(ex.Message,"NILDA Accounting · Database startup");Shutdown(1);}
}
}