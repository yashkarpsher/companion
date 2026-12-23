using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// Стартовая страница новой вкладки и короткие сообщения поверх сайта.
public partial class CompanionBrowserWindow {
 ScrollViewer startView;TextBox startSearch;Border notice;DispatcherTimer noticeTimer;string gameHotkey="";
 public string GameHotkey {get{return gameHotkey;}set{gameHotkey=value??"";UpdateHotkeyHint();if(current!=null&&current.Start)ShowStart();}}
 void UpdateHotkeyHint(){footerHint.Text=(gameHotkey.Length>0?gameHotkey+" - мышь в игру и обратно   ·   ":"")+"F11 - скрыть панели";gameButton.ToolTip=BrowserHint("Мышь пройдёт сквозь браузер в игру, видео продолжит идти."+(gameHotkey.Length>0?" Вернуть мышь: "+gameHotkey:""));}
 void ShowStart(){
  HideStart();var body=new StackPanel{MaxWidth=560,Margin=new Thickness(24,34,24,24)};
  var title=Text("Что открыть?",18,"Text");title.FontWeight=FontWeights.SemiBold;title.Margin=new Thickness(0,0,0,12);body.Children.Add(title);
  var line=new DockPanel();var go=TextButton("Открыть",()=>{if(startSearch.Text.Trim().Length>0)Go(startSearch.Text);},"Открыть сайт или найти");go.Height=38;go.Margin=new Thickness(8,0,0,0);go.SetResourceReference(Control.BackgroundProperty,"AccentFill");go.SetResourceReference(Control.ForegroundProperty,"AccentText");DockPanel.SetDock(go,Dock.Right);line.Children.Add(go);
  startSearch=new TextBox{Tag="Адрес сайта или что найти",FontSize=14,Height=38,Padding=new Thickness(10,8,10,8),BorderThickness=new Thickness(1),BorderBrush=Brushes.Transparent,MaxLength=8192};startSearch.SetResourceReference(Control.BackgroundProperty,"Field");startSearch.SetResourceReference(Control.ForegroundProperty,"Text");System.Windows.Automation.AutomationProperties.SetName(startSearch,"Адрес сайта или что найти");startSearch.KeyDown+=(s,e)=>{if(e.Key==Key.Enter&&startSearch.Text.Trim().Length>0){e.Handled=true;Go(startSearch.Text);}};line.Children.Add(startSearch);body.Children.Add(line);
  var sites=new WrapPanel{Margin=new Thickness(0,10,0,0)};
  Action<string,string> site=(name,url)=>{var b=TextButton(name,()=>Go(url),"Открыть "+name);b.Height=34;b.Margin=new Thickness(0,0,8,8);b.SetResourceReference(Control.BackgroundProperty,"Field");sites.Children.Add(b);};
  site("YouTube","https://www.youtube.com/");site("Fletcher Wiki","https://fletcher-wiki.com/");site(HomeProvider=="yandex"?"Яндекс":"Google",HomeUrl(HomeProvider));body.Children.Add(sites);
  var saved=library.Find(false,"").Take(6).ToList();
  if(saved.Count>0){
   body.Children.Add(StartHeading("Закладки"));
   foreach(var entry in saved){var item=entry;var open=TextButton("",()=>Go(item.Url),"Открыть "+item.Title);var name=Text(item.Title,13,"Text");name.TextTrimming=TextTrimming.CharacterEllipsis;open.Content=name;open.FontWeight=FontWeights.Normal;open.HorizontalContentAlignment=HorizontalAlignment.Stretch;open.Height=32;open.Padding=new Thickness(8,0,8,0);open.Margin=new Thickness(-8,0,0,0);open.ToolTip=BrowserHint(item.Url);body.Children.Add(open);}
  }
  body.Children.Add(StartHeading("Как пользоваться вместе с игрой"));
  StartHint(body,"game","«Мышь в игру»: играй, а видео идёт поверх."+(gameHotkey.Length>0?" Вернуть мышь: "+gameHotkey+".":""));
  StartHint(body,"hide","«Скрыть панели»: останется только сайт. Вернуть кнопки: F11 или наведи мышь на край окна.");
  StartHint(body,"star","Звёздочка в строке адреса сохраняет сайт в закладки.");
  startView=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};startView.SetResourceReference(Control.BackgroundProperty,"DockBg");
  if(libraryLayer==null)pageHost.Children.Add(startView);else pageHost.Children.Insert(pageHost.Children.IndexOf(libraryLayer),startView);
  Dispatcher.BeginInvoke(DispatcherPriority.Input,(Action)(()=>{if(startView!=null&&libraryLayer==null&&IsActive)startSearch.Focus();}));
 }
 void HideStart(){if(startView==null)return;pageHost.Children.Remove(startView);startView=null;}
 TextBlock StartHeading(string text){var t=Text(text,13,"Muted");t.Margin=new Thickness(0,20,0,8);return t;}
 void StartHint(Panel body,string icon,string text){var row=new DockPanel{Margin=new Thickness(0,0,0,9)};var glyph=ChromeIcon(icon);glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Accent");glyph.Margin=new Thickness(0,1,12,0);glyph.VerticalAlignment=VerticalAlignment.Top;row.Children.Add(glyph);var label=Text(text,13,"Text");label.TextWrapping=TextWrapping.Wrap;row.Children.Add(label);body.Children.Add(row);}

 void HideNotice(){if(noticeTimer!=null)noticeTimer.Stop();if(notice!=null)pageHost.Children.Remove(notice);notice=null;}
 // Сообщение внизу страницы: исчезает само и не мешает щелчкам.
 void ShowNotice(string text){
  if(notice!=null)pageHost.Children.Remove(notice);var label=Text(text,13,"Text");label.TextWrapping=TextWrapping.Wrap;
  notice=new Border{Child=label,CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),Padding=new Thickness(14,9,14,9),Margin=new Thickness(12,0,12,18),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false};notice.SetResourceReference(Border.BackgroundProperty,"DockBg");notice.SetResourceReference(Border.BorderBrushProperty,"AccentLine");Panel.SetZIndex(notice,5);pageHost.Children.Add(notice);
  if(noticeTimer==null){noticeTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};noticeTimer.Tick+=(s,e)=>HideNotice();Closed+=(s,e)=>noticeTimer.Stop();}noticeTimer.Stop();noticeTimer.Start();
 }
}
