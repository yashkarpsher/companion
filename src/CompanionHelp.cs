using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public partial class Companion {
 Grid helpLayer;Border helpSurface;TextBlock helpHeading,helpStep;StackPanel helpBody;ScrollViewer helpScroll;
 Button helpBack,helpNext,helpSkip;bool helpOpen,helpTutorial;int helpIndex,helpGeneration;
 const int TutorialSteps=5;
 void BuildHelp(){
  helpLayer=new Grid{Visibility=Visibility.Collapsed,Background=Brushes.Transparent};Panel.SetZIndex(helpLayer,90);root.Children.Add(helpLayer);
  var shade=new Border{Background=Brush("#C0000000")};CompanionWindowDrag.SetReserved(shade,true);shade.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;CloseHelp();};helpLayer.Children.Add(shade);
  helpSurface=new Border{CornerRadius=new CornerRadius(10),Padding=new Thickness(18,14,18,10),BorderThickness=new Thickness(1),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};Resource(helpSurface,Border.BackgroundProperty,"DockBg");Resource(helpSurface,Border.BorderBrushProperty,"Line");helpLayer.Children.Add(helpSurface);KeyboardNavigation.SetTabNavigation(helpSurface,KeyboardNavigationMode.Cycle);
  var layout=new Grid();layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});layout.RowDefinitions.Add(new RowDefinition());layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});helpSurface.Child=layout;
  helpStep=Text("",11,"Accent");layout.Children.Add(helpStep);helpHeading=Text("",17);Grid.SetRow(helpHeading,1);layout.Children.Add(helpHeading);
  helpBody=Stack();helpScroll=new ScrollViewer{Content=helpBody,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,4,8,8)};Grid.SetRow(helpScroll,2);layout.Children.Add(helpScroll);
  var actions=new WrapPanel{Margin=new Thickness(0,8,0,0)};helpBack=Btn("Назад",()=>ChangeHelpStep(-1));helpNext=Btn("Далее",()=>{if(helpIndex==TutorialSteps-1)CloseHelp();else ChangeHelpStep(1);},true);helpSkip=Btn("Пропустить",()=>CloseHelp());actions.Children.Add(helpBack);actions.Children.Add(helpNext);actions.Children.Add(helpSkip);Grid.SetRow(actions,3);layout.Children.Add(actions);
  root.SizeChanged+=(s,e)=>SizeHelp();helpLayer.PreviewMouseWheel+=ScrollMainWheel;
  PreviewKeyDown+=(s,e)=>{if(helpOpen&&e.Key==Key.Escape){e.Handled=true;CloseHelp();}};
  Loaded+=(s,e)=>Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,(Action)(()=>{if(!data.TutorialSeen&&IsVisible&&!startupSplashPending)OpenTutorial();}));
 }
 void SizeHelp(){if(helpSurface==null)return;helpSurface.Width=Math.Max(1,Math.Min(600,(root.ActualWidth>0?root.ActualWidth:Width)-24));helpSurface.Height=Math.Max(1,Math.Min(helpTutorial?430:640,(root.ActualHeight>0?root.ActualHeight:Height)-24));}
 void ShowHelp(){CloseCardGames();
  if(compact)SetCompact(false);CloseArcade();helpOpen=true;helpGeneration++;SizeHelp();helpLayer.Visibility=Visibility.Visible;helpLayer.IsHitTestVisible=true;helpLayer.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(180)));var shift=new TranslateTransform(0,8);helpSurface.RenderTransform=shift;shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(180)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});helpNext.Focus();
 }
 void OpenTutorial(){helpTutorial=true;helpIndex=0;RenderHelpStep();ShowHelp();}
 void ChangeHelpStep(int direction){helpIndex=Math.Max(0,Math.Min(TutorialSteps-1,helpIndex+direction));RenderHelpStep();}
 void HelpPoint(string icon,string message){var row=new DockPanel{Margin=new Thickness(0,0,0,10)};var glyph=Glyph(icon,18,"Accent");glyph.Margin=new Thickness(0,0,12,0);glyph.VerticalAlignment=VerticalAlignment.Top;row.Children.Add(glyph);var text=Text(message,13);text.Margin=new Thickness(0);text.FontWeight=FontWeights.Normal;row.Children.Add(text);helpBody.Children.Add(row);}
 void HelpText(string message,string color="Text"){var text=Text(message,13,color);text.FontWeight=FontWeights.Normal;text.Margin=new Thickness(0,0,0,12);helpBody.Children.Add(text);}
 void RenderHelpStep(){
  helpHeading.Text=new[]{"Главное окно","Цены маркетплейса","Мышь - игре, помощник - рядом","Мини-режим и виджеты","Браузер поверх игры"}[helpIndex];helpStep.Text=(helpIndex+1)+" из "+TutorialSteps;helpBody.Children.Clear();
  switch(helpIndex){
   case 0:
    HelpText("Слева значки всех разделов. Наведи мышь, чтобы увидеть название. Значки можно перетаскивать.");HelpPoint("home","«Сегодня»: таймеры, дела, деньги и заметки на одной странице.");HelpPoint("search","В строке сверху можно найти цену предмета или сразу создать таймер, дело или заметку.");HelpPoint("minus","Прячет окно к часам. Таймеры идут дальше.");HelpPoint("exit","Закрывает программу совсем, уведомлений после этого не будет.");HelpPoint("settings","Цвет, прозрачность, горячие клавиши и резервная копия.");break;
   case 1:
    HelpText("Сколько стоит вещь на твоём сервере и растёт ли её цена.");HelpPoint("snip","Нажми "+PriceBinding+" в игре и обведи название предмета мышкой.");HelpPoint("price","Или открой раздел «Цены»: там весь маркетплейс с поиском, фильтрами и статистикой.");HelpPoint("globe","Выбери сервер, мужскую или женскую одежду один раз, Companion запомнит.");HelpPoint("star","Звёздочка добавляет предмет в избранное, а в карточке одежды можно выбрать цвет.");HelpText("Данные берутся с сайта Fletcher Wiki.","Muted");break;
   case 2:
    HelpText("В самой игре включи «Оконный» режим или «Окно без рамки», иначе окна не будет видно.");HelpPoint("game",InputBinding+" - мышь проходит сквозь помощника в игру. Ещё раз - возвращается к окнам.");HelpPoint("home",ShowBinding+" - показать или скрыть главное окно.");HelpPoint("notes",QuickBinding+" - быстрая заметка, не выходя из игры.");HelpText("Все сочетания можно поменять: настройки, «Игра и клавиши».","Muted");break;
   case 3:
    HelpPoint("mini","Маленькое окно с часами, таймерами и делами. Размер меняется за край.");HelpPoint("widget","Отдельное окошко для одного таймера, дела или заметки. Таких может быть несколько.");HelpText("Окна двигаются за любое свободное место. Кнопки виджета появляются при наведении.","Muted");break;
   case 4:
    HelpText("Смотри видео или читай сайт прямо во время игры. Реклама блокируется сама.");HelpPoint("globe","Раздел «Браузер» открывает окно. Там можно сразу выбрать YouTube или вписать адрес.");HelpPoint("game","«Мышь в игру»: играй, а видео идёт поверх. Вернуть мышь: "+InputBinding+".");HelpPoint("snip","«Скрыть панели»: останется только сайт. Вернуть кнопки: F11 или наведи мышь на край окна.");HelpPoint("more","В меню - закладки, история и блокировка рекламы.");break;
  }
  helpBack.Visibility=helpIndex==0?Visibility.Collapsed:Visibility.Visible;helpNext.Content=helpIndex==TutorialSteps-1?"Готово":"Далее";helpNext.Visibility=helpSkip.Visibility=Visibility.Visible;helpSkip.Content="Пропустить";helpScroll.ScrollToTop();
 }
 string ReadProgramReadme(){
  try{var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Прочитай меня.txt");if(File.Exists(file)&&new FileInfo(file).Length<=1000000)return File.ReadAllText(file,Encoding.UTF8);}catch(IOException){}catch(UnauthorizedAccessException){}
  using(var stream=GetType().Assembly.GetManifestResourceStream("CompanionReadme")){if(stream!=null)using(var reader=new StreamReader(stream,Encoding.UTF8))return reader.ReadToEnd();}
  return "Companion - таймеры, дела, заметки, финансы, калькулятор и браузер. Инструкция находится в файле «Прочитай меня.txt» рядом с программой.";
 }
 void OpenAbout(){
  helpTutorial=false;helpHeading.Text="О программе";helpStep.Text="Версия "+GetType().Assembly.GetName().Version.ToString(3);helpBody.Children.Clear();helpBody.Children.Add(Text("Помощник для игр, работы и повседневных дел",13));helpBody.Children.Add(Text("Companion можно использовать с Majestic RP, другими играми и без запущенной игры.",13,"Muted"));helpBody.Children.Add(Card(Text("Для отображения поверх игры выбери в настройках самой игры «Оконный» режим или «Окно без рамки».",13)));
  helpBody.Children.Add(new WrapPanel{Children={Btn("Пройти обучение",OpenTutorial,true),Btn("О создателе",OpenCreator)}});helpBody.Children.Add(Text("Инструкция из файла «Прочитай меня.txt»",12,"Muted"));var instruction=Text(ReadProgramReadme(),13);instruction.FontWeight=FontWeights.Normal;helpBody.Children.Add(instruction);
  helpBack.Visibility=helpNext.Visibility=Visibility.Collapsed;helpSkip.Content="Назад";helpScroll.ScrollToTop();ShowHelp();helpSkip.Focus();
 }
 void CloseHelp(){
  if(helpLayer==null||!helpOpen)return;if(helpTutorial){data.TutorialSeen=true;Save();}helpOpen=false;helpLayer.IsHitTestVisible=false;int generation=++helpGeneration;var fade=new DoubleAnimation(0,TimeSpan.FromMilliseconds(140));fade.Completed+=(s,e)=>{if(generation==helpGeneration&&!helpOpen)helpLayer.Visibility=Visibility.Collapsed;};helpLayer.BeginAnimation(OpacityProperty,fade);
 }
}
