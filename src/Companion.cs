using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

public class Todo { public string Id {get;set;} public string Title {get;set;} public bool Done {get;set;} }
public class Countdown { public string Id {get;set;} public string Title {get;set;} public double Duration {get;set;} public double Remaining {get;set;} public long End {get;set;} public bool Alerted {get;set;} }
public class Entry { public string Id {get;set;} public string Title {get;set;} public double Amount {get;set;} public bool Income {get;set;} public DateTime Date {get;set;} }
public class CasinoEntry { public string Id {get;set;} public string Activity {get;set;} public double Stake {get;set;} public double Returned {get;set;} public DateTime Date {get;set;} }
public class Memo { public string Id {get;set;} public string Title {get;set;} public string Body {get;set;} public DateTime Updated {get;set;} }
public class Profile {
 public int Runner3DRecord {get;set;} public int? BlackjackChips {get;set;} public bool? AutoCheckUpdates {get;set;} public bool TutorialSeen {get;set;} public int FlightRecord {get;set;} public int RunnerRecord {get;set;} public string BrowserHome {get;set;}
 public double? BrowserVolume {get;set;}
 public string QuickNoteHotkey {get;set;} public List<CompanionWidgetState> Widgets {get;set;} public string ShowHotkey {get;set;} public string InputHotkey {get;set;}
 public bool? BackgroundVideo {get;set;} public bool? HideCursorInGame {get;set;} public bool? Adblock {get;set;} public bool? AdblockAutoUpdate {get;set;} public long AdblockChecked {get;set;} public List<string> AdblockOffSites {get;set;}
 public string PriceHotkey {get;set;} public string PriceServer {get;set;} public string PriceServerName {get;set;} public string PriceGender {get;set;} public List<string> PriceFavorites {get;set;}
 public string AccentColor {get;set;}
 public List<string> SectionOrder {get;set;}
 public List<string> GameOrder {get;set;}
 public List<Memo> Notes {get;set;}
 public string MiniKind {get;set;} public string MiniId {get;set;} public double MiniWidth {get;set;}
 public List<Todo> Tasks {get;set;}
 public List<Countdown> Timers {get;set;}
 public List<Entry> Entries {get;set;}
 public List<CasinoEntry> Casino {get;set;}
 public System.Collections.Generic.List<SavingsGoal> Goals {get;set;} public bool GoalsMigrated {get;set;}
 public double? MiniGameVolume {get;set;}
 public string GoalName {get;set;} public double Current {get;set;} public double Target {get;set;}
 public string Theme {get;set;} public double Density {get;set;}
 public string Wallpaper {get;set;} public double WallpaperOpacity {get;set;} public bool? ScenicWallpaper {get;set;} public bool? FlatLook {get;set;} public double? WindowWidth {get;set;} public double? WindowHeight {get;set;} public double? WallpaperZoom {get;set;} public double? WallpaperX {get;set;} public double? WallpaperY {get;set;}
 public bool Sound {get;set;} public bool Top {get;set;}
 public Profile(){Goals=new List<SavingsGoal>();Notes=new List<Memo>();MiniKind="timer";MiniId="";Tasks=new List<Todo>();Timers=new List<Countdown>();Entries=new List<Entry>();Casino=new List<CasinoEntry>();GoalName="";Theme="strict";Density=1;Wallpaper="";WallpaperOpacity=.3;Sound=true;Top=true;}
}
public partial class Companion : Window {
 static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"data");
 static readonly string ProfileFile = Path.Combine(Folder,"profile.json");
 readonly JavaScriptSerializer json = new JavaScriptSerializer {MaxJsonLength=5000000};
 Profile data = new Profile();
 readonly Grid root = new Grid(); readonly Image wallpaper = new Image {Stretch=Stretch.UniformToFill,IsHitTestVisible=false};
 StackPanel tasks, timers, ledger; TextBlock feedback;
 TextBox taskInput, timerInput, minutes, goalName, current, target, amount, comment;
 TabControl tabs; Forms.NotifyIcon tray; DispatcherTimer ticker; HwndSource source;
 readonly Dictionary<string,TextBlock> clocks = new Dictionary<string,TextBlock>();
 bool exiting, compact, ready; long noticeUntil; Window notice; System.Threading.Mutex mutex;
 System.Threading.EventWaitHandle showEvent;
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 static long Now {get{return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();}}
 static SolidColorBrush Brush(string color){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));}
 static void Resource(FrameworkElement e,DependencyProperty p,string key){e.SetResourceReference(p,key);}
 TextBlock Text(string text,double size=13,string color="Text") {var t=new TextBlock {Text=text,FontWeight=size>=15?FontWeights.SemiBold:FontWeights.Normal,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};Resource(t,TextBlock.ForegroundProperty,color);return t;}
 Button Btn(string text,Action action,bool accent=false){var b=new Button {Content=text,Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,0,6,6),Cursor=Cursors.Hand,BorderThickness=new Thickness(1),BorderBrush=Brushes.Transparent,FontSize=13,MinHeight=34};Resource(b,Control.BackgroundProperty,accent?"AccentFill":"Field");Resource(b,Control.ForegroundProperty,accent?"AccentText":"Text");b.Click+=(s,e)=>action();MotionButton(b);return b;}
 TextBox Input(string hint,string value=""){var b=new TextBox{Text=value,ToolTip=hint,Tag=hint,Padding=new Thickness(9,7,9,7),Margin=new Thickness(0,0,0,8),BorderThickness=new Thickness(1),BorderBrush=Brushes.Transparent,FontSize=13,MinHeight=34,MinWidth=30,MaxLength=120};AutomationProperties.SetName(b,hint);Resource(b,Control.BackgroundProperty,"Field");Resource(b,Control.ForegroundProperty,"Text");Resource(b,TextBoxBase.CaretBrushProperty,"Accent");return b;}
 Border Card(UIElement child){var b=new Border{Child=child,Padding=new Thickness(12),Margin=new Thickness(0,0,0,10),CornerRadius=new CornerRadius(8)};Resource(b,Border.BackgroundProperty,"Panel");return b;}
 StackPanel Stack(){return new StackPanel();}
 StackPanel Row(params UIElement[] children){var p=new StackPanel{Orientation=Orientation.Horizontal};foreach(var c in children)p.Children.Add(c);return p;}
 string Cash(double n){var ru=System.Globalization.CultureInfo.GetCultureInfo("ru-RU");double rounded=Math.Round(n,2);return "$ "+rounded.ToString(rounded==Math.Floor(rounded)?"N0":"N2",ru);}
 double Number(TextBox b,bool positive){double v;if(!Double.TryParse(b.Text.Replace(" ","").Replace("\u00a0","").Replace(',','.'),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v)||Double.IsNaN(v)||Double.IsInfinity(v)||v<0||v>1e12||(positive&&v<=0))throw new Exception("Введите корректную положительную сумму (без разделителей).");return v;}
 void Safe(Action action){try{action();}catch(Exception e){Say(e.Message);}}
 bool Valid(Profile p){return p!=null&&ValidWallpaperPlacement(p)&&ValidSavingsGoals(p)&&ValidExtras(p)&&p.Tasks!=null&&p.Timers!=null&&p.Entries!=null&&p.Tasks.Count<=10000&&p.Timers.Count<=1000&&p.Entries.Count<=50000&&p.Tasks.Select(t=>t==null?null:t.Id).Distinct().Count()==p.Tasks.Count&&p.Timers.Select(t=>t==null?null:t.Id).Distinct().Count()==p.Timers.Count&&p.Entries.Select(t=>t==null?null:t.Id).Distinct().Count()==p.Entries.Count&&p.Tasks.All(t=>t!=null&&!String.IsNullOrWhiteSpace(t.Id)&&t.Title!=null)&&p.Timers.All(t=>t!=null&&!String.IsNullOrWhiteSpace(t.Id)&&t.Title!=null&&t.Duration>0&&!Double.IsInfinity(t.Duration)&&!Double.IsNaN(t.Duration)&&t.Remaining>=0&&!Double.IsInfinity(t.Remaining)&&!Double.IsNaN(t.Remaining)&&t.End>=0)&&p.Entries.All(t=>t!=null&&!String.IsNullOrWhiteSpace(t.Id)&&t.Title!=null&&t.Amount>0&&t.Amount<=1e12)&&p.Density>=.2&&p.Density<=1&&p.WallpaperOpacity>=0&&p.WallpaperOpacity<=.5&&p.Current>=0&&p.Target>=0&&p.Current<=1e12&&p.Target<=1e12;}
 string loadWarning;
 void Load(){if(!File.Exists(ProfileFile)&&!File.Exists(ProfileFile+".bak"))return;try{var p=json.Deserialize<Profile>(File.ReadAllText(ProfileFile));if(!Valid(p))throw new Exception();data=p;NormalizeDates(data);}catch{loadWarning="Основное сохранение повреждено. ";try{var p=json.Deserialize<Profile>(File.ReadAllText(ProfileFile+".bak"));if(!Valid(p))throw new Exception();data=p;NormalizeDates(data);loadWarning+="Восстановлена предыдущая копия.";}catch{loadWarning+="Используйте импорт резервной копии. Исходный файл сохранён.";try{File.Copy(ProfileFile,ProfileFile+".damaged-"+DateTime.Now.ToString("yyyyMMddHHmmss"),false);}catch{}}}}
 void Save(){TrySave();}
 bool TrySave(){try{Directory.CreateDirectory(Folder);var tmp=ProfileFile+".tmp";File.WriteAllText(tmp,json.Serialize(data),System.Text.Encoding.UTF8);RetryIo(()=>{if(File.Exists(ProfileFile))File.Replace(tmp,ProfileFile,ProfileFile+".bak",true);else File.Move(tmp,ProfileFile);});return true;}catch(Exception e){Say("Не удалось сохранить: "+e.Message);return false;}}
 public Companion(){
  showEvent=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,"Local\\MajesticDailyCompanionShowV1");bool created;mutex=new System.Threading.Mutex(true,"Local\\MajesticDailyCompanionV1",out created);if(!created){showEvent.Set();showEvent.Dispose();mutex.Dispose();Environment.Exit(0);}
  Log("load");Load();MigrateNeonPreferences();Title="Majestic Companion · "+GetType().Assembly.GetName().Version.ToString(3);MinWidth=410;MinHeight=350;WindowStartupLocation=WindowStartupLocation.CenterScreen;WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brush("#00000000");ResizeMode=ResizeMode.CanResize;CompanionResize.Attach(this);Topmost=data.Top;FontFamily=new FontFamily("Segoe UI");FontSize=13;
  Log("build");Build();Log("theme");Theme();ApplyWallpaper();Log("tray");SetupTray();
  SourceInitialized+=(s,e)=>{source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);source.AddHook(Hook);InitializeHotkeys();SchedulePriceSelfTest();};
  InitializeWidgets();InitializeUpdates();Closing+=ClosingApplication;
  Closed+=(s,e)=>{CloseWidgets();if(pigWindow!=null)pigWindow.Close();if(browserWindow!=null)browserWindow.Close();if(source!=null){UnregisterHotKey(source.Handle,17);UnregisterHotKey(source.Handle,18);UnregisterHotKey(source.Handle,19);UnregisterHotKey(source.Handle,20);}if(priceWindow!=null)priceWindow.Close();ClosePriceWeb();StopCursorHiding();if(ticker!=null)ticker.Stop();if(notice!=null)notice.Close();tray.Visible=false;tray.Dispose();showEvent.Dispose();mutex.ReleaseMutex();mutex.Dispose();};
  ticker=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};ticker.Tick+=(s,e)=>Tick();ticker.Start();Log("render");RenderAll();ready=true;if(loadWarning!=null)Say(loadWarning);Log("ready");
 }
 IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){if(gameInputLocked&&msg==0x84){handled=true;return new IntPtr(-1);}IntPtr result;if(HandleMiniResize(msg,w,l,out result)){handled=true;return result;}if(msg==0x312&&w.ToInt32()>=17&&w.ToInt32()<=20){RunHotkey(w.ToInt32());handled=true;}return IntPtr.Zero;}
 void Toggle(){if(gameInputLocked)Reveal();else if(IsVisible&&WindowState!=WindowState.Minimized)Hide();else Reveal();}
 void Reveal(){if(startupSplashPending)return;SetGameInput(false);Show();WindowState=WindowState.Normal;Activate();}
 void SetupTray(){tray=new Forms.NotifyIcon{Text="Majestic Companion · Ctrl+Shift+M",Icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location),Visible=true};var menu=new Forms.ContextMenuStrip();menu.Items.Add("Показать / скрыть",null,(s,e)=>Dispatcher.Invoke((Action)Toggle));menu.Items.Add("Режим игры / управление мышью",null,(s,e)=>Dispatcher.Invoke((Action)(()=>Safe(ToggleGameInput))));menu.Items.Add("Быстрая заметка",null,(s,e)=>Dispatcher.Invoke((Action)OpenQuickNote));menu.Items.Add("Цена по скриншоту",null,(s,e)=>Dispatcher.Invoke((Action)(()=>Safe(StartPriceCheck))));menu.Items.Add("Проверить уведомление",null,(s,e)=>Dispatcher.Invoke((Action)(()=>Notify("Всё работает. Играем дальше!"))));menu.Items.Add("Выйти",null,(s,e)=>Dispatcher.Invoke((Action)RequestExit));tray.ContextMenuStrip=menu;tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Dispatcher.Invoke((Action)Toggle);};}
 void Tab(string title,UIElement body){tabs.Items.Add(new TabItem{Header=title,Focusable=false,Content=PageScroll(body)});}
 void AddTimer(){if(data.Timers.Count>=1000){Say("Можно сохранить до 1000 таймеров. Удали ненужные.");return;}var title=timerInput.Text.Trim();if(title.Length==0)title="Таймер";try{long now=Now;long end=ResolveTimerInput(timerDate==null?"":timerDate.Text,timerHours==null?"0":timerHours.Text,minutes.Text,DateTimeOffset.FromUnixTimeMilliseconds(now),TimeZoneInfo.Local);double duration=end-now;var added=new Countdown{Id=Guid.NewGuid().ToString(),Title=title,Duration=duration,Remaining=duration,End=end};data.Timers.Add(added);if(!TrySave()){data.Timers.Remove(added);return;}RenderTimers();timerInput.Text="";Say("Напомним "+DateTimeOffset.FromUnixTimeMilliseconds(end).LocalDateTime.ToString("dd.MM.yyyy в HH:mm")+".");}catch(ArgumentException e){Say(e.Message);}}
 void AddTask(){if(data.Tasks.Count>=10000){Say("Можно сохранить до 10000 дел. Удали ненужные.");return;}var t=taskInput.Text.Trim();if(t.Length==0){Say("Введи название дела.");return;}var added=new Todo{Id=Guid.NewGuid().ToString(),Title=t};data.Tasks.Add(added);if(!TrySave()){data.Tasks.Remove(added);return;}taskInput.Text="";RenderTasks();}
 void AddEntry(bool income){if(data.Entries.Count>=50000)throw new Exception("Можно сохранить до 50000 операций. Удали ненужные.");var a=Number(amount,true);var t=comment.Text.Trim();if(t.Length==0)t=income?"Доход":"Расход";var added=new Entry{Id=Guid.NewGuid().ToString(),Title=t,Amount=a,Income=income,Date=DateTime.Now};data.Entries.Add(added);if(!TrySave()){data.Entries.Remove(added);return;}amount.Text="";comment.Text="";RenderLedger();Say("Операция записана.");}
 void ApplyWallpaper(){
  UpdateWallpaperTransform();wallpaper.Source=null;wallpaper.Opacity=data.WallpaperOpacity;
  if(String.IsNullOrWhiteSpace(data.Wallpaper))ApplyScenicWallpaper();else try{var f=Path.GetFullPath(Path.Combine(Folder,data.Wallpaper));if(f.StartsWith(Path.GetFullPath(Folder)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))wallpaper.Source=ReadWallpaperBitmap(f);}catch{Say("Не удалось загрузить фон. Выбери изображение заново.");}
  if(wallpaperOptions!=null)wallpaperOptions.Visibility=wallpaper.Source==null?Visibility.Collapsed:Visibility.Visible;ApplyMiniTransparency();
 }
 void ChooseWallpaper(){var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Изображения|*.png;*.jpg;*.jpeg;*.bmp"};if(dlg.ShowDialog(this)!=true)return;SetWallpaperFromFile(dlg.FileName);}
 BitmapImage ReadWallpaperBitmap(string file){var bmp=new BitmapImage();using(var stream=File.OpenRead(file)){bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=stream;bmp.DecodePixelWidth=1000;bmp.EndInit();}bmp.Freeze();return bmp;}
 void SetWallpaperFromFile(string file){var f=new FileInfo(file);if(f.Length>20*1024*1024)throw new Exception("Выбери изображение размером до 20 МБ.");ReadWallpaperBitmap(f.FullName);Directory.CreateDirectory(Folder);var name="wallpaper"+f.Extension.ToLowerInvariant();var dest=Path.Combine(Folder,name);if(!String.Equals(f.FullName,dest,StringComparison.OrdinalIgnoreCase))File.Copy(f.FullName,dest,true);data.Wallpaper=name;ApplyWallpaper();Save();Say("Твой фон установлен.");}
 void Export(){var dlg=new Microsoft.Win32.SaveFileDialog{Filter="Резервная копия|*.json",FileName="majestic-backup-"+DateTime.Now.ToString("yyyy-MM-dd")+".json"};if(dlg.ShowDialog(this)==true){File.WriteAllText(dlg.FileName,json.Serialize(data),System.Text.Encoding.UTF8);Say("Копия сохранена. Картинку фона переносите отдельно с папкой data.");}}
 void Import(){var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Резервная копия|*.json"};if(dlg.ShowDialog(this)!=true)return;if(new FileInfo(dlg.FileName).Length>5000000)throw new Exception("Файл слишком большой.");var p=json.Deserialize<Profile>(File.ReadAllText(dlg.FileName));if(!Valid(p))throw new Exception("Это не резервная копия Companion или файл повреждён.");if(MessageBox.Show(this,"Заменить текущие данные резервной копией?","Импорт",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;ClearUndo();ClearNote();data=p;NormalizeDates(data);MigrateNeonPreferences();if(miniGameVolume!=null)miniGameVolume.Percent=data.MiniGameVolume??60;blackjackGame=null;durakGame=null;Save();Theme();UpdateArcadeRecords();RestoreWidgets();ApplyWallpaper();SyncSettings();Topmost=data.Top;ClearSavingsEditor();RenderAll();foreach(var panel in new[]{pricePageParts,priceWindowParts})if(panel!=null)ShowServerLabel(panel);ShowGenderLabels();MarketChanged();Say("Данные восстановлены.");}
 new double Left(Countdown t){return Math.Max(0,t.End==0?t.Remaining:t.End-Now);}
 string Clock(double ms){long seconds=(long)Math.Ceiling(Math.Max(0,ms)/1000);return (seconds>=3600?(seconds/3600).ToString("00")+":":"")+((seconds%3600)/60).ToString("00")+":"+(seconds%60).ToString("00");}
 void RenderGoal(){RenderSavingsGoals();}
 string Signed(double n){return (n>0?"+ ":n<0?"− ":"")+Cash(Math.Abs(n));}
 void RenderAll(){ApplySectionOrder();ApplyGameOrder();RenderTasks();RenderTimers();RenderLedger();RenderGoal();RenderNotes();TickMini();}
 void Tick(){TrackExternalWindow();if(showEvent!=null&&showEvent.WaitOne(0))Reveal();var expired=new List<Countdown>();foreach(var t in data.Timers){var left=Left(t);if(clocks.ContainsKey(t.Id))clocks[t.Id].Text=left<=0?"Готово":Clock(left);if(left<=0&&t.End>0&&!t.Alerted){t.Alerted=true;expired.Add(t);}}if(expired.Count>0){Save();Notify(String.Join("\n",expired.Select(t=>t.Title)),expired);}if(notice!=null&&Now>noticeUntil){notice.Close();notice=null;}Summary();UpdateTimerVisuals();TickMini();TickWidgets();SyncMiniDock();}
 void Notify(string message,List<Countdown> snooze=null){if(data.Sound)System.Media.SystemSounds.Exclamation.Play();if(tray!=null)tray.ShowBalloonTip(8000,"Таймер завершён",message.Length>230?message.Substring(0,230):message,Forms.ToolTipIcon.Info);if(notice!=null)notice.Close();notice=new Window{Resources=Resources,FontFamily=FontFamily,Title="Majestic · Таймер завершён",Width=345,SizeToContent=SizeToContent.Height,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brush("#00000000"),Topmost=true,ShowInTaskbar=false,ShowActivated=false,ResizeMode=ResizeMode.NoResize};var p=new StackPanel();var title=new TextBlock{Text="Время вышло",Foreground=(Brush)Resources["Accent"],FontSize=14,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)};p.Children.Add(title);p.Children.Add(new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,Foreground=Brush("#FFFFFF"),FontSize=14,Margin=new Thickness(0,0,0,12)});var close=new Button{Content="Понятно",Padding=new Thickness(10,7,10,7),Background=(Brush)Resources["Accent"],Foreground=(Brush)Resources["AccentText"]};close.Click+=(s,e)=>{if(notice!=null){notice.Close();notice=null;}};if(snooze!=null&&snooze.Count>0){var later=new Button{Content="Ещё 5 мин",Padding=new Thickness(10,7,10,7),Margin=new Thickness(8,0,0,0),Background=Brush("#33FFFFFF"),Foreground=Brush("#FFFFFF"),ToolTip="Отложить напоминание на 5 минут"};later.Click+=(s,e)=>{SnoozeTimers(snooze,5);if(notice!=null){notice.Close();notice=null;}};p.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Children={close,later}});}else p.Children.Add(close);notice.Content=new Border{Background=(Brush)Resources["DockBg"],BorderBrush=(Brush)Resources["AccentLine"],BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(16),Child=p};notice.Left=SystemParameters.WorkArea.Right-365;notice.Top=SystemParameters.WorkArea.Bottom-230;noticeUntil=Now+(snooze!=null&&snooze.Count>0?30000:12000);noticeInputGate=new CompanionInputGate(notice);noticeInputGate.Locked=gameInputLocked;notice.Show();notice.UpdateLayout();notice.Top=Math.Max(SystemParameters.WorkArea.Top+12,SystemParameters.WorkArea.Bottom-notice.ActualHeight-20);}
 static void Log(string text){try{File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"startup.log"),DateTime.Now.ToString("HH:mm:ss ")+text+Environment.NewLine);}catch{}}
 [STAThread] public static void Main(string[] args){RunWithSplash();}
}

