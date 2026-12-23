using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Media.Animation;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

public partial class Companion {
 CompanionBrowserWindow browserWindow;
 void BrowserTab(){
  var body=Stack();body.Children.Add(Section("Открыть поверх игры",true));
  body.Children.Add(new WrapPanel{Children={IconTextBtn("globe","Открыть браузер",()=>OpenBrowser(null),true),Btn("YouTube",()=>OpenBrowser("https://www.youtube.com/")),Btn("Fletcher Wiki",()=>OpenBrowser("https://fletcher-wiki.com/"))}});
  var google=Btn("Google",()=>{});var yandex=Btn("Яндекс",()=>{});
  Action refresh=()=>{bool useYandex=data.BrowserHome=="yandex";foreach(var pair in new[]{new{Button=google,On=!useYandex,Name="Google"},new{Button=yandex,On=useYandex,Name="Яндекс"}}){Resource(pair.Button,Control.BackgroundProperty,pair.On?"AccentFill":"Field");Resource(pair.Button,Control.ForegroundProperty,pair.On?"AccentText":"Text");System.Windows.Automation.AutomationProperties.SetName(pair.Button,pair.On?pair.Name+" - выбрано":pair.Name);}};
  Action<string> choose=provider=>{data.BrowserHome=provider;Save();if(browserWindow!=null)browserWindow.HomeProvider=provider;refresh();};
  google.Click+=(s,e)=>choose("google");yandex.Click+=(s,e)=>choose("yandex");refresh();body.Children.Add(Section("Чем искать"));body.Children.Add(Row(google,yandex));
  body.Children.Add(Section("Просмотр"));var play=Check("Продолжать видео, когда активна игра",data.BackgroundVideo??true,on=>{data.BackgroundVideo=on;Save();if(browserWindow!=null)browserWindow.BackgroundPlayback=on;});play.ToolTip="Страница остаётся активной, клавиатура остаётся игре";body.Children.Add(play);
  AdblockSettings(body);body.Children.Add(Section("Подсказка"));body.Children.Add(Note("«Мышь в игру» пропускает мышь сквозь браузер, видео продолжает идти. «Скрыть панели» оставляет только сайт, F11 возвращает кнопки."));
  Tab("Браузер",body);
 }
 void OpenBrowser(string destination){
  if(browserWindow==null){browserWindow=new CompanionBrowserWindow(Resources,Path.Combine(Folder,"browser"),data.BrowserHome,data.BrowserVolume??100,Adblock);browserWindow.BackgroundPlayback=data.BackgroundVideo??true;browserWindow.VolumeChanged+=value=>{data.BrowserVolume=value;Save();};browserWindow.RequestGameMode+=()=>Safe(()=>SetGameInput(true));browserWindow.Closed+=(s,e)=>browserWindow=null;}
  browserWindow.GameHotkey=InputBinding.ToString();browserWindow.Show();browserWindow.WindowState=WindowState.Normal;browserWindow.Activate();if(destination!=null)browserWindow.Go(destination);
 }
}

