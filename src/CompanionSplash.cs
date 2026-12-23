using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

public sealed class CompanionSplash : Window {
 public CompanionSplash(ResourceDictionary theme){
  Resources=theme;Title="Companion · Запуск";Width=300;Height=120;WindowStartupLocation=WindowStartupLocation.CenterScreen;WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;ShowActivated=false;Topmost=true;Opacity=0;FontFamily=new FontFamily("Segoe UI");
  var accent=(Brush)theme["Accent"];var logo=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  logo.Children.Add(new Path{Data=Geometry.Parse("M 4,24 L 27,1 M 24,5 A 12,12 0 1 1 5,24 A 12,12 0 0 1 24,5"),Width=30,Height=30,Stretch=Stretch.Uniform,Stroke=accent,StrokeThickness=2,Margin=new Thickness(0,0,12,0)});
  logo.Children.Add(new TextBlock{Text="Companion",FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=(Brush)theme["Text"],VerticalAlignment=VerticalAlignment.Center});
  Content=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),BorderBrush=(Brush)theme["FrameLine"],Background=(Brush)theme["DockBg"],Child=logo};
 }
 public async Task PlayAsync(){
  Show();BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(250)));
  await Task.Delay(800);
  BeginAnimation(OpacityProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(250)));
  await Task.Delay(250);Close();
 }
}

public partial class Companion {
 bool startupSplashPending;
 static void RunWithSplash(){
  try{
   TrimLog(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"startup.log"));Log("start");var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   app.DispatcherUnhandledException+=(s,e)=>{Log(e.Exception.ToString());MessageBox.Show("Не удалось выполнить действие: "+e.Exception.Message,"Majestic Companion");e.Handled=true;};
   // Construct hidden first: duplicate launches use the existing instance without a new splash.
   var main=new Companion();main.startupSplashPending=true;app.MainWindow=main;
   // Выключение Windows не должно ждать ответа на вопрос об активных таймерах.
   app.SessionEnding+=(s,e)=>{main.exiting=true;main.Save();};
   app.Startup+=async(s,e)=>{
    CompanionSplash splash=null;
    try{splash=new CompanionSplash(main.Resources);await splash.PlayAsync();}catch(Exception error){Log("splash: "+error);if(splash!=null&&splash.IsVisible)splash.Close();}
    main.startupSplashPending=false;if(main.exiting){app.Shutdown();return;}
    app.ShutdownMode=ShutdownMode.OnMainWindowClose;main.Show();main.Activate();
   };
   app.Run();
  }catch(Exception error){Log(error.ToString());MessageBox.Show("Не удалось запустить помощник: "+error.Message,"Majestic Companion");}
 }
}
