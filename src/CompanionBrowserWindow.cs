using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Media.Animation;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

public partial class CompanionBrowserWindow : Window {
 sealed class BrowserPage {
  public WebView2CompositionControl View;public string Pending,Url,Title="Новая вкладка";public bool Start,Ready,Loading,Closed,Succeeded,FullScreen;
  public Border Tab;public TextBlock Caption;
 }
 readonly List<BrowserPage> pages=new List<BrowserPage>();BrowserPage current;
 readonly string userFolder;
 readonly CompanionBrowserLibrary library;
 readonly Grid layout=new Grid(),pageHost=new Grid(),navigation=new Grid();
 readonly StackPanel tabStrip=new StackPanel{Orientation=Orientation.Horizontal};
 readonly Border tabViewport;readonly TranslateTransform tabShift=new TranslateTransform();double tabOffset;
 readonly DockPanel titlebar;
 readonly Border windowFrame,bar,pageFrame;
 readonly TextBox address;
 readonly TextBlock status,footerHint;
 readonly Button back,forward,mute,hideButton,maximize,bookmarkButton,gameButton,menuButton;
 readonly Slider volumeSlider;readonly Button addPage;
 readonly CompanionInputGate inputGate;readonly CompanionAdblock adblock;Task adblockReady;
 readonly DispatcherTimer hoverRefresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)},audioRefresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)},volumeSave=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
 readonly StackPanel navButtons,navActions;
 Window controlsWindow;Grid floatingControls;DateTime lastControlsHover;Button compactMenuButton;bool draggingBrowser;
 Popup addressPopup;bool UseExternalChrome {get{return (ActualWidth>0?ActualWidth:Width)<720||(ActualHeight>0?ActualHeight:Height)<500;}}
 FrameworkElement browserDragGrip;Point dragScreenStart,dragWindowStart;Matrix dragFromDevice;Border moveHandle;
 CoreWebView2Environment browserEnvironment;Task<CoreWebView2Environment> environmentTask;
 bool disposed,viewMode,muted,backgroundPlayback=true;
 public string HomeProvider {get;set;}
 public event Action RequestGameMode;public event Action<double> VolumeChanged;
 public double Volume {get{return volumeSlider.Value;}set{volumeSlider.Value=CompanionBrowserAudio.Normalize(value);}}
 public bool InputLocked {get{return inputGate.Locked;}set{if(value){EndBrowserDrag();if(controlsWindow!=null)controlsWindow.Hide();if(menuButton.ContextMenu!=null)menuButton.ContextMenu.IsOpen=false;if(compactMenuButton!=null&&compactMenuButton.ContextMenu!=null)compactMenuButton.ContextMenu.IsOpen=false;CloseLibrary();}if(value){if(addressPopup!=null)addressPopup.IsOpen=false;}inputGate.Locked=value;if(value){LockEngine();ReleasePageHover();if(IsVisible)ShowNotice("Мышь в игре."+(gameHotkey.Length>0?" Вернуть её сюда: "+gameHotkey:""));}else{engineGate.Unlock();HideNotice();WakeCursor();}}}
 // Плеер прячет курсор, пока мышь стоит, а движок не всегда сообщает, что его пора вернуть,
 // и над страницей курсора не видно совсем. Поэтому после любого движения показываем его сами.
 DateTime cursorMoved;Point cursorAt;bool cursorForced;
 void PageCursor(object sender,QueryCursorEventArgs e){
  if(e.Cursor==null||e.Cursor.ToString()!="None"){cursorForced=false;return;}
  var at=e.GetPosition(this);if(at!=cursorAt){cursorAt=at;cursorMoved=DateTime.UtcNow;}
  cursorForced=(DateTime.UtcNow-cursorMoved).TotalSeconds<2.5;if(cursorForced){e.Cursor=Cursors.Arrow;e.Handled=true;}
 }
 void RestCursor(){if(cursorForced&&(DateTime.UtcNow-cursorMoved).TotalSeconds>=2.5){cursorForced=false;Mouse.UpdateCursor();}}
 void WakeCursor(){cursorMoved=DateTime.UtcNow;Dispatcher.BeginInvoke((Action)Mouse.UpdateCursor,DispatcherPriority.Input);}
 readonly CompanionEngineGate engineGate=new CompanionEngineGate();
 void LockEngine(){try{var page=pages.FirstOrDefault(x=>x.Ready&&!x.Closed);if(page!=null)engineGate.Lock(page.View.CoreWebView2.BrowserProcessId);}catch(InvalidOperationException){}catch(COMException){}}
 // Иначе страница продолжает считать, что курсор стоит на ссылке или на плеере.
 async void ReleasePageHover(){foreach(var page in pages.ToArray()){if(!page.Ready||page.Closed)continue;try{await page.View.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseMoved\",\"x\":-10,\"y\":-10}");}catch(Exception){}}}
 public bool BackgroundPlayback {get{return backgroundPlayback;}set{backgroundPlayback=value;ApplyBackgroundPlayback();}}
 public static string HomeUrl(string provider){return provider=="yandex"?"https://ya.ru/":"https://www.google.com/";}
 public static string ResolveAddress(string text,string provider){
  text=(text??"").Trim();if(text.Length==0)return HomeUrl(provider);Uri uri;
  if(Uri.TryCreate(text,UriKind.Absolute,out uri)&&(uri.Scheme=="https"||uri.Scheme=="http")&&!String.IsNullOrEmpty(uri.Host))return uri.AbsoluteUri;
  if(text.IndexOf(":",StringComparison.Ordinal)>=0&&!text.Contains("://")&&!text.Contains(" ")&&text.IndexOf(':')<text.IndexOf('.'))return Search(text,provider);
  if(!text.Contains(" ")&&text.Contains(".")&&!text.Contains("://")&&Uri.TryCreate("https://"+text,UriKind.Absolute,out uri)&&!String.IsNullOrEmpty(uri.Host))return uri.AbsoluteUri;
  return Search(text,provider);
 }
 static string Search(string query,string provider){return(provider=="yandex"?"https://ya.ru/search/?text=":"https://www.google.com/search?q=")+Uri.EscapeDataString(query);}
 public CompanionBrowserWindow(ResourceDictionary theme,string folder,string provider,double initialVolume=100,CompanionAdblock blocker=null){adblock=blocker;
  Resources=theme;userFolder=folder;HomeProvider=provider;library=new CompanionBrowserLibrary(folder);Title="Companion · Браузер";inputGate=new CompanionInputGate(this);
  Width=Math.Min(1100,SystemParameters.WorkArea.Width-32);Height=Math.Min(760,SystemParameters.WorkArea.Height-32);MinWidth=380;MinHeight=300;Topmost=true;WindowStartupLocation=WindowStartupLocation.CenterScreen;WindowStyle=WindowStyle.None;AllowsTransparency=true;ResizeMode=ResizeMode.CanResize;
  WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),CornerRadius=new CornerRadius(10),GlassFrameThickness=new Thickness(0)});
  // Уголок живёт только в нижней строке. Без панелей внизу сам сайт с кнопками плеера, там тянется лишь рамка.
  CompanionResize.Attach(this,()=>viewMode?0:layout.RowDefinitions[3].ActualHeight);Background=Brushes.Transparent;FontFamily=new FontFamily("Segoe UI");InstallChromeStyle();
  windowFrame=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1)};windowFrame.SetResourceReference(Border.BackgroundProperty,"DockBg");windowFrame.SetResourceReference(Border.BorderBrushProperty,"Line");windowFrame.Child=layout;Content=windowFrame;
  for(int i=0;i<4;i++)layout.RowDefinitions.Add(new RowDefinition{Height=i==2?new GridLength(1,GridUnitType.Star):GridLength.Auto});
  // Верхняя строка: вкладки и кнопки окна.
  titlebar=new DockPanel{LastChildFill=true,Margin=new Thickness(8,6,6,2),MinHeight=34};
  var actions=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(actions,Dock.Right);
  actions.Children.Add(IconButton("minimize",()=>WindowState=WindowState.Minimized,"Свернуть браузер"));maximize=IconButton("maximize",ToggleMaximize,"Развернуть / восстановить окно");actions.Children.Add(maximize);actions.Children.Add(IconButton("close",Close,"Закрыть браузер и остановить видео"));titlebar.Children.Add(actions);
  addPage=IconButton("add",()=>AddPage(null),"Новая вкладка (Ctrl+T)");tabStrip.Children.Add(addPage);
  tabStrip.RenderTransform=tabShift;var tabCanvas=new Canvas{Height=34};tabCanvas.Children.Add(tabStrip);tabViewport=new Border{Child=tabCanvas,ClipToBounds=true,Background=Brushes.Transparent,VerticalAlignment=VerticalAlignment.Center};tabViewport.PreviewMouseWheel+=(s,e)=>{MoveTabs(tabOffset-e.Delta);e.Handled=true;};tabViewport.SizeChanged+=(s,e)=>ScrollCurrentTab();titlebar.Children.Add(tabViewport);titlebar.MouseLeftButtonDown+=DragHeader;layout.Children.Add(titlebar);
  navigation.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});navigation.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});navigation.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});navigation.ColumnDefinitions.Add(new ColumnDefinition());navigation.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  navButtons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};back=IconButton("back",()=>{if(current.Ready&&current.View.CanGoBack)current.View.GoBack();},"Назад");forward=IconButton("forward",()=>{if(current.Ready&&current.View.CanGoForward)current.View.GoForward();},"Вперёд");navButtons.Children.Add(back);navButtons.Children.Add(forward);navButtons.Children.Add(IconButton("reload",()=>{if(current.Ready)current.View.Reload();else Initialize(current);},"Обновить / повторить запуск"));navigation.Children.Add(navButtons);
  navActions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  mute=IconButton("sound",ToggleMute,"Выключить / включить звук");navActions.Children.Add(mute);
  volumeSlider=new Slider{Minimum=0,Maximum=100,Value=CompanionBrowserAudio.Normalize(initialVolume),TickFrequency=1,IsSnapToTickEnabled=true,SmallChange=5,LargeChange=10,Width=70,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,10,0),IsMoveToPointEnabled=true};volumeSlider.SetResourceReference(FrameworkElement.StyleProperty,"BrowserVolumeSlider");System.Windows.Automation.AutomationProperties.SetName(volumeSlider,"Громкость браузера, процентов");navActions.Children.Add(volumeSlider);
  hideButton=LabelButton("hide","Скрыть панели",()=>SetViewMode(!viewMode),"Останется только сайт. Вернуть кнопки: F11 или наведи мышь на край окна");hideButton.SetResourceReference(Control.BackgroundProperty,"Field");navActions.Children.Add(hideButton);
  gameButton=LabelButton("game","Мышь в игру",()=>{CloseLibrary();if(RequestGameMode!=null)RequestGameMode();},"Мышь пройдёт сквозь браузер в игру",true);navActions.Children.Add(gameButton);
  menuButton=IconButton("menu",OpenMenu,"Меню: история, закладки, реклама");navActions.Children.Add(menuButton);navigation.Children.Add(navActions);
  var addressFrame=new Border{CornerRadius=new CornerRadius(7),Padding=new Thickness(2,0,2,0),Margin=new Thickness(6,0,8,0)};addressFrame.SetResourceReference(Border.BackgroundProperty,"Field");
  var addressDock=new DockPanel{LastChildFill=true};bookmarkButton=IconButton("star",ToggleBookmark,"Добавить страницу в закладки (Ctrl+D)");DockPanel.SetDock(bookmarkButton,Dock.Right);addressDock.Children.Add(bookmarkButton);
  address=new TextBox{FontSize=13,Padding=new Thickness(8,6,3,6),Background=Brushes.Transparent,BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=8192,Tag="Адрес сайта или поиск"};address.SetResourceReference(Control.ForegroundProperty,"Text");System.Windows.Automation.AutomationProperties.SetName(address,"Адрес или поисковый запрос");address.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){Go(address.Text);e.Handled=true;}};addressDock.Children.Add(address);addressFrame.Child=addressDock;Grid.SetColumn(addressFrame,1);navigation.Children.Add(addressFrame);
  bar=new Border{Child=navigation,Margin=new Thickness(8,2,8,8)};bar.Tag=addressFrame;Grid.SetRow(bar,1);layout.Children.Add(bar);
  pageFrame=new Border{BorderThickness=new Thickness(0,1,0,1),Child=pageHost};pageFrame.SetResourceReference(Border.BackgroundProperty,"Bg");pageFrame.SetResourceReference(Border.BorderBrushProperty,"Line");pageHost.SizeChanged+=(s,e)=>{pageHost.Clip=new RectangleGeometry(new Rect(0,0,Math.Max(0,pageHost.ActualWidth),Math.Max(0,pageHost.ActualHeight)));if(libraryPanel!=null)libraryPanel.MaxWidth=Math.Max(1,pageHost.ActualWidth-16);};Grid.SetRow(pageFrame,2);layout.Children.Add(pageFrame);
  var footer=new DockPanel{Margin=new Thickness(14,5,14,6),Background=Brushes.Transparent};footerHint=Text("",11,"Muted");DockPanel.SetDock(footerHint,Dock.Right);footer.Children.Add(footerHint);status=Text("Запускаем браузер…",11,"Muted");status.TextTrimming=TextTrimming.CharacterEllipsis;footer.Children.Add(status);footer.MouseLeftButtonDown+=DragHeader;Grid.SetRow(footer,3);layout.Children.Add(footer);
  UpdateHotkeyHint();AddPage(null);UpdateVolume();UpdateLayoutSize();SizeChanged+=(s,e)=>{UpdateLayoutSize();SyncFloatingControls();};LocationChanged+=(s,e)=>SyncFloatingControls();
  volumeSlider.ValueChanged+=(s,e)=>{if(e.NewValue>0)muted=false;UpdateVolume();volumeSave.Stop();volumeSave.Start();};audioRefresh.Tick+=(s,e)=>ApplyVolume();volumeSave.Tick+=(s,e)=>SaveVolume();hoverRefresh.Tick+=(s,e)=>{UpdateHoverControls();RestCursor();};pageHost.AddHandler(Mouse.QueryCursorEvent,new QueryCursorEventHandler(PageCursor),true);
  Loaded+=(s,e)=>{foreach(var page in pages.ToArray())Initialize(page);hoverRefresh.Start();if(library.Warning!=null)status.Text=library.Warning;};
  Closed+=(s,e)=>{disposed=true;EndBrowserDrag();if(addressPopup!=null)addressPopup.IsOpen=false;audioRefresh.Stop();hoverRefresh.Stop();if(controlsWindow!=null)controlsWindow.Close();SaveVolume();foreach(var page in pages){page.Closed=true;page.View.Dispose();}pages.Clear();};Deactivated+=(s,e)=>ApplyBackgroundPlayback();PreviewKeyDown+=HandleKeys;PreviewMouseMove+=(s,e)=>{if(viewMode)UpdateHoverControls();};MouseEnter+=(s,e)=>{if(viewMode)UpdateHoverControls();};
 }
 void UpdateLayoutSize(){
  double width=ActualWidth>0?ActualWidth:Width;bool labels=width>=900;foreach(var button in new[]{hideButton,gameButton})((FrameworkElement)button.Tag).Visibility=labels||button==gameButton?Visibility.Visible:Visibility.Collapsed;Grid.SetColumn(navActions,2);
  foreach(var page in pages)page.Tab.Width=width<900?140:180;
  if(libraryPanel!=null)libraryPanel.MaxWidth=Math.Max(1,pageHost.ActualWidth-16);
  if(UseExternalChrome&&!viewMode)SetViewMode(true);
 }
 void DragHeader(object sender,MouseButtonEventArgs e){if(e.Handled||e.ChangedButton!=MouseButton.Left)return;DependencyObject node=e.OriginalSource as DependencyObject;while(node!=null&&node!=sender){if(node is ButtonBase||node is TextBox||node is Slider||node is ScrollBar||node is Thumb)return;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node);}if(e.ClickCount==2)ToggleMaximize();else {CursorPoint cursor;if(GetCursorPos(out cursor))BeginBrowserDrag((FrameworkElement)sender,new Point(cursor.X,cursor.Y));}e.Handled=true;}
 void BeginBrowserDrag(FrameworkElement grip,Point screen){
  if(InputLocked||disposed)return;EndBrowserDrag();if(WindowState!=WindowState.Normal)WindowState=WindowState.Normal;
  var source=PresentationSource.FromVisual(this);dragFromDevice=source==null?Matrix.Identity:source.CompositionTarget.TransformFromDevice;dragScreenStart=screen;dragWindowStart=new Point(Left,Top);browserDragGrip=grip;draggingBrowser=grip.CaptureMouse();if(!draggingBrowser){browserDragGrip=null;return;}
  grip.PreviewMouseMove+=BrowserDragMove;grip.PreviewMouseLeftButtonUp+=BrowserDragUp;grip.LostMouseCapture+=BrowserDragLost;
 }
 void BrowserDragMove(object sender,MouseEventArgs e){if(e.LeftButton!=MouseButtonState.Pressed){EndBrowserDrag();return;}CursorPoint cursor;if(GetCursorPos(out cursor))MoveBrowserDrag(new Point(cursor.X,cursor.Y));e.Handled=true;}
 void MoveBrowserDrag(Point screen){if(!draggingBrowser)return;Vector delta=dragFromDevice.Transform(screen-dragScreenStart);Left=dragWindowStart.X+delta.X;Top=dragWindowStart.Y+delta.Y;lastControlsHover=DateTime.UtcNow;SyncFloatingControls();}
 void BrowserDragUp(object sender,MouseButtonEventArgs e){EndBrowserDrag();e.Handled=true;}
 void BrowserDragLost(object sender,MouseEventArgs e){EndBrowserDrag();}
 void EndBrowserDrag(){var grip=browserDragGrip;browserDragGrip=null;draggingBrowser=false;if(grip==null)return;grip.PreviewMouseMove-=BrowserDragMove;grip.PreviewMouseLeftButtonUp-=BrowserDragUp;grip.LostMouseCapture-=BrowserDragLost;if(grip.IsMouseCaptured)grip.ReleaseMouseCapture();lastControlsHover=DateTime.UtcNow;SyncFloatingControls();}
 void ToggleMaximize(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
 void ToggleMute(){bool enable=muted||Volume==0;if(enable&&Volume==0)Volume=60;muted=!enable;UpdateVolume();}
 void HandleKeys(object sender,KeyEventArgs e){
  bool ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0,shift=(Keyboard.Modifiers&ModifierKeys.Shift)!=0;
  if(e.Key==Key.Escape&&libraryLayer!=null){CloseLibrary();e.Handled=true;}
  else if(e.Key==Key.Escape&&current!=null&&current.FullScreen){return;}
  else if(e.Key==Key.Escape&&viewMode){SetViewMode(false);e.Handled=true;}
  else if(e.Key==Key.F11){SetViewMode(!viewMode);e.Handled=true;}
  else if(ctrl&&e.Key==Key.L){FocusAddress();e.Handled=true;}
  else if(ctrl&&e.Key==Key.H){ShowLibrary(true);e.Handled=true;}
  else if(ctrl&&shift&&e.Key==Key.O){ShowLibrary(false);e.Handled=true;}
  else if(ctrl&&e.Key==Key.D){ToggleBookmark();e.Handled=true;}
  else if(ctrl&&e.Key==Key.T){AddPage(null);e.Handled=true;}
  else if(ctrl&&e.Key==Key.W){ClosePage(current);e.Handled=true;}
  else if(ctrl&&e.Key==Key.Tab&&pages.Count>1){int at=pages.IndexOf(current);SelectPage(pages[(at+(shift?pages.Count-1:1))%pages.Count]);e.Handled=true;}
 }
 void AddPage(string destination){
  if(pages.Count>=12){ShowNotice("Открыто 12 вкладок. Закрой ненужную.");status.Text="Открыто 12 вкладок. Закрой ненужную перед добавлением новой.";return;}
  var page=new BrowserPage{Start=String.IsNullOrWhiteSpace(destination)};if(!page.Start)page.Pending=ResolveAddress(destination,HomeProvider);page.Url=page.Pending;page.Title=PageTitle("",page.Url);
  page.View=new WebView2CompositionControl{DefaultBackgroundColor=System.Drawing.Color.FromArgb(255,22,24,28),Visibility=Visibility.Collapsed};
  if(libraryLayer==null)pageHost.Children.Add(page.View);else pageHost.Children.Insert(0,page.View);
  var tab=new Border{Width=180,Height=32,CornerRadius=new CornerRadius(7),Margin=new Thickness(0,0,4,0),Padding=new Thickness(10,0,3,0),Cursor=Cursors.Hand};page.Tab=tab;
  var content=new DockPanel{LastChildFill=true};var close=IconButton("close",()=>ClosePage(page),"Закрыть вкладку");close.Width=24;close.Height=26;DockPanel.SetDock(close,Dock.Right);content.Children.Add(close);page.Caption=Text(page.Title,12,"Text");page.Caption.TextTrimming=TextTrimming.CharacterEllipsis;content.Children.Add(page.Caption);tab.Child=content;tab.MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource is Border||e.OriginalSource is TextBlock){SelectPage(page);e.Handled=true;}};
  pages.Add(page);tabStrip.Children.Insert(pages.Count-1,tab);SelectPage(page);UpdateLayoutSize();if(IsLoaded)Initialize(page);
 }
 void SelectPage(BrowserPage page){
  if(page==null||page.Closed)return;CloseLibrary();current=page;
  foreach(var item in pages){item.View.Visibility=item==page?Visibility.Visible:Visibility.Collapsed;item.Tab.SetResourceReference(Border.BackgroundProperty,item==page?"Field":"DockBg");item.Caption.SetResourceReference(TextBlock.ForegroundProperty,item==page?"Text":"Muted");}if(page.Start)ShowStart();else HideStart();
  if(page.FullScreen)SetViewMode(true);RefreshPage();page.Tab.BringIntoView();ScrollCurrentTab();
 }
 void MoveTabs(double offset){if(tabViewport==null)return;tabOffset=Math.Max(0,Math.Min(offset,Math.Max(0,pages.Sum(x=>x.Tab.Width+4)+36-tabViewport.ActualWidth)));tabShift.X=-tabOffset;}
 void ScrollCurrentTab(){if(current==null||tabViewport==null||tabViewport.ActualWidth<=0)return;double left=pages.TakeWhile(x=>x!=current).Sum(x=>x.Tab.Width+4),right=left+current.Tab.Width+4,offset=tabOffset;if(left<offset)offset=left;else if(right>offset+tabViewport.ActualWidth)offset=Math.Max(0,right-tabViewport.ActualWidth);MoveTabs(offset);}
 void ClosePage(BrowserPage page){if(page==null||page.Closed)return;if(pages.Count==1){Close();return;}int at=pages.IndexOf(page);page.Closed=true;pages.Remove(page);tabStrip.Children.Remove(page.Tab);pageHost.Children.Remove(page.View);page.View.Dispose();if(current==page)SelectPage(pages[Math.Min(at,pages.Count-1)]);else ScrollCurrentTab();}
 void RefreshPage(){if(current==null)return;address.Text=current.Start?"":current.Url??current.Pending??"";back.IsEnabled=current.Ready&&current.View.CanGoBack;forward.IsEnabled=current.Ready&&current.View.CanGoForward;Title="Companion · "+current.Title;UpdateBookmark();status.Text=current.Loading?"Загрузка…":"";}
 public void Go(string target){if(current==null)return;CloseLibrary();if(current.Start){current.Start=false;HideStart();}current.Pending=ResolveAddress(target,HomeProvider);current.Url=current.Pending;current.Succeeded=false;current.Title=PageTitle("",current.Url);current.Caption.Text=current.Title;address.Text=current.Pending;UpdateBookmark();if(current.Ready){current.View.CoreWebView2.Navigate(current.Pending);current.Pending=null;}else Initialize(current);}
 async void Initialize(BrowserPage page){
  if(page.Start||page.Ready||page.Loading||page.Closed||disposed||!IsLoaded)return;page.Loading=true;if(page==current)status.Text="Запускаем браузер…";
  try{
   Directory.CreateDirectory(userFolder);if(environmentTask==null)environmentTask=CompanionAdblock.OpenEnvironment(userFolder);var environment=await environmentTask;if(disposed||page.Closed)return;
   await page.View.EnsureCoreWebView2Async(environment);if(disposed||page.Closed)return;var core=page.View.CoreWebView2;core.Settings.AreHostObjectsAllowed=false;core.Settings.IsWebMessageEnabled=false;core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsStatusBarEnabled=false;
   if(adblock!=null){if(adblockReady==null){if(page==current)status.Text="Готовим блокировку рекламы…";adblockReady=adblock.Prepare(core.Profile);}await Task.WhenAny(adblockReady,Task.Delay(8000));if(disposed||page.Closed)return;}
   core.NavigationStarting+=(s,e)=>{if(page.Closed)return;Uri uri;if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out uri)||(uri.Scheme!="http"&&uri.Scheme!="https")){e.Cancel=true;if(page==current)status.Text="Поддерживаются только веб-адреса HTTP и HTTPS.";return;}page.Loading=true;page.Succeeded=false;if(page==current)status.Text="Загрузка…";};
   core.SourceChanged+=(s,e)=>{if(page.Closed)return;page.Url=core.Source;if(page==current){address.Text=page.Url;UpdateBookmark();}if(!e.IsNewDocument&&page.Succeeded)LibraryAction(()=>library.Visit(page.Url,core.DocumentTitle));};
   core.HistoryChanged+=(s,e)=>{if(page==current&&!page.Closed){back.IsEnabled=core.CanGoBack;forward.IsEnabled=core.CanGoForward;}};
   core.NavigationCompleted+=async(s,e)=>{if(page.Closed)return;page.Loading=false;page.Succeeded=e.IsSuccess;if(page==current){RefreshPage();if(adblock!=null&&adblock.Problem!=null)status.Text=adblock.Problem;if(!e.IsSuccess)status.Text="Не удалось открыть страницу: "+e.WebErrorStatus;}if(e.IsSuccess){page.Url=core.Source;page.Title=PageTitle(core.DocumentTitle,page.Url);page.Caption.Text=page.Title;LibraryAction(()=>library.Visit(page.Url,page.Title));if(!library.Data.RecordHistory)await ClearEngineHistory();}ApplyBackgroundPlayback();};
   core.DocumentTitleChanged+=(s,e)=>{if(page.Closed)return;page.Title=PageTitle(core.DocumentTitle,core.Source);page.Caption.Text=page.Title;page.Tab.ToolTip=BrowserHint(page.Title);if(page==current)Title="Companion · "+page.Title;if(page.Succeeded)LibraryAction(()=>library.UpdateTitle(page.Url,page.Title));};
   core.NewWindowRequested+=(s,e)=>{e.Handled=true;if(e.IsUserInitiated)Dispatcher.BeginInvoke((Action)(()=>{if(!disposed)AddPage(e.Uri);}));};
   core.ContainsFullScreenElementChanged+=(s,e)=>PageFullScreenChanged(page,core.ContainsFullScreenElement);core.ProcessFailed+=(s,e)=>{if(page==current)status.Text="Процесс браузера остановлен. Закрой вкладку и открой её снова.";};
   browserEnvironment=environment;page.Ready=true;if(library.Data.EngineHistoryClearPending||!library.Data.RecordHistory)await ClearEngineHistory();await ConfigureBackgroundPlaybackAsync(page);if(disposed||page.Closed)return;UpdateVolume();audioRefresh.Start();string target=page.Pending??HomeUrl(HomeProvider);page.Pending=null;page.Url=target;core.Navigate(target);
  }catch(WebView2RuntimeNotFoundException){if(!disposed)status.Text="Нужен Microsoft Edge WebView2 Runtime. Установи его с сайта Microsoft и открой браузер снова.";environmentTask=null;}
  catch(Exception error){if(!disposed&&!page.Closed)status.Text="Не удалось запустить браузер: "+error.Message;environmentTask=null;}
  finally{if(!page.Ready)page.Loading=false;}
 }
 void PageFullScreenChanged(BrowserPage page,bool active){
  if(page.Closed||disposed)return;page.FullScreen=active;
  // Leaving a video's fullscreen does not restore the large browser chrome.
  if(page==current&&active)SetViewMode(true);
 }
 static string PageTitle(string text,string url){if(!String.IsNullOrWhiteSpace(text))return text.Length>300?text.Substring(0,300):text;Uri uri;return Uri.TryCreate(url,UriKind.Absolute,out uri)?uri.Host:"Новая вкладка";}
 async void ApplyBackgroundPlayback(){foreach(var page in pages.ToArray())await ConfigureBackgroundPlaybackAsync(page);}
 async Task ClearEngineHistory(){var page=pages.FirstOrDefault(x=>x.Ready&&!x.Closed);if(page==null)return;try{await page.View.CoreWebView2.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.BrowsingHistory);library.EngineHistoryCleared();}catch{if(!disposed)status.Text="Не удалось полностью очистить историю браузера. Попробуй снова.";}}
 async Task ConfigureBackgroundPlaybackAsync(BrowserPage page){if(!page.Ready||disposed||page.Closed)return;try{var core=page.View.CoreWebView2;if(backgroundPlayback){if(core.IsSuspended)core.Resume();core.MemoryUsageTargetLevel=CoreWebView2MemoryUsageTargetLevel.Normal;}await core.CallDevToolsProtocolMethodAsync("Emulation.setFocusEmulationEnabled",backgroundPlayback?"{\"enabled\":true}":"{\"enabled\":false}");}catch{if(!disposed)status.Text="Фоновый режим недоступен. Обычный просмотр продолжает работать.";}}
 void SaveVolume(){bool save=volumeSave.IsEnabled;volumeSave.Stop();if(save&&VolumeChanged!=null)VolumeChanged(Volume);}
 void UpdateVolume(){bool silent=muted||Volume==0;mute.Content=ChromeIcon(silent?"silent":"sound");volumeSlider.ToolTip=BrowserHint("Громкость браузера: "+((int)Volume)+"%");foreach(var page in pages)if(page.Ready&&!page.Closed)page.View.CoreWebView2.IsMuted=silent;ApplyVolume();}
 void ApplyVolume(){if(disposed||browserEnvironment==null)return;try{CompanionBrowserAudio.Apply(browserEnvironment.GetProcessInfos().Select(info=>info.ProcessId),Volume);}catch(COMException){}catch(InvalidOperationException){}}
 public bool OwnsWindow(IntPtr hwnd){return hwnd==new System.Windows.Interop.WindowInteropHelper(this).Handle||(controlsWindow!=null&&hwnd==new System.Windows.Interop.WindowInteropHelper(controlsWindow).Handle);}
 void EnsureFloatingControls(){
  if(floatingControls==null){
   floatingControls=new Grid();var row=new StackPanel{Orientation=Orientation.Horizontal};
   Action<string,Action,string> add=(icon,action,hint)=>{var b=IconButton(icon,action,hint);b.Width=30;b.Height=32;b.Margin=new Thickness(1);row.Children.Add(b);};
   add("back",()=>{if(current.Ready&&current.View.CanGoBack)current.View.GoBack();},"Назад");add("search",FocusAddress,"Открыть другой сайт (Ctrl+L)");add("sound",ToggleMute,"Выключить / включить звук");
   var slider=new Slider{Minimum=0,Maximum=100,Width=58,Margin=new Thickness(4,0,6,0),VerticalAlignment=VerticalAlignment.Center,IsMoveToPointEnabled=true,ToolTip=BrowserHint("Громкость браузера")};slider.SetResourceReference(FrameworkElement.StyleProperty,"BrowserVolumeSlider");slider.SetBinding(Slider.ValueProperty,new System.Windows.Data.Binding("Value"){Source=volumeSlider,Mode=System.Windows.Data.BindingMode.TwoWay});System.Windows.Automation.AutomationProperties.SetName(slider,"Громкость браузера, процентов");row.Children.Add(slider);
   var moveLabel=Text("Двигать окно",12,"Text");moveLabel.TextAlignment=TextAlignment.Center;moveLabel.FontWeight=FontWeights.SemiBold;moveHandle=new Border{Width=98,Height=32,CornerRadius=new CornerRadius(8),Margin=new Thickness(3,0,3,0),Child=moveLabel,Cursor=Cursors.SizeAll,ToolTip=BrowserHint("Зажми и перетащи браузер. Размер окна сохранится у края экрана")};moveHandle.SetResourceReference(Border.BackgroundProperty,"Field");System.Windows.Automation.AutomationProperties.SetName(moveHandle,"Переместить браузер");moveHandle.MouseLeftButtonDown+=DragHeader;row.Children.Add(moveHandle);
   var toGame=TextButton("Мышь в игру",()=>{if(RequestGameMode!=null)RequestGameMode();},"Мышь пройдёт сквозь браузер в игру");toGame.Height=32;toGame.Padding=new Thickness(10,0,10,0);toGame.FontSize=12;toGame.SetResourceReference(Control.BackgroundProperty,"AccentFill");toGame.SetResourceReference(Control.ForegroundProperty,"AccentText");row.Children.Add(toGame);add("expand",()=>{if(UseExternalChrome){Width=Math.Min(1000,BrowserWorkArea().Width);Height=Math.Min(680,BrowserWorkArea().Height);UpdateLayout();}SetViewMode(false);},"Вернуть кнопки браузера (F11)");
   compactMenuButton=IconButton("menu",()=>OpenMenuAt(compactMenuButton),"Меню браузера");compactMenuButton.Width=30;compactMenuButton.Height=32;compactMenuButton.Margin=new Thickness(1);row.Children.Add(compactMenuButton);add("close",Close,"Закрыть браузер");
   row.MouseLeftButtonDown+=DragHeader;floatingControls.Children.Add(new Viewbox{Child=row,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly});UpdateVolume();
  }
  if(controlsWindow!=null||new System.Windows.Interop.WindowInteropHelper(this).Handle==IntPtr.Zero)return;
  var border=new Border{Padding=new Thickness(5),CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),Child=floatingControls};border.SetResourceReference(Border.BackgroundProperty,"DockBg");border.SetResourceReference(Border.BorderBrushProperty,"Line");controlsWindow=new Window{Title="Companion · Панель браузера",Owner=this,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,ResizeMode=ResizeMode.NoResize,Width=382,Height=46,Resources=Resources,Content=border};controlsWindow.PreviewKeyDown+=HandleKeys;controlsWindow.PreviewMouseMove+=(s,e)=>UpdateHoverControls();
 }
 void FocusAddress(){
  CloseLibrary();if(!viewMode){address.Focus();address.SelectAll();return;}
  if(addressPopup!=null)addressPopup.IsOpen=false;
  var field=new TextBox{Text=current==null?"":current.Url,MaxLength=8192,Padding=new Thickness(8),FontSize=13,MinWidth=50};field.SetResourceReference(Control.BackgroundProperty,"Field");field.SetResourceReference(Control.ForegroundProperty,"Text");field.SetResourceReference(Control.BorderBrushProperty,"Line");System.Windows.Automation.AutomationProperties.SetName(field,"Адрес сайта или поиск");
  var body=new DockPanel();var go=TextButton("Открыть",()=>{addressPopup.IsOpen=false;Go(field.Text);},"Открыть адрес");DockPanel.SetDock(go,Dock.Right);body.Children.Add(go);body.Children.Add(field);
  var border=new Border{Resources=Resources,Child=body,Width=Math.Max(220,Math.Min(440,ActualWidth-12)),Padding=new Thickness(6),CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1)};border.SetResourceReference(Border.BackgroundProperty,"DockBg");border.SetResourceReference(Border.BorderBrushProperty,"Line");
  addressPopup=new Popup{Child=border,PlacementTarget=compactMenuButton,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,PopupAnimation=PopupAnimation.Fade};
  field.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){addressPopup.IsOpen=false;Go(field.Text);e.Handled=true;}else if(e.Key==Key.Escape){addressPopup.IsOpen=false;e.Handled=true;}};addressPopup.Opened+=(s,e)=>{field.Focus();field.SelectAll();};addressPopup.IsOpen=true;
 }
 public static Rect PlaceBrowserPanel(Rect browser,Rect work){
  double width=Math.Min(440,Math.Min(browser.Width,work.Width)),height=Math.Min(46,work.Height),gap=6;
  double y=browser.Top-height-gap;if(y<work.Top)y=browser.Bottom+gap;if(y+height>work.Bottom)y=Math.Max(work.Top,browser.Top+gap);
  return new Rect(Math.Max(work.Left,Math.Min(work.Right-width,browser.Left+(browser.Width-width)/2)),Math.Max(work.Top,Math.Min(work.Bottom-height,y)),width,height);
 }
 Rect BrowserScreenBounds(){var origin=PointToScreen(new Point());var source=PresentationSource.FromVisual(this);if(source!=null)origin=source.CompositionTarget.TransformFromDevice.Transform(origin);return new Rect(origin,new Size(ActualWidth,ActualHeight));}
 Rect BrowserWorkArea(){var handle=new System.Windows.Interop.WindowInteropHelper(this).Handle;var info=new BrowserMonitorInfo{Size=Marshal.SizeOf(typeof(BrowserMonitorInfo))};if(!GetMonitorInfo(MonitorFromWindow(handle,2),ref info))return SystemParameters.WorkArea;var source=PresentationSource.FromVisual(this);var matrix=source==null?Matrix.Identity:source.CompositionTarget.TransformFromDevice;return new Rect(matrix.Transform(new Point(info.Work.Left,info.Work.Top)),matrix.Transform(new Point(info.Work.Right,info.Work.Bottom)));}
 void UpdateHoverControls(){if(InputLocked)LockEngine();CursorPoint cursor;if(GetCursorPos(out cursor))UpdateHoverControls(new Point(cursor.X,cursor.Y));}
 void SyncFloatingControls(){
  if(!viewMode||controlsWindow==null||disposed||!IsVisible)return;
  var fit=PlaceBrowserPanel(BrowserScreenBounds(),BrowserWorkArea());controlsWindow.Width=fit.Width;controlsWindow.Height=fit.Height;controlsWindow.Left=fit.Left;controlsWindow.Top=fit.Top;controlsWindow.Topmost=Topmost;
 }
 void UpdateHoverControls(Point screen){
  if(!viewMode||disposed||!IsVisible||InputLocked||WindowState==WindowState.Minimized){if(controlsWindow!=null)controlsWindow.Hide();return;}Point here=PointFromScreen(screen);bool inside=here.X>=-6&&here.Y>=-6&&here.X<=ActualWidth+6&&here.Y<=ActualHeight+6;bool edge=inside&&(here.X<20||here.Y<20||here.X>=ActualWidth-20||here.Y>=ActualHeight-20);bool over=false;
  if(controlsWindow!=null&&controlsWindow.IsVisible){var bounds=BrowserScreenBounds();var panel=new Rect(controlsWindow.Left,controlsWindow.Top,controlsWindow.Width,controlsWindow.Height);double y=panel.Top>=bounds.Bottom?bounds.Bottom-20:bounds.Top;var bridge=Rect.Union(panel,new Rect(panel.Left,y,panel.Width,20));bridge.Inflate(10,8);var source=PresentationSource.FromVisual(this);var point=source==null?screen:source.CompositionTarget.TransformFromDevice.Transform(screen);over=bridge.Contains(point)||draggingBrowser||(compactMenuButton.ContextMenu!=null&&compactMenuButton.ContextMenu.IsOpen);}
  if(edge||over){lastControlsHover=DateTime.UtcNow;EnsureFloatingControls();if(controlsWindow==null)return;SyncFloatingControls();if(!controlsWindow.IsVisible){controlsWindow.Show();controlsWindow.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(140)));}}
  else if(controlsWindow!=null&&controlsWindow.IsVisible&&(DateTime.UtcNow-lastControlsHover).TotalMilliseconds>1400)controlsWindow.Hide();
 }
 void SetViewMode(bool value){
  if(!value&&UseExternalChrome)value=true;
  if(viewMode==value)return;if(addressPopup!=null)addressPopup.IsOpen=false;CloseLibrary();viewMode=value;pageFrame.BorderThickness=value?new Thickness(0):new Thickness(0,1,0,1);if(value&&IsLoaded)ShowNotice("Кнопки скрыты. Наведи мышь на край окна, чтобы их увидеть.");
  titlebar.Visibility=bar.Visibility=value?Visibility.Collapsed:Visibility.Visible;
  if(value){EnsureFloatingControls();windowFrame.BorderThickness=new Thickness(0);layout.Children.OfType<DockPanel>().Where(x=>x!=titlebar).ToList().ForEach(x=>x.Visibility=Visibility.Collapsed);SyncFloatingControls();}
  else{if(controlsWindow!=null)controlsWindow.Hide();if(compactMenuButton!=null&&compactMenuButton.ContextMenu!=null)compactMenuButton.ContextMenu.IsOpen=false;windowFrame.BorderThickness=new Thickness(1);layout.Children.OfType<DockPanel>().Where(x=>x!=titlebar).ToList().ForEach(x=>x.Visibility=Visibility.Visible);}
  UpdateLayoutSize();
 }
 [StructLayout(LayoutKind.Sequential)]struct BrowserMonitorRect{public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)]struct BrowserMonitorInfo{public int Size;public BrowserMonitorRect Monitor,Work;public uint Flags;}
 [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Auto)]static extern bool GetMonitorInfo(IntPtr monitor,ref BrowserMonitorInfo info);
 [StructLayout(LayoutKind.Sequential)]struct CursorPoint{public int X,Y;}
 [DllImport("user32.dll")]static extern bool GetCursorPos(out CursorPoint point);
}
