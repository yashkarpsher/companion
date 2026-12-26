using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

// Главное окно: узкая полоска значков слева, строка заголовка сверху, раздел под ней.
public partial class Companion {
 public const double DefaultWidth=720,DefaultHeight=480;
 static readonly string[] SectionKeys={"timers","tasks","notes","finance","calculator","browser"};
 static readonly string[] SectionNames={"Таймеры","Дела","Заметки","Финансы","Калькулятор","Браузер"};
 static readonly string[] SectionIcons={"clock","check","notes","finance","calculator","globe"};
 bool workspaceInstalled;Grid workspaceContent,workspacePages;StackPanel workspaceNav,gamesPanel;ScrollViewer workspaceGames;
 string workspaceMode="overview",workspaceBeforeSettings="overview";TextBlock pageTitle,pageClock;
 readonly Dictionary<string,Button> workspaceButtons=new Dictionary<string,Button>();
 Border toast;DockPanel toastRow;DispatcherTimer toastTimer;

 void BuildDashboard(){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("CompanionTheme"))Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
  var work=SystemParameters.WorkArea;Width=Math.Min(work.Width-20,Saved(data.WindowWidth,DefaultWidth,410));Height=Math.Min(work.Height-20,Saved(data.WindowHeight,DefaultHeight,350));normalWidth=Width;normalHeight=Height;
  frame=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),ClipToBounds=true};Resource(frame,Border.BackgroundProperty,"Bg");Resource(frame,Border.BorderBrushProperty,"FrameLine");Content=frame;frame.Child=root;root.Children.Add(wallpaper);root.SizeChanged+=(s,e)=>UpdateNeonClip();
  normalLayout=new Grid();normalLayout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(48)});normalLayout.ColumnDefinitions.Add(new ColumnDefinition());root.Children.Add(normalLayout);
  BuildRail();
  workspaceContent=new Grid();workspaceContent.RowDefinitions.Add(new RowDefinition{Height=new GridLength(42)});workspaceContent.RowDefinitions.Add(new RowDefinition());Grid.SetColumn(workspaceContent,1);normalLayout.Children.Add(workspaceContent);
  BuildTopBar();
  workspacePages=new Grid{Margin=new Thickness(16,14,8,0)};Grid.SetRow(workspacePages,1);workspaceContent.Children.Add(workspacePages);
  tabs=new TabControl{Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0)};Resource(tabs,Control.ForegroundProperty,"Text");tabs.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TabControl'><Grid><TabPanel IsItemsHost='True' Height='0' VerticalAlignment='Top' ClipToBounds='True' Opacity='0' IsHitTestVisible='False'/><ContentPresenter x:Name='PART_SelectedContentHost' ContentSource='SelectedContent'/></Grid></ControlTemplate>");workspacePages.Children.Add(tabs);
  TimerTab();TasksTab();NotesTab();FinanceTab();CalculatorTab();BrowserTab();DesignTab();tabs.SelectedIndex=0;
  BuildToast();BuildTodayPage();BuildPricePage();
  gamesPanel=Stack();workspaceGames=PageScroll(gamesPanel);workspaceGames.Visibility=Visibility.Collapsed;workspacePages.Children.Add(workspaceGames);gamesPanel.SizeChanged+=(s,e)=>{if(arcadeTiles!=null)arcadeTiles.Columns=Math.Max(1,Math.Min(5,(int)(e.NewSize.Width/195)));};
  BuildMini();BuildArcade();BuildCardGames();BuildPigGame();BuildGameOrderControls();InstallGameCovers();BuildHelp();InstallUndo();CompanionWindowDrag.Attach(this,()=>gameInputLocked);
  workspaceContent.PreviewMouseWheel+=ScrollMainWheel;PreviewKeyDown+=ShellKeys;workspaceInstalled=true;ApplyWorkspaceVisibility();
 }
 static double Saved(double? value,double normal,double min){return value.HasValue&&!Double.IsNaN(value.Value)&&value.Value>=min&&value.Value<=10000?value.Value:normal;}
 ScrollViewer PageScroll(UIElement body){return new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,8,14)};}

 // ---- Полоска значков ----
 void BuildRail(){
  var side=new DockPanel{Margin=new Thickness(6,6,5,6)};var strip=new Border{Child=side,BorderThickness=new Thickness(0)};Resource(strip,Border.BackgroundProperty,"NavBg");normalLayout.Children.Add(strip);
  var settings=RailButton("settings","Настройки","settings",ShowDesign);settings.Margin=new Thickness(0);DockPanel.SetDock(settings,Dock.Bottom);side.Children.Add(settings);
  workspaceNav=Stack();side.Children.Add(new ScrollViewer{Content=workspaceNav,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  RailButton("overview","Сегодня","home",ShowWorkspaceOverview);RailButton("prices","Цены","price",ShowWorkspacePrices);
  for(int i=0;i<SectionKeys.Length;i++){int index=i;AttachRailReorder(RailButton(SectionKeys[i],SectionNames[i],SectionIcons[i],()=>OpenSectionDialog(index)),SectionKeys[i]);}
  RailButton("games","Мини-игры","game",ShowWorkspaceGames);ApplySectionOrder();
 }
 Button RailButton(string key,string label,string icon,Action action){
  var b=Btn("",action);b.Content=Glyph(icon,19,"Muted");b.Width=36;b.Height=36;b.MinHeight=36;b.Padding=new Thickness(0);b.Margin=new Thickness(0,0,0,3);b.Background=Brushes.Transparent;Resource(b,Control.TemplateProperty,"QuietButton");b.HorizontalAlignment=HorizontalAlignment.Center;b.ToolTip=label;ToolTipService.SetPlacement(b,System.Windows.Controls.Primitives.PlacementMode.Right);ToolTipService.SetInitialShowDelay(b,250);AutomationProperties.SetName(b,label);workspaceButtons[key]=b;return b;
 }
 void UpdateWorkspaceNav(){
  string selected=designing?"settings":workspaceMode=="section"?SectionKeys[Math.Max(0,tabs.SelectedIndex)]:workspaceMode;
  foreach(var item in workspaceButtons){bool active=item.Key==selected;if(active)Resource(item.Value,Control.BackgroundProperty,"SelectedTab");else item.Value.Background=Brushes.Transparent;Resource((FrameworkElement)item.Value.Content,CompanionGlyph.InkProperty,active?"Accent":"Muted");}
 }

 // ---- Строка заголовка ----
 void BuildTopBar(){
  var bar=new DockPanel{Margin=new Thickness(16,0,6,0),LastChildFill=false};var line=new Border{Child=bar,BorderThickness=new Thickness(0,0,0,1)};Resource(line,Border.BorderBrushProperty,"Line");workspaceContent.Children.Add(line);
  pageTitle=Bold("Сегодня",14);bar.Children.Add(pageTitle);
  var exit=IconBtn("exit",RequestExit,"Полностью выйти из приложения");var minimize=IconBtn("minus",()=>Hide(),"Свернуть в трей - таймеры продолжаются");var mini=IconBtn("mini",()=>SetCompact(true),"Мини-режим");
  foreach(var b in new[]{exit,minimize,mini}){b.Width=32;b.Height=30;DockPanel.SetDock(b,Dock.Right);bar.Children.Add(b);}
  pageClock=Digits("",12,"Muted");pageClock.FontWeight=FontWeights.Normal;pageClock.Margin=new Thickness(0,0,8,0);DockPanel.SetDock(pageClock,Dock.Right);bar.Children.Add(pageClock);
 }

 // ---- Сообщения: всплывают внизу и сами исчезают ----
 void BuildToast(){
  feedback=Text("",12);feedback.Margin=new Thickness(0);feedback.VerticalAlignment=VerticalAlignment.Center;toastRow=new DockPanel();toastRow.Children.Add(feedback);
  toast=new Border{Child=toastRow,CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),Padding=new Thickness(12,8,12,8),Margin=new Thickness(16,0,16,12),VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,Visibility=Visibility.Collapsed};Resource(toast,Border.BackgroundProperty,"DockBg");Resource(toast,Border.BorderBrushProperty,"AccentLine");Panel.SetZIndex(toast,40);Grid.SetRow(toast,1);workspaceContent.Children.Add(toast);
  toast.MouseLeftButtonUp+=(s,e)=>HideToast();toastTimer=new DispatcherTimer();toastTimer.Tick+=(s,e)=>HideToast();Closed+=(s,e)=>toastTimer.Stop();
 }
 void HideToast(){toastTimer.Stop();toast.Visibility=Visibility.Collapsed;}
 void Say(string message){
  feedback.Text=message;if(miniPanelFeedback!=null){miniPanelFeedback.Text=message;miniPanelFeedback.Visibility=Visibility.Visible;}
  if(toast==null||String.IsNullOrEmpty(message))return;toast.Visibility=Visibility.Visible;toast.Opacity=.3;Animate(toast,1,140);toastTimer.Stop();toastTimer.Interval=TimeSpan.FromSeconds(undoAction!=null?15:Math.Min(12,4+message.Length/25.0));toastTimer.Start();
 }

 // ---- Переходы ----
 void ApplyWorkspaceVisibility(){
  if(!workspaceInstalled)return;Func<bool,Visibility> show=on=>on?Visibility.Visible:Visibility.Collapsed;
  todayPage.Visibility=show(!designing&&workspaceMode=="overview");workspacePrices.Visibility=show(!designing&&workspaceMode=="prices");workspaceGames.Visibility=show(!designing&&workspaceMode=="games");settingsPage.Visibility=show(designing);tabs.Visibility=show(!designing&&workspaceMode=="section");
  pageTitle.Text=designing?"Настройки":workspaceMode=="overview"?"Сегодня":workspaceMode=="games"?"Мини-игры":workspaceMode=="prices"?"Цены":SectionNames[Math.Max(0,tabs.SelectedIndex)];UpdateWorkspaceNav();
 }
 void GoTo(string mode){FlushNote();CloseCardGames();CloseHelp();CloseArcade();if(compact)SetCompact(false);designing=false;workspaceMode=mode;ApplyWorkspaceVisibility();}
 void OpenSectionDialog(int section){if(compact){OpenMiniSection(section);return;}OpenWorkspaceSection(section);}
 void OpenWorkspaceSection(int section){if(section<0||section>=tabs.Items.Count)return;tabs.SelectedIndex=section;GoTo("section");var page=((TabItem)tabs.SelectedItem).Content as UIElement;if(page!=null){page.Opacity=.6;Animate(page,1,140);}}
 void ShowWorkspaceOverview(){GoTo("overview");todayPage.ScrollToTop();}
 void ShowWorkspaceGames(){GoTo("games");workspaceGames.ScrollToTop();}
 void ShowDesign(){
  if(compact){OpenMiniSettings();return;}bool open=!designing;if(open)workspaceBeforeSettings=workspaceMode;
  GoTo(open?workspaceMode:workspaceBeforeSettings);if(!open)return;designing=true;ApplyWorkspaceVisibility();settingsPage.Opacity=.6;Animate(settingsPage,1,140);
 }
 // Esc закрывает раздел и возвращает на главную.
 void ShellKeys(object sender,KeyEventArgs e){
  if(e.Key!=Key.Escape||e.Handled||compact||helpOpen||arcadeOpen||cardGameOpen||EscapeBelongsToField())return;
  if(designing){e.Handled=true;ShowDesign();}else if(workspaceMode=="prices"&&MarketDetailOpen){e.Handled=true;CloseMarketRow();}else if(workspaceMode!="overview"){e.Handled=true;ShowWorkspaceOverview();}
 }

 // ---- Порядок разделов: перетащить значок, Alt + стрелки или правая кнопка ----
 Button railSource,railTarget;Point railStart;bool railDragging;
 static readonly string[] DefaultSectionOrder={"timers","tasks","notes","finance","calculator","browser"};
 public static List<string> NormalizeSectionOrder(IEnumerable<string> saved){
  var order=new List<string>();if(saved!=null)foreach(string key in saved)if(SectionKeys.Contains(key)&&!order.Contains(key))order.Add(key);
  foreach(string key in DefaultSectionOrder)if(!order.Contains(key))order.Add(key);return order;
 }
 public static List<string> MoveSectionInOrder(IEnumerable<string> saved,string source,string target){
  var order=NormalizeSectionOrder(saved);int to=order.IndexOf(target);if(to>=0&&source!=target&&order.Remove(source))order.Insert(to,source);return order;
 }
 void ApplySectionOrder(){
  CancelRailDrag();data.SectionOrder=NormalizeSectionOrder(data.SectionOrder);workspaceNav.Children.Clear();workspaceNav.Children.Add(workspaceButtons["overview"]);workspaceNav.Children.Add(workspaceButtons["prices"]);
  foreach(var key in data.SectionOrder)workspaceNav.Children.Add(workspaceButtons[key]);workspaceNav.Children.Add(workspaceButtons["games"]);
 }
 void MoveSection(string source,string target){data.SectionOrder=MoveSectionInOrder(data.SectionOrder,source,target);ApplySectionOrder();Save();}
 void MoveSectionBy(string source,int distance){var order=NormalizeSectionOrder(data.SectionOrder);int from=order.IndexOf(source),to=Math.Max(0,Math.Min(order.Count-1,from+distance));if(from>=0&&to!=from)MoveSection(source,order[to]);}
 void CancelRailDrag(){var source=railSource;railSource=null;railDragging=false;if(railTarget!=null)railTarget.BorderBrush=Brushes.Transparent;railTarget=null;if(source!=null){source.Opacity=1;if(source.IsMouseCaptured)source.ReleaseMouseCapture();}}
 Button SectionAt(double y){return SectionKeys.Select(k=>workspaceButtons[k]).OrderBy(b=>Math.Abs(b.TranslatePoint(new Point(0,b.ActualHeight/2),workspaceNav).Y-y)).First();}
 void AttachRailReorder(Button button,string key){
  button.Tag=key;CompanionWindowDrag.SetReserved(button,true);
  button.PreviewMouseLeftButtonDown+=(s,e)=>{if(gameInputLocked)return;railSource=button;railDragging=false;railStart=e.GetPosition(workspaceNav);};
  button.PreviewMouseMove+=(s,e)=>{
   if(railSource!=button)return;if(e.LeftButton!=MouseButtonState.Pressed){CancelRailDrag();return;}
   var at=e.GetPosition(workspaceNav);if(!railDragging&&Math.Abs(at.Y-railStart.Y)<8)return;railDragging=true;button.Opacity=.5;
   var next=SectionAt(at.Y);if(next!=railTarget){if(railTarget!=null)railTarget.BorderBrush=Brushes.Transparent;railTarget=next;if(next!=button)Resource(next,Control.BorderBrushProperty,"Accent");}
  };
  button.PreviewMouseLeftButtonUp+=(s,e)=>{
   if(railSource!=button)return;bool moved=railDragging;var target=railTarget;if(!moved){railSource=null;return;}CancelRailDrag();e.Handled=true;if(target!=null&&target!=button)MoveSection(key,(string)target.Tag);
  };
  button.LostMouseCapture+=(s,e)=>{if(railSource==button)CancelRailDrag();};
  button.PreviewKeyDown+=(s,e)=>{if((Keyboard.Modifiers&ModifierKeys.Alt)==0)return;var pressed=e.Key==Key.System?e.SystemKey:e.Key;int step=pressed==Key.Up?-1:pressed==Key.Down?1:0;if(step==0)return;e.Handled=true;MoveSectionBy(key,step);button.Focus();};
  button.MouseRightButtonUp+=(s,e)=>{e.Handled=true;var menu=CreateMiniMenu();AddMiniMenu(menu,"Поднять выше",()=>MoveSectionBy(key,-1));AddMiniMenu(menu,"Опустить ниже",()=>MoveSectionBy(key,1));AddMiniMenu(menu,"Вернуть обычный порядок",()=>{data.SectionOrder=null;ApplySectionOrder();Save();});menu.PlacementTarget=button;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Right;menu.IsOpen=true;};
 }
}
