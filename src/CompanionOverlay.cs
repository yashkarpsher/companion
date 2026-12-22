using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

public sealed class CompanionHotkey {
 public uint Modifiers;public int VirtualKey;
 public override string ToString(){return ((Modifiers&2)!=0?"Ctrl+":"")+((Modifiers&1)!=0?"Alt+":"")+((Modifiers&4)!=0?"Shift+":"")+KeyName(VirtualKey);}
 // Клавиши, которые можно назначить и без Ctrl/Alt: при наборе текста они почти не нужны.
 static bool Standalone(int code){return (code>=112&&code<=135)||code==0x2D||code==0x24||code==0x23||code==0x21||code==0x22||code==0x13||code==0x91||(code>=0x60&&code<=0x6F&&code!=0x6C);}
 static string KeyName(int code){
  if(code>=48&&code<=57)return ((char)code).ToString();
  switch(code){case 0x21:return "PageUp";case 0x22:return "PageDown";case 0x91:return "ScrollLock";case 0x13:return "Pause";case 0xC0:return "~";}
  return KeyInterop.KeyFromVirtualKey(code).ToString();
 }
 public const string Rule="Подойдут F1-F24, Insert, Home, End, PageUp, PageDown, Pause и цифровой блок - отдельно или с Ctrl, Alt, Shift. Буквы, цифры и ~ - только вместе с Ctrl или Alt.";
 public static CompanionHotkey Parse(string text){
  if(String.IsNullOrWhiteSpace(text))throw new ArgumentException(Rule);
  var parts=text.Split('+');uint modifiers=0;for(int i=0;i<parts.Length-1;i++){switch(parts[i].Trim().ToLowerInvariant()){case "ctrl":case "control":modifiers|=2;break;case "alt":modifiers|=1;break;case "shift":modifiers|=4;break;default:throw new ArgumentException("Допустимы Ctrl, Alt и Shift.");}}
  string keyName=parts.Last().Trim();int code;
  if(keyName=="~")code=0xC0;else if(keyName=="ScrollLock")code=0x91;
  else{if(keyName.Length==1&&Char.IsDigit(keyName[0]))keyName="D"+keyName;Key key;if(!Enum.TryParse<Key>(keyName,true,out key))throw new ArgumentException(Rule);code=KeyInterop.VirtualKeyFromKey(key);}
  bool ordinary=(code>=65&&code<=90)||(code>=48&&code<=57)||code==0xC0;
  if(!Standalone(code)&&!(ordinary&&(modifiers&3)!=0))throw new ArgumentException(Rule);
  return new CompanionHotkey{Modifiers=modifiers,VirtualKey=code};
 }
 public static CompanionHotkey OrDefault(string text,string fallback){try{return Parse(text);}catch(ArgumentException){return Parse(fallback);}}
}

// The layered WPF overlays pass mouse input through without disabling their
// native windows, so Windows taskbar Close remains available in game mode.
public sealed class CompanionInputGate {
 const long Transparent=0x20,NoActivate=0x8000000,Mask=Transparent|NoActivate;
 readonly Window window;bool locked;long originalBits;bool applied;
 public CompanionInputGate(Window target){window=target;window.SourceInitialized+=(s,e)=>Apply();}
 public bool Locked {get{return locked;}set{if(locked==value)return;locked=value;Apply();}}
 public static long ReadStyle(IntPtr hwnd){return GetWindowLongPtr(hwnd,-20).ToInt64();}
 void Apply(){
  IntPtr handle=new WindowInteropHelper(window).Handle;if(handle==IntPtr.Zero)return;
  long current=ReadStyle(handle);
  if(locked&&!applied){
   originalBits=current&Mask;SetStyle(handle,current|Mask);
   applied=true;
  }else if(!locked&&applied){SetStyle(handle,(current&~Mask)|originalBits);applied=false;window.InvalidateVisual();}
 }
 static void SetStyle(IntPtr hwnd,long style){SetLastError(0);IntPtr result=SetWindowLongPtr(hwnd,-20,new IntPtr(style));int error=Marshal.GetLastWin32Error();if(result==IntPtr.Zero&&error!=0)throw new Win32Exception(error);SetWindowPos(hwnd,IntPtr.Zero,0,0,0,0,0x37);}
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW",SetLastError=true)] static extern IntPtr GetWindowLongPtr(IntPtr hwnd,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)] static extern IntPtr SetWindowLongPtr(IntPtr hwnd,int index,IntPtr value);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("kernel32.dll")] static extern void SetLastError(uint error);
}

// WebView2 держит под страницей собственное невидимое окно в другом процессе. Пока
// окно Companion ловит мышь, оно не мешает, но в режиме игры клики доставались ему,
// а не игре. Здесь такие окна тоже становятся прозрачными для мыши.
public sealed class CompanionEngineGate {
 const long Transparent=0x20,Layered=0x80000,Visible=0x10000000;
 readonly HashSet<IntPtr> touched=new HashSet<IntPtr>();
 public void Lock(uint process){
  if(process==0)return;
  EnumWindows((hwnd,data)=>{uint owner;GetWindowThreadProcessId(hwnd,out owner);if(owner!=process||(GetStyle(hwnd,-16).ToInt64()&Visible)==0)return true;
   long style=GetStyle(hwnd,-20).ToInt64();if((style&Layered)!=0&&(style&Transparent)==0){SetStyle(hwnd,-20,new IntPtr(style|Transparent));touched.Add(hwnd);}return true;},IntPtr.Zero);
 }
 public void Unlock(){foreach(var hwnd in touched)if(IsWindow(hwnd))SetStyle(hwnd,-20,new IntPtr(GetStyle(hwnd,-20).ToInt64()&~Transparent));touched.Clear();}
 delegate bool EnumProc(IntPtr hwnd,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr data);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint process);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetStyle(IntPtr hwnd,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetStyle(IntPtr hwnd,int index,IntPtr value);
}

public partial class Companion {
 bool gameInputLocked,showHotkeyRegistered,inputHotkeyRegistered,quickHotkeyRegistered;
 CompanionHotkey showBinding,inputBinding;
 CompanionInputGate mainInputGate,noticeInputGate,priceInputGate,quickInputGate;
 IntPtr lastExternalWindow;
 TextBox showKeyEditor,inputKeyEditor;
 CompanionHotkey ShowBinding {get{return showBinding??CompanionHotkey.OrDefault(data.ShowHotkey,"Ctrl+Shift+M");}}
 CompanionHotkey InputBinding {get{return inputBinding??CompanionHotkey.OrDefault(data.InputHotkey,"Ctrl+Shift+G");}}
 void InitializeHotkeys(){showBinding=ShowBinding;inputBinding=InputBinding;quickBinding=QuickBinding;priceBinding=PriceBinding;RegisterAllHotkeys();UpdateOverlayHelp();}
 void RequireFree(CompanionHotkey next,int own){
  string name=next.ToString();if(own!=17&&name==ShowBinding.ToString())throw new ArgumentException(name+" уже показывает и скрывает окно Companion.");
  if(own!=18&&name==InputBinding.ToString())throw new ArgumentException(name+" уже переключает мышь между игрой и окнами.");
  if(own!=19&&name==QuickBinding.ToString())throw new ArgumentException(name+" уже открывает быструю заметку.");
  if(own!=20&&name==PriceBinding.ToString())throw new ArgumentException(name+" уже проверяет цену.");
 }
 // Каждое сочетание меняется само по себе: занятое соседнее больше не мешает.
 void ChangeHotkey(int id,string text){
  var next=CompanionHotkey.Parse(text);RequireFree(next,id);if(source==null)throw new InvalidOperationException("Окно ещё запускается. Повтори через секунду.");
  if(gameInputLocked)SetGameInput(false);string name=next.ToString(),what;
  if(id==17){showBinding=next;data.ShowHotkey=name;what="показать или скрыть окно";}else if(id==18){inputBinding=next;data.InputHotkey=name;what="мышь: игра или окна";}
  else if(id==19){quickBinding=next;data.QuickNoteHotkey=name;what="быстрая заметка";}else{priceBinding=next;data.PriceHotkey=name;what="проверка цены";}
  RegisterAllHotkeys();Save();UpdateOverlayHelp();Say("Клавиши сохранены: "+name+" - "+what+"."+(HotkeyOwned(id)?"":" Их использует и другая программа, поэтому сработают обе."));
 }
 bool HotkeyOwned(int id){return id==17?showHotkeyRegistered:id==18?inputHotkeyRegistered:id==19?quickHotkeyRegistered:priceHotkeyRegistered;} void UpdateOverlayHelp(){if(tray!=null)tray.Text="Companion · "+ShowBinding;if(feedback!=null)feedback.Text="v"+GetType().Assembly.GetName().Version.ToString(3)+" · "+(gameInputLocked?"Режим игры · "+InputBinding+" - вернуть управление":"Готов к работе · "+InputBinding+" - в игру · "+ShowBinding+" - окно");}
 // Снимает и заново ставит все сочетания. Если Windows отдала сочетание другой программе,
 // следим за клавишами сами: функция работает в любом случае.
 void RegisterAllHotkeys(){
  if(source==null)return;for(int id=17;id<=20;id++)UnregisterHotKey(source.Handle,id);
  showHotkeyRegistered=RegisterHotKey(source.Handle,17,0x4000|ShowBinding.Modifiers,(uint)ShowBinding.VirtualKey);
  inputHotkeyRegistered=RegisterHotKey(source.Handle,18,0x4000|InputBinding.Modifiers,(uint)InputBinding.VirtualKey);
  quickHotkeyRegistered=RegisterHotKey(source.Handle,19,0x4000|QuickBinding.Modifiers,(uint)QuickBinding.VirtualKey);
  priceHotkeyRegistered=RegisterHotKey(source.Handle,20,0x4000|PriceBinding.Modifiers,(uint)PriceBinding.VirtualKey);
  WatchTakenHotkeys();
 }
 System.Windows.Threading.DispatcherTimer takenTimer;readonly HashSet<int> takenDown=new HashSet<int>();
 static bool Held(int key){return (GetAsyncKeyState(key)&0x8000)!=0;}
 static bool ChordHeld(CompanionHotkey key){return Held(key.VirtualKey)&&Held(0x11)==((key.Modifiers&2)!=0)&&Held(0x12)==((key.Modifiers&1)!=0)&&Held(0x10)==((key.Modifiers&4)!=0)&&!Held(0x5B)&&!Held(0x5C);}
 CompanionHotkey BindingOf(int id){return id==17?ShowBinding:id==18?InputBinding:id==19?QuickBinding:PriceBinding;}
 void WatchTakenHotkeys(){
  takenDown.Clear();bool any=false;for(int id=17;id<=20;id++)if(!HotkeyOwned(id)){any=true;takenDown.Add(id);}
  if(takenTimer==null){takenTimer=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(25)};takenTimer.Tick+=(s,e)=>PollTakenHotkeys();Closed+=(s,e)=>takenTimer.Stop();}
  if(any)takenTimer.Start();else takenTimer.Stop();
 }
 void PollTakenHotkeys(){
  for(int id=17;id<=20;id++){
   if(HotkeyOwned(id))continue;bool down=ChordHeld(BindingOf(id));if(!down){takenDown.Remove(id);continue;}
   if(!takenDown.Add(id))continue;RunHotkey(id);return;
  }
 }
 void RunHotkey(int id){if(id==17)Safe(Toggle);else if(id==18)Safe(ToggleGameInput);else if(id==19)Safe(OpenQuickNote);else if(id==20)Safe(StartPriceCheck);}
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key); // Новое сочетание применяется сразу, как отпущены клавиши (или поле потеряло фокус):
 // раньше без кнопки «Сохранить» молча оставались старые клавиши.
 TextBox HotkeyEditor(string title,int id){Func<string> current=()=>BindingOf(id).ToString();string value=current();Action<string> apply=text=>ChangeHotkey(id,text);var note=Text("",11,"Accent");note.Visibility=Visibility.Collapsed;Action<string> tell=text=>{note.Text=text;note.Visibility=Visibility.Visible;};
  var editor=Input(title,value);editor.IsReadOnly=true;editor.ToolTip="Щёлкни и нажми клавиши. Применится сразу. "+CompanionHotkey.Rule;bool pending=false;editor.Loaded+=(s,e)=>{var parent=editor.Parent as Panel;if(parent!=null&&note.Parent==null)parent.Children.Insert(parent.Children.IndexOf(editor)+1,note);};
  editor.GotKeyboardFocus+=(s,e)=>{if(source==null)return;if(gameInputLocked)SetGameInput(false);UnregisterHotKey(source.Handle,17);UnregisterHotKey(source.Handle,18);UnregisterHotKey(source.Handle,19);UnregisterHotKey(source.Handle,20);if(takenTimer!=null)takenTimer.Stop();tell("Нажми новое сочетание…");};
  editor.LostKeyboardFocus+=(s,e)=>{
   if(source==null)return;
   // Иначе при возврате в окно фокус снова попал бы в поле и отключил все сочетания.
   var scope=FocusManager.GetFocusScope(editor);if(scope!=null&&FocusManager.GetFocusedElement(scope)==editor)FocusManager.SetFocusedElement(scope,null);
   if(pending){pending=false;try{if(editor.Text!=current())apply(editor.Text);tell("Готово: "+current()+(HotkeyOwned(id)?".":". Это сочетание использует и другая программа - сработают обе. Если мешает, выбери другое."));}catch(Exception error){Say(error.Message);tell(error.Message);}}else if(note.Text.StartsWith("Нажми"))note.Visibility=Visibility.Collapsed;
   editor.Text=current();RegisterAllHotkeys();
  };
  editor.PreviewKeyUp+=(s,e)=>{Key key=e.Key==Key.System?e.SystemKey:e.Key;if(pending&&key!=Key.LeftCtrl&&key!=Key.RightCtrl&&key!=Key.LeftAlt&&key!=Key.RightAlt&&key!=Key.LeftShift&&key!=Key.RightShift)Keyboard.ClearFocus();};
  editor.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Tab)return;e.Handled=true;if((Keyboard.Modifiers&ModifierKeys.Windows)!=0)return;Key key=e.Key==Key.System?e.SystemKey:e.Key;uint mods=0;if((Keyboard.Modifiers&ModifierKeys.Control)!=0)mods|=2;if((Keyboard.Modifiers&ModifierKeys.Alt)!=0)mods|=1;if((Keyboard.Modifiers&ModifierKeys.Shift)!=0)mods|=4;try{var candidate=new CompanionHotkey{Modifiers=mods,VirtualKey=KeyInterop.VirtualKeyFromKey(key)};editor.Text=CompanionHotkey.Parse(candidate.ToString()).ToString();pending=true;}catch(ArgumentException error){if(key!=Key.LeftCtrl&&key!=Key.RightCtrl&&key!=Key.LeftAlt&&key!=Key.RightAlt&&key!=Key.LeftShift&&key!=Key.RightShift)tell(error.Message);}};return editor;
 }
 void OverlaySettings(StackPanel body){QuickNoteSettings(body);PriceCheckSettings(body);
  body.Children.Add(Text("Управление в игре",17));body.Children.Add(Text("Режим игры пропускает мышь сквозь окна помощника и браузера. Клики остаются игре, а курсор над окнами не виден. Повторное нажатие сочетания возвращает мышь на браузер.",11,"Muted"));
  body.Children.Add(Btn("Включить режим игры",()=>Safe(()=>SetGameInput(true)),true));
  var hideCursor=new CheckBox{Content="Прятать курсор над окнами Companion в режиме игры",IsChecked=data.HideCursorInGame??true,Margin=new Thickness(0,4,0,12)};Resource(hideCursor,Control.ForegroundProperty,"Text");hideCursor.Click+=(s,e)=>{data.HideCursorInGame=hideCursor.IsChecked==true;Save();};body.Children.Add(hideCursor);
  body.Children.Add(Text("Горячие клавиши",17));body.Children.Add(Text("Показать / скрыть уже запущенный помощник",11,"Muted"));showKeyEditor=HotkeyEditor("Клавиши показа окна",17);body.Children.Add(showKeyEditor);
  body.Children.Add(Text("Игра / управление окнами",11,"Muted"));inputKeyEditor=HotkeyEditor("Клавиши управления мышью",18);body.Children.Add(inputKeyEditor);
  body.Children.Add(Btn("Вернуть стандартные",()=>Safe(()=>{if(ShowBinding.ToString()=="Ctrl+Shift+G"){ChangeHotkey(17,"Ctrl+Alt+Shift+F12");}ChangeHotkey(18,"Ctrl+Shift+G");ChangeHotkey(17,"Ctrl+Shift+M");showKeyEditor.Text=ShowBinding.ToString();inputKeyEditor.Text=InputBinding.ToString();})));
  body.Children.Add(Text("Щёлкни по полю и нажми нужное сочетание: оно применится сразу. Внизу окна появится подтверждение или причина отказа. Помощник должен оставаться запущенным, в том числе в трее. Ярлыки и автозапуск не создаются.",11,"Muted"));
 }
 void TrackExternalWindow(){IntPtr foreground=GetForegroundWindow();if(foreground!=IntPtr.Zero&&!OurWindow(foreground))lastExternalWindow=foreground;}
 bool OurWindow(IntPtr hwnd){return (priceWindow!=null&&new WindowInteropHelper(priceWindow).Handle==hwnd)||(priceSnip!=null&&new WindowInteropHelper(priceSnip).Handle==hwnd)||(miniPanel!=null&&new WindowInteropHelper(miniPanel).Handle==hwnd)||widgets.Any(w=>new WindowInteropHelper(w).Handle==hwnd)||(quickNoteWindow!=null&&new WindowInteropHelper(quickNoteWindow).Handle==hwnd)|| hwnd==new WindowInteropHelper(this).Handle||(browserWindow!=null&&browserWindow.OwnsWindow(hwnd))||(miniDock!=null&&hwnd==new WindowInteropHelper(miniDock).Handle)||(notice!=null&&hwnd==new WindowInteropHelper(notice).Handle);}
 void ToggleGameInput(){bool returning=gameInputLocked;SetGameInput(!gameInputLocked);if(returning){if(browserWindow!=null&&browserWindow.IsVisible){browserWindow.Activate();BringCursorTo(browserWindow);}else{Reveal();BringCursorTo(this);}}}

 // Окна мини-игр с рамкой Windows не умеют пропускать мышь, поэтому на время режима игры сворачиваются.
 readonly Dictionary<Window,WindowState> parkedGames=new Dictionary<Window,WindowState>();
 void ParkGameWindows(bool park){
  if(park){foreach(var game in new Window[]{pigWindow,runner3DWindow})if(game!=null&&game.IsVisible&&game.WindowState!=WindowState.Minimized){parkedGames[game]=game.WindowState;game.WindowState=WindowState.Minimized;}}
  else{foreach(var pair in parkedGames)if(pair.Key.IsVisible&&pair.Key.WindowState==WindowState.Minimized)pair.Key.WindowState=pair.Value;parkedGames.Clear();}
 }
 // Повторное нажатие: игра могла удерживать курсор у себя, поэтому освобождаем его
 // и ставим на браузер, если он был в стороне.
 void BringCursorTo(Window window){
  if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;
  ClipCursor(IntPtr.Zero);var cursor=System.Windows.Forms.Cursor.Position;var area=PixelBounds(window);
  if(!area.IsEmpty&&!area.Contains(new Point(cursor.X,cursor.Y)))System.Windows.Forms.Cursor.Position=new System.Drawing.Point((int)(area.X+area.Width/2),(int)(area.Y+area.Height/2));
 }
 static Rect PixelBounds(Window window){
  if(window==null||!window.IsVisible||window.WindowState==WindowState.Minimized||PresentationSource.FromVisual(window)==null)return Rect.Empty;
  return new Rect(window.PointToScreen(new Point(0,0)),window.PointToScreen(new Point(window.ActualWidth,window.ActualHeight)));
 }
 // В режиме игры курсор не виден, пока он находится над окнами Companion.
 System.Windows.Threading.DispatcherTimer cursorTimer;bool cursorHidden,cursorReady;
 void StartCursorHiding(){
  if(data.HideCursorInGame==false)return;
  try{if(!cursorReady)cursorReady=MagInitialize();}catch(DllNotFoundException){}if(!cursorReady)return;
  if(cursorTimer==null){cursorTimer=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(30)};cursorTimer.Tick+=(s,e)=>UpdateCursorHiding();}
  cursorTimer.Start();UpdateCursorHiding();
 }
 void UpdateCursorHiding(){
  var at=System.Windows.Forms.Cursor.Position;var point=new Point(at.X,at.Y);
  // Окно цен и выбор области, открытые уже в режиме игры, остаются рабочими: там курсор нужен.
  bool working=priceSnip!=null||(priceWindow!=null&&priceInputGate!=null&&!priceInputGate.Locked&&PixelBounds(priceWindow).Contains(point));
  bool over=gameInputLocked&&!working&&new Window[]{this,browserWindow,priceWindow,quickNoteWindow,notice}.Concat(widgets).Any(w=>PixelBounds(w).Contains(point));
  if(over!=cursorHidden&&MagShowSystemCursor(!over))cursorHidden=over;
 }
 void StopCursorHiding(){if(cursorTimer!=null)cursorTimer.Stop();if(cursorReady){MagShowSystemCursor(true);cursorHidden=false;MagUninitialize();cursorReady=false;}}
 [DllImport("user32.dll")] static extern bool ClipCursor(IntPtr area);
 [DllImport("Magnification.dll")] static extern bool MagInitialize();
 [DllImport("Magnification.dll")] static extern bool MagUninitialize();
 [DllImport("Magnification.dll")] static extern bool MagShowSystemCursor(bool show);
 void SetGameInput(bool locked){
  if(gameInputLocked==locked)return;
  if(locked)CloseMiniPanel();if(mainInputGate==null)mainInputGate=new CompanionInputGate(this);
  try{
   foreach(var widget in widgets)widget.InputLocked=locked;if(priceInputGate!=null)priceInputGate.Locked=locked;if(quickInputGate!=null)quickInputGate.Locked=locked;mainInputGate.Locked=locked;if(browserWindow!=null)browserWindow.InputLocked=locked;if(noticeInputGate!=null)noticeInputGate.Locked=locked;
   gameInputLocked=locked;if(locked){CloseCardGames();CloseHelp();SuspendArcade();HideMiniDock(true);if(lastExternalWindow!=IntPtr.Zero&&IsWindow(lastExternalWindow))SetForegroundWindow(lastExternalWindow);}
  }catch{foreach(var widget in widgets)widget.InputLocked=false;mainInputGate.Locked=false;if(browserWindow!=null)browserWindow.InputLocked=false;if(noticeInputGate!=null)noticeInputGate.Locked=false;gameInputLocked=false;StopCursorHiding();throw;}
  if(locked)StartCursorHiding();else StopCursorHiding();ParkGameWindows(locked);UpdateOverlayHelp();
 }
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
}
