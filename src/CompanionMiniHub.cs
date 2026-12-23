using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Windows.Markup;

public partial class Companion {
 StackPanel miniDashboard,miniActiveRows;TextBlock miniTime,miniDate;Border miniCurrentCard;
 string miniActiveSignature="";readonly Dictionary<Countdown,TextBlock> miniActiveClocks=new Dictionary<Countdown,TextBlock>();
 Window miniPanel;Grid miniPanelHost;TextBlock miniPanelFeedback;UIElement miniPanelContent;Panel miniPanelOriginalParent;int miniPanelOriginalIndex;Visibility miniPanelOriginalVisibility;
 ContextMenu CreateMiniMenu(){
  var menu=new ContextMenu{MinWidth=190,MaxHeight=Math.Max(150,SystemParameters.WorkArea.Height-24)};Resource(menu,Control.BackgroundProperty,"DockBg");Resource(menu,Control.ForegroundProperty,"Text");Resource(menu,Control.BorderBrushProperty,"Line");menu.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ContextMenu'><Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8' Padding='4'><ScrollViewer MaxHeight='{TemplateBinding MaxHeight}' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'><ItemsPresenter/></ScrollViewer></Border></ControlTemplate>");
  menu.Resources[typeof(MenuItem)]=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='MenuItem'><Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='FontSize' Value='12'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'><Border x:Name='item' CornerRadius='6' Padding='10,6' Background='Transparent'><ContentPresenter ContentSource='Header'/></Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='item' Property='Background' Value='{DynamicResource Field}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");return menu;
 }
 // Под картинкой на фоне мини-окну нужна тёмная подложка, на ровном фоне она лишняя.
 void ApplyMiniTransparency(){if(wallpaper==null||wallpaper.Source==null){Resources["MiniDim"]=Brushes.Transparent;return;}var bg=((SolidColorBrush)Resources["Bg"]).Color;Resources["MiniDim"]=WithAlpha(bg,(byte)Math.Round(200*data.Density));}
 // Когда окно почти прозрачное, цифры поверх игры читаются только с тенью.
 void SoftenMiniText(UIElement element){element.Effect=data.Density>=.7?null:new DropShadowEffect{Color=Colors.Black,BlurRadius=8,ShadowDepth=0,Opacity=.95,RenderingBias=RenderingBias.Performance};}
 void BuildMiniHub(){
  miniDashboard=new StackPanel{Width=MiniWide};var header=new DockPanel{Margin=new Thickness(0,0,0,4)};
  var more=IconBtn("more",OpenMiniMore,"Все инструменты");DockPanel.SetDock(more,Dock.Right);header.Children.Add(more);var expand=IconBtn("expand",()=>SetCompact(false),"Полное окно");DockPanel.SetDock(expand,Dock.Right);header.Children.Add(expand);
  miniTime=Digits("",18);header.Children.Add(miniTime);miniDate=OneLine("",11,"Muted");miniDate.Margin=new Thickness(9,2,0,0);header.Children.Add(miniDate);miniDashboard.Children.Add(header);
  var launch=new UniformGrid{Rows=1,Margin=new Thickness(0,0,0,6)};
  AddMiniLaunch(launch,"globe","Браузер",()=>Safe(()=>OpenBrowser(null)));AddMiniLaunch(launch,"clock","Таймеры",()=>OpenMiniSection(0));AddMiniLaunch(launch,"check","Дела",()=>OpenMiniSection(1));AddMiniLaunch(launch,"notes","Заметки",()=>OpenMiniSection(2));AddMiniLaunch(launch,"finance","Финансы",()=>OpenMiniSection(3));AddMiniLaunch(launch,"calculator","Калькулятор",()=>OpenMiniSection(4));miniDashboard.Children.Add(launch);
  // Цены маркетплейса: снимок названия на экране или поиск по названию.
  var prices=new DockPanel{Margin=new Thickness(0,0,0,6)};var find=IconBtn("search",()=>ShowPriceWindow(null,""),"Найти цену по названию");find.Width=34;find.Height=30;find.Margin=new Thickness(6,0,0,0);Resource(find,Control.BackgroundProperty,"Field");DockPanel.SetDock(find,Dock.Right);prices.Children.Add(find);
  var snap=IconTextBtn("snip","Цена с экрана",()=>Safe(StartPriceCheckFromMain));snap.MinHeight=30;snap.Padding=new Thickness(8,3,8,3);snap.Margin=new Thickness(0);snap.ToolTip="Обвести название предмета на экране ("+PriceBinding+" - то же из игры)";prices.Children.Add(snap);miniDashboard.Children.Add(prices);
  var line=new DockPanel();miniActions.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(miniActions,Dock.Right);line.Children.Add(miniActions);line.Children.Add(new ScrollViewer{Content=miniBody,MaxHeight=92,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  miniCurrentCard=new Border{Child=line,Padding=new Thickness(10,6,6,6),Margin=new Thickness(0,0,0,4),CornerRadius=new CornerRadius(7)};Resource(miniCurrentCard,Border.BackgroundProperty,"Field");miniDashboard.Children.Add(miniCurrentCard);
  miniActiveRows=Stack();miniDashboard.Children.Add(new ScrollViewer{Content=miniActiveRows,MaxHeight=125,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  var backdrop=new Border{Padding=new Thickness(9),Child=miniDashboard};Resource(backdrop,Border.BackgroundProperty,"MiniDim");miniViewport.Child=backdrop;
  Closed+=(s,e)=>CloseMiniPanel();IsVisibleChanged+=(s,e)=>{if(!IsVisible)CloseMiniPanel();};LocationChanged+=(s,e)=>{if(compact&&miniPanel!=null){var fit=PlaceMiniPanel(new Rect(base.Left,base.Top,Width,Height),CurrentWorkArea());miniPanel.Left=fit.Left;miniPanel.Top=fit.Top;}};
 }
 const double MiniWide=236;
 void AddMiniLaunch(Panel panel,string icon,string label,Action action){var b=IconBtn(icon,action,label);b.Width=Double.NaN;b.Height=30;((CompanionGlyph)b.Content).Width=((CompanionGlyph)b.Content).Height=18;panel.Children.Add(b);}
 void TickMiniHub(){
  if(!compact||miniDashboard==null)return;var now=DateTime.Now;miniTime.Text=now.ToString("HH:mm");miniDate.Text=now.ToString("ddd, d MMM",CultureInfo.GetCultureInfo("ru-RU"));SoftenMiniText(miniTime);
  bool any=MiniItems().Count>0;miniCurrentCard.Visibility=any?Visibility.Visible:Visibility.Collapsed;
  // Запись из рамки выше в списке не повторяем.
  var activeTimers=TimersInOrder().Where(t=>Left(t)>0&&t.Id!=data.MiniId).ToList();var activeTasks=data.Tasks.Where(t=>!t.Done&&t.Id!=data.MiniId).ToList();
  string signature=any+"/"+String.Join("|",activeTimers.Select(t=>t.Id+":"+t.Title+":"+(t.End==0)))+"/"+String.Join("|",activeTasks.Select(t=>t.Id+":"+t.Title));
  if(signature!=miniActiveSignature){miniActiveSignature=signature;miniActiveRows.Children.Clear();miniActiveClocks.Clear();
   foreach(var timer in activeTimers.Take(30)){var item=timer;var row=new DockPanel();row.Children.Add(IconBtn(TimerIcon(timer),()=>{ToggleTimer(item);TickMini();},TimerHint(timer)));var clock=Digits("",12);SoftenMiniText(clock);clock.Margin=new Thickness(8,0,2,0);DockPanel.SetDock(clock,Dock.Right);row.Children.Add(clock);miniActiveClocks[timer]=clock;var title=OneLine(timer.Title,12);title.Margin=new Thickness(4,0,0,0);row.Children.Add(LinkBtn(title,()=>SelectMiniRecord("timer",item.Id),timer.Title));miniActiveRows.Children.Add(ListRow(row,30));}
   foreach(var task in activeTasks.Take(30)){var item=task;var row=new DockPanel();var done=new CheckBox{Margin=new Thickness(5,0,10,0),VerticalAlignment=VerticalAlignment.Center,ToolTip="Готово"};System.Windows.Automation.AutomationProperties.SetName(done,"Готово: "+task.Title);OnCheck(done,on=>{item.Done=true;Save();RenderTasks();TickMini();});row.Children.Add(done);row.Children.Add(LinkBtn(OneLine(task.Title,12),()=>SelectMiniRecord("task",item.Id),task.Title));miniActiveRows.Children.Add(ListRow(row,30));}
   if(!any)miniActiveRows.Children.Add(Note("Здесь будут активные таймеры и дела."));
   if(activeTimers.Count>30||activeTasks.Count>30)miniActiveRows.Children.Add(LinkBtn(OneLine("Все записи",12,"Accent"),()=>OpenMiniSection(activeTimers.Count>30?0:1),"Открыть полный список записей"));
   Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{if(compact)SizeMiniToContent();}));
  }
  foreach(var pair in miniActiveClocks)pair.Value.Text=Clock(Left(pair.Key));
 }
 void SelectMiniRecord(string kind,string id){data.MiniKind=kind;data.MiniId=id;miniSignature="";Save();TickMini();}
 void OpenMiniMore(){var menu=CreateMiniMenu();
  AddMiniMenu(menu,"Полное меню",()=>SetCompact(false));AddMiniMenu(menu,"Браузер",()=>Safe(()=>OpenBrowser(null)));AddMiniMenu(menu,"Таймеры",()=>OpenMiniSection(0));AddMiniMenu(menu,"Дела",()=>OpenMiniSection(1));AddMiniMenu(menu,"Заметки",()=>OpenMiniSection(2));AddMiniMenu(menu,"Цели и финансы",()=>OpenMiniSection(3));AddMiniMenu(menu,"Калькулятор",()=>OpenMiniSection(4));AddMiniMenu(menu,"Цена по скриншоту",()=>Safe(StartPriceCheck));AddMiniMenu(menu,"Цена по названию",()=>ShowPriceWindow(null,""));AddMiniMenu(menu,"Настройки браузера",()=>OpenMiniSection(5));AddMiniMenu(menu,"Настройки",OpenMiniSettings);AddMiniMenu(menu,"О программе",()=>{var text=Text(ReadProgramReadme(),12);ShowMiniPanel(new ScrollViewer{Content=text,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"О программе");});AddMiniMenu(menu,"О создателе",()=>{var body=Stack();body.Children.Add(CreatorLink("TikTok","@rpsher_yasha",CreatorTikTokUrl));body.Children.Add(CreatorLink("Telegram","@yashkarp",CreatorTelegramUrl));body.Children.Add(CreatorLink("GitHub","Companion","https://github.com/"+CompanionUpdateCore.Repository));ShowMiniPanel(body,"О создателе");});AddMiniMenu(menu,"Выйти",RequestExit);menu.PlacementTarget=miniTime;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;}
 void OpenMiniSection(int section){
  if(!compact){OpenSectionDialog(section);return;}if(section<0||section>=tabs.Items.Count)return;
  CloseMiniPanel();tabs.SelectedIndex=section;ShowMiniPanel(tabs,SectionNames[section]);
  Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{if(miniPanel==null)return;TextBox input=section==0?timerInput:section==1?taskInput:section==2?noteTitle:section==3?amount:section==4?calculatorInput:null;if(input!=null){input.BringIntoView();input.Focus();}}));
 }
 void OpenMiniSettings(){if(!compact){ShowDesign();return;}ShowMiniPanel(settingsPage,"Настройки");}
 public static Rect PlaceMiniPanel(Rect widget,Rect area){double width=Math.Min(340,area.Width),height=Math.Min(460,area.Height);double x=widget.Right+8;if(x+width>area.Right)x=widget.Left-width-8;if(x<area.Left)x=Math.Max(area.Left,Math.Min(widget.Left,area.Right-width));double y=Math.Max(area.Top,Math.Min(widget.Top,area.Bottom-height));return new Rect(x,y,width,height);}
 void ShowMiniPanel(UIElement content,string title){
  CloseMiniPanel();if(gameInputLocked)SetGameInput(false);miniPanelContent=content;miniPanelOriginalParent=LogicalTreeHelper.GetParent(content) as Panel;miniPanelOriginalIndex=miniPanelOriginalParent==null?-1:miniPanelOriginalParent.Children.IndexOf(content);miniPanelOriginalVisibility=content.Visibility;
  if(miniPanelOriginalParent!=null)miniPanelOriginalParent.Children.Remove(content);content.Visibility=Visibility.Visible;
  var window=new Window{Title="Companion · "+title,Owner=this,Resources=Resources,FontFamily=FontFamily,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=data.Top,ShowInTaskbar=false,ResizeMode=ResizeMode.CanResizeWithGrip,MinWidth=280,MinHeight=260};miniPanel=window;CompanionResize.Attach(window);
  var layout=new Grid{Margin=new Thickness(12)};layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});layout.RowDefinitions.Add(new RowDefinition());layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});var header=new DockPanel{Margin=new Thickness(0,0,0,8)};var back=IconBtn("close",CloseMiniPanel,"Закрыть (Esc)");DockPanel.SetDock(back,Dock.Right);header.Children.Add(back);header.Children.Add(Bold(title,14));layout.Children.Add(header);
  miniPanelFeedback=Text("",11,"Accent");miniPanelFeedback.MaxHeight=45;miniPanelFeedback.Visibility=Visibility.Collapsed;Grid.SetRow(miniPanelFeedback,2);layout.Children.Add(miniPanelFeedback);
  miniPanelHost=new Grid();miniPanelHost.Children.Add(content);Grid.SetRow(miniPanelHost,1);layout.Children.Add(miniPanelHost);var border=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),Child=layout};Resource(border,Border.BackgroundProperty,"DockBg");Resource(border,Border.BorderBrushProperty,"Line");window.Content=border;
  window.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&!EscapeBelongsToField()){CloseMiniPanel();e.Handled=true;}else UndoKey(s,e);};window.PreviewMouseWheel+=ScrollMainWheel;CompanionWindowDrag.Attach(window,()=>gameInputLocked);
  window.Closed+=(s,e)=>{miniPanelHost.Children.Remove(content);if(miniPanelOriginalParent!=null&&!miniPanelOriginalParent.Children.Contains(content))miniPanelOriginalParent.Children.Insert(Math.Min(miniPanelOriginalIndex,miniPanelOriginalParent.Children.Count),content);content.Visibility=miniPanelOriginalVisibility;miniPanel=null;miniPanelContent=null;miniPanelHost=null;miniPanelFeedback=null;miniPanelOriginalParent=null;};
  var fit=PlaceMiniPanel(new Rect(base.Left,base.Top,Width,Height),CurrentWorkArea());window.Width=fit.Width;window.Height=fit.Height;window.Left=fit.Left;window.Top=fit.Top;window.Show();window.Activate();
 }
 void CloseMiniPanel(){if(miniPanel!=null)miniPanel.Close();}
}
