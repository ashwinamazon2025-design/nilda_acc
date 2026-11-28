using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
namespace NildaAccounting;
public partial class MainWindow {
[DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
void EnableNativeDarkTitleBar(){if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,17763))return;try{var hwnd=new WindowInteropHelper(this).Handle;int enabled=IsLightTheme?0:1;if(DwmSetWindowAttribute(hwnd,20,ref enabled,sizeof(int))!=0)DwmSetWindowAttribute(hwnd,19,ref enabled,sizeof(int));}catch{/* System title bar remains usable. */}}
void ReportFailure(string page,Exception ex){Status.Text="Could not complete "+page;try{var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NILDA","Accounting","Logs");Directory.CreateDirectory(dir);var path=Path.Combine(dir,"errors.log");if(File.Exists(path)&&new FileInfo(path).Length>1024*1024)File.Move(path,path+".old",true);File.AppendAllText(path,DateTime.Now.ToString("O")+" | "+page+" | "+ex.GetType().Name+Environment.NewLine+ex.StackTrace+Environment.NewLine);}catch{}MessageBox.Show(ex.Message,"NILDA Accounting · "+page,MessageBoxButton.OK,MessageBoxImage.Warning);}
void ShowLoadError(string page,Exception ex){var p=new StackPanel{Margin=new Thickness(18)};p.Children.Add(new TextBlock{Text="Unable to open "+page,FontSize=24,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});p.Children.Add(new TextBlock{Text=ex.Message,Foreground=Brush("#FFB5AB"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,12)});var buttons=new WrapPanel();buttons.Children.Add(ActionButton("Retry",()=>Show(page)));buttons.Children.Add(ActionButton("Dashboard",()=>Show("Dashboard")));buttons.Children.Add(ActionButton("Copy error details",()=>Clipboard.SetText(page+" | "+ex.GetType().Name+" | "+ex.Message)));p.Children.Add(buttons);Body.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};}
}