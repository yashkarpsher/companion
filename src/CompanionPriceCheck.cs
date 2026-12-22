using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

// «Цена по скриншоту»: игрок обводит название предмета на экране, Windows распознаёт
// текст, а Companion ищет предмет в таблице цен маркетплейса Fletcher Wiki
// (продажи за последние 30 дней, по каждому серверу).

public class FletcherPriceServer {public string serverId{get;set;}public string serverName{get;set;}public double totalCount{get;set;}public double soldCount{get;set;}public double averagePrice{get;set;}public double minPrice{get;set;}public double maxPrice{get;set;}}
public class FletcherPriceRow {public string key{get;set;}public string category{get;set;}public string name{get;set;}public string image{get;set;}public string gender{get;set;}public string clothesType{get;set;}public double totalCount{get;set;}public double soldCount{get;set;}public double averagePrice{get;set;}public double minPrice{get;set;}public double maxPrice{get;set;}public List<FletcherPriceServer> servers{get;set;}}
public class FletcherPriceResponse {public string status{get;set;}public string updatedAt{get;set;}public int total{get;set;}public List<FletcherPriceRow> rows{get;set;}}
public sealed class FletcherLookup {public List<FletcherPriceRow> Matches=new List<FletcherPriceRow>();public string UpdatedAt;public bool Exact;}

public static class FletcherPrices {
 public const string SiteUrl="https://fletcher-wiki.com/majestic/marketplace-prices";
 // Путь запроса, который делает строка поиска на странице цен.
 public const string ApiPath="/api/marketplace/prices?categories=all&clothesTypes=all&server=all&source=&sort=soldCount&dir=desc&page=1&project=majestic";
 static readonly Dictionary<string,KeyValuePair<DateTime,FletcherPriceResponse>> cache=new Dictionary<string,KeyValuePair<DateTime,FletcherPriceResponse>>();

 // Один запрос к таблице цен. Ответы хранятся 10 минут, чтобы не нагружать сайт.
 // Сам запрос выполняет страница сайта во встроенном браузере (fetchJson): напрямую
 // сайт отвечает программам «401» - у него защита от ботов, обходить её нельзя.
 public static async Task<FletcherPriceResponse> Search(string query,int limit,Func<string,Task<string>> fetchJson){
  string key=limit+"|"+query;KeyValuePair<DateTime,FletcherPriceResponse> hit;
  if(cache.TryGetValue(key,out hit)&&hit.Key>DateTime.UtcNow)return hit.Value;
  string text=await fetchJson(ApiPath+"&limit="+limit+"&search="+Uri.EscapeDataString(query));
  if(text==null||text.Length>4000000)throw new InvalidDataException("Сайт прислал неожиданный ответ.");
  FletcherPriceResponse result;
  try{result=new JavaScriptSerializer{MaxJsonLength=4000000}.Deserialize<FletcherPriceResponse>(text);}catch(Exception){throw new InvalidDataException("Сайт Fletcher Wiki изменил формат данных. Открой таблицу цен на сайте.");}
  if(result==null||result.rows==null||result.status!="ok")throw new InvalidDataException("Сайт Fletcher Wiki не отдал таблицу цен. Попробуй позже.");
  result.rows=result.rows.Where(r=>r!=null&&!String.IsNullOrWhiteSpace(r.name)).ToList();foreach(var row in result.rows)if(row.servers==null)row.servers=new List<FletcherPriceServer>();
  if(cache.Count>200)cache.Clear();cache[key]=new KeyValuePair<DateTime,FletcherPriceResponse>(DateTime.UtcNow.AddMinutes(10),result);
  return result;
 }

 // Поиск на сайте ищет сплошной кусок названия. Если распознавание ошиблось
 // хотя бы в одной букве, ищем по отдельным словам и выбираем похожие названия.
 public static async Task<FletcherLookup> Find(string text,Func<string,Task<string>> fetchJson){
  var lookup=new FletcherLookup();string query=CleanQuery(text);if(query.Length<2)return lookup;
  var found=new Dictionary<string,FletcherPriceRow>();
  Action<FletcherPriceResponse> add=r=>{if(lookup.UpdatedAt==null)lookup.UpdatedAt=r.updatedAt;foreach(var row in r.rows){string id=row.key??row.name+"|"+row.gender;if(!found.ContainsKey(id))found[id]=row;}};
  add(await Search(query,20,fetchJson));
  if(found.Count==0){
   var words=Normalize(query).Split(' ').Where(w=>w.Length>=4).Distinct().OrderByDescending(w=>w.Length).Take(3).ToList();
   foreach(var word in words)add(await Search(word,40,fetchJson));
   if(found.Count==0)foreach(var word in words.Where(w=>w.Length>=6))add(await Search(word.Substring(0,5),40,fetchJson));
  }
  string target=Normalize(query);
  lookup.Matches=found.Values.Select(r=>new KeyValuePair<double,FletcherPriceRow>(Score(target,Normalize(r.name)),r)).Where(p=>p.Key>=.34).OrderByDescending(p=>p.Key).ThenByDescending(p=>p.Value.soldCount).Take(8).Select(p=>p.Value).ToList();
  lookup.Exact=lookup.Matches.Count>0&&Normalize(lookup.Matches[0].name)==target;
  return lookup;
 }

 static readonly string latin="aceopxykmthb",cyrillic="асеорхукмтнв";
 // Текст с экрана: строки в одну, без мусора; латинские буквы-двойники внутри русских слов - в кириллицу.
 public static string CleanQuery(string text){
  text=Regex.Replace(text??""," *[\r\n]+ *"," ");text=Regex.Replace(text,@"[^\p{L}\p{Nd}\s\-\.']"," ");
  var words=Regex.Split(text.Trim(),@"\s+").Where(w=>w.Length>0).Select(w=>{if(!Regex.IsMatch(w,@"\p{IsCyrillic}"))return w;var chars=w.ToCharArray();for(int i=0;i<chars.Length;i++){int at=latin.IndexOf(Char.ToLowerInvariant(chars[i]));if(at>=0)chars[i]=Char.IsUpper(chars[i])?Char.ToUpperInvariant(cyrillic[at]):cyrillic[at];}return new string(chars);});
  string result=String.Join(" ",words).Trim(' ','-','.','\'');return result.Length>120?result.Substring(0,120):result;
 }
 public static string Normalize(string text){return Regex.Replace(Regex.Replace((text??"").ToLowerInvariant().Replace('ё','е'),@"[^\p{L}\p{Nd}]+"," "),@"\s+"," ").Trim();}
 public static double Score(string query,string name){
  if(query.Length==0||name.Length==0)return 0;if(query==name)return 1;
  double whole=1-(double)Distance(query,name)/Math.Max(query.Length,name.Length);
  // Слова названия, найденные в распознанном тексте (с допуском на ошибку в букве).
  var have=query.Split(' ');var need=name.Split(' ');double hit=need.Count(w=>have.Any(h=>h==w||(w.Length>=4&&1-(double)Distance(h,w)/Math.Max(h.Length,w.Length)>=.75)));
  double words=hit/need.Length*(.6+.4*Math.Min(1,(double)need.Length/have.Length));
  return Math.Max(whole,words*.95);
 }
 public static int Distance(string a,string b){var row=new int[b.Length+1];for(int j=0;j<=b.Length;j++)row[j]=j;for(int i=1;i<=a.Length;i++){int previous=row[0];row[0]=i;for(int j=1;j<=b.Length;j++){int saved=row[j];row[j]=Math.Min(Math.Min(row[j]+1,row[j-1]+1),previous+(a[i-1]==b[j-1]?0:1));previous=saved;}}return row[b.Length];}
}

public static class CompanionOcr {
 // Распознавание текста встроенным движком Windows 10/11, без интернета.
 public static async Task<string> Recognize(Drawing.Bitmap image){
  var engine=global::Windows.Media.Ocr.OcrEngine.TryCreateFromLanguage(new global::Windows.Globalization.Language("ru"));
  if(engine==null)engine=global::Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
  if(engine==null)throw new InvalidOperationException("В Windows нет языка для распознавания текста. Добавь русский язык: Параметры → Время и язык → Язык и регион.");
  // Мелкий игровой шрифт распознаётся лучше, если картинку увеличить.
  int scale=Math.Max(1,Math.Min(4,(int)Math.Ceiling(72.0/Math.Max(1,image.Height))));uint limit=global::Windows.Media.Ocr.OcrEngine.MaxImageDimension;while(scale>1&&(image.Width*scale>limit||image.Height*scale>limit))scale--;
  byte[] png;using(var big=new Drawing.Bitmap(image.Width*scale,image.Height*scale))using(var g=Drawing.Graphics.FromImage(big)){g.InterpolationMode=Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=Drawing.Drawing2D.PixelOffsetMode.HighQuality;g.DrawImage(image,0,0,big.Width,big.Height);using(var memory=new MemoryStream()){big.Save(memory,Drawing.Imaging.ImageFormat.Png);png=memory.ToArray();}}
  using(var stream=new global::Windows.Storage.Streams.InMemoryRandomAccessStream()){
   using(var writer=new global::Windows.Storage.Streams.DataWriter(stream.GetOutputStreamAt(0))){writer.WriteBytes(png);await Done(writer.StoreAsync());writer.DetachStream();}
   stream.Seek(0);
   var decoder=await Done(global::Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream));
   var bitmap=await Done(decoder.GetSoftwareBitmapAsync(global::Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,global::Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied));
   var result=await Done(engine.RecognizeAsync(bitmap));
   return String.Join("\n",result.Lines.Select(l=>l.Text));
  }
 }
 // Ожидание операции Windows без библиотек-обёрток (их нет в сборке .NET Framework).
 static Task<T> Done<T>(global::Windows.Foundation.IAsyncOperation<T> operation){
  var source=new TaskCompletionSource<T>();
  operation.Completed=(op,status)=>{if(status==global::Windows.Foundation.AsyncStatus.Completed)source.TrySetResult(op.GetResults());else if(status==global::Windows.Foundation.AsyncStatus.Error)source.TrySetException(op.ErrorCode);else source.TrySetCanceled();};
  return source.Task;
 }
}

// Затемнённый стоп-кадр экрана: обвести мышью область с названием.
public sealed class PriceSnipWindow : Window {
 readonly Drawing.Rectangle pixels;readonly Action<Drawing.Rectangle> done;readonly Action cancel;
 readonly System.Windows.Shapes.Path shade;readonly Rectangle frame;readonly RectangleGeometry hole=new RectangleGeometry();Point start;bool dragging,finished;
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
 public PriceSnipWindow(Drawing.Bitmap shot,Drawing.Rectangle bounds,Brush accent,Action<Drawing.Rectangle> picked,Action cancelled){
  pixels=bounds;done=picked;cancel=cancelled;
  Title="Companion · Выбор области";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=true;Cursor=Cursors.Cross;Background=Brushes.Black;
  Left=SystemParameters.VirtualScreenLeft;Top=SystemParameters.VirtualScreenTop;Width=SystemParameters.VirtualScreenWidth;Height=SystemParameters.VirtualScreenHeight;
  IntPtr handle=shot.GetHbitmap();BitmapSource frozen;try{frozen=Imaging.CreateBitmapSourceFromHBitmap(handle,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());frozen.Freeze();}finally{DeleteObject(handle);}
  var root=new Grid();root.Children.Add(new Image{Source=frozen,Stretch=Stretch.Fill});
  var everything=new RectangleGeometry(new Rect(0,0,Width,Height));var group=new GeometryGroup{FillRule=FillRule.EvenOdd};group.Children.Add(everything);group.Children.Add(hole);
  shade=new System.Windows.Shapes.Path{Data=group,Fill=new SolidColorBrush(Color.FromArgb(140,0,0,0)),IsHitTestVisible=false};root.Children.Add(shade);
  var canvas=new Canvas{IsHitTestVisible=false};frame=new Rectangle{Stroke=accent,StrokeThickness=2,Visibility=Visibility.Collapsed};canvas.Children.Add(frame);root.Children.Add(canvas);
  var hint=new Border{Background=new SolidColorBrush(Color.FromArgb(225,20,22,28)),CornerRadius=new CornerRadius(10),Padding=new Thickness(16,9,16,9),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,24,0,0),IsHitTestVisible=false,Child=new TextBlock{Text="Обведи мышкой название предмета  ·  Esc или правая кнопка - отмена",Foreground=Brushes.White,FontSize=15}};
  root.Children.Add(hint);Content=root;
  MouseLeftButtonDown+=(s,e)=>{start=e.GetPosition(this);dragging=true;CaptureMouse();Update(start);frame.Visibility=Visibility.Visible;};
  MouseMove+=(s,e)=>{if(dragging)Update(e.GetPosition(this));};
  MouseLeftButtonUp+=(s,e)=>{if(!dragging)return;dragging=false;ReleaseMouseCapture();var area=Selection(e.GetPosition(this));if(area.Width<6||area.Height<6){frame.Visibility=Visibility.Collapsed;hole.Rect=Rect.Empty;return;}Finish(area);};
  MouseRightButtonDown+=(s,e)=>Cancel();KeyDown+=(s,e)=>{if(e.Key==Key.Escape)Cancel();};Deactivated+=(s,e)=>{if(!finished&&!dragging)Cancel();};
  Loaded+=(s,e)=>{Activate();Focus();};
 }
 Rect Selection(Point end){return new Rect(start,end);}
 void Update(Point end){var area=Selection(end);hole.Rect=area;Canvas.SetLeft(frame,area.X);Canvas.SetTop(frame,area.Y);frame.Width=area.Width;frame.Height=area.Height;}
 void Finish(Rect area){
  if(finished)return;finished=true;double sx=pixels.Width/ActualWidth,sy=pixels.Height/ActualHeight;
  var picked=Drawing.Rectangle.Intersect(new Drawing.Rectangle((int)Math.Round(area.X*sx),(int)Math.Round(area.Y*sy),(int)Math.Round(area.Width*sx),(int)Math.Round(area.Height*sy)),new Drawing.Rectangle(0,0,pixels.Width,pixels.Height));
  Close();done(picked);
 }
 void Cancel(){if(finished)return;finished=true;Close();cancel();}
}

public partial class Companion {
 Window priceWindow,priceSnip;TextBox priceQuery;TextBlock priceStatus,priceFooter;StackPanel priceBody;int priceRequest;
 FletcherPriceRow priceRow;List<FletcherPriceRow> priceMatches=new List<FletcherPriceRow>();string priceUpdated;IntPtr priceReturnWindow;
 CompanionHotkey priceBinding;TextBox priceKeyEditor;bool priceHotkeyRegistered;
 CompanionHotkey PriceBinding {get{return priceBinding??CompanionHotkey.OrDefault(data.PriceHotkey,"Ctrl+Shift+P");}}

 // Служебная проверка без мыши: --price-text=<название> или --price-image=<файл.png>.
 void RunPriceSelfTest(){
  foreach(var arg in Environment.GetCommandLineArgs()){
   if(arg=="--price-snip"){StartPriceCheck();return;}
   if(arg.StartsWith("--price-page=")){string text=arg.Substring(13);ShowWorkspacePrices();pricePageParts.Query.Text=text;RunPriceSearch(text);return;}
   if(arg.StartsWith("--price-text=")){string text=arg.Substring(13);ShowPriceWindow(null,text);RunPriceSearch(text);return;}
   if(arg.StartsWith("--price-image=")){Drawing.Bitmap image;try{using(var file=new Drawing.Bitmap(arg.Substring(14)))image=new Drawing.Bitmap(file);}catch(Exception error){Say("Тест цены: "+error.Message);return;}var area=Forms.Screen.PrimaryScreen.WorkingArea;RecognizeAndSearch(image,new Rect(area.Left+area.Width/2-image.Width/2,area.Top+120,image.Width,image.Height));return;}
  }
 }
 void RegisterPriceKey(){Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,(Action)(()=>{if(startupSplashPending){var wait=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};wait.Tick+=(s,e)=>{if(startupSplashPending)return;wait.Stop();RunPriceSelfTest();};wait.Start();}else RunPriceSelfTest();}));priceBinding=PriceBinding;priceHotkeyRegistered=RegisterHotKey(source.Handle,20,0x4000|PriceBinding.Modifiers,(uint)PriceBinding.VirtualKey);if(!priceHotkeyRegistered)Say("Клавиши проверки цены ("+PriceBinding+") заняты. Выбери другие в настройках.");}
 void ChangePriceKey(string text){
  var next=CompanionHotkey.Parse(text);string name=next.ToString();if(name==ShowBinding.ToString()||name==InputBinding.ToString()||name==QuickBinding.ToString())throw new ArgumentException("Это сочетание уже занято другой функцией Companion.");
  if(source==null)throw new InvalidOperationException("Окно ещё запускается. Повтори сохранение.");
  var old=PriceBinding;UnregisterHotKey(source.Handle,20);
  if(!RegisterHotKey(source.Handle,20,0x4000|next.Modifiers,(uint)next.VirtualKey)){priceHotkeyRegistered=RegisterHotKey(source.Handle,20,0x4000|old.Modifiers,(uint)old.VirtualKey);throw new ArgumentException("Сочетание занято Windows или другой программой. Прежние клавиши сохранены.");}
  priceHotkeyRegistered=true;priceBinding=next;data.PriceHotkey=name;Save();Say("Проверка цены: "+name);
 }
 void PriceCheckSettings(StackPanel body){
  body.Children.Add(Text("Цена по скриншоту",17));
  body.Children.Add(Text("Нажми сочетание в игре и обведи название предмета. Companion распознает текст и покажет цены маркетплейса с Fletcher Wiki: сколько продано за 30 дней, средняя, минимальная и максимальная цена, по твоему серверу и по всем.",11,"Muted"));
  priceKeyEditor=HotkeyEditor("Клавиши проверки цены",PriceBinding.ToString(),()=>PriceBinding.ToString(),ChangePriceKey);body.Children.Add(priceKeyEditor);
  body.Children.Add(Row(Btn("Сохранить сочетание",()=>Safe(()=>ChangePriceKey(priceKeyEditor.Text))),Btn("Найти по названию",()=>ShowPriceWindow(null,""))));
 }

 // ---- Шаг 1: стоп-кадр и выбор области ----
 void StartPriceCheck(){
  if(startupSplashPending||priceSnip!=null)return;
  if(priceWindow!=null)priceWindow.Close();
  priceReturnWindow=GetForegroundWindow();if(OurWindow(priceReturnWindow))priceReturnWindow=lastExternalWindow;
  var bounds=Forms.SystemInformation.VirtualScreen;Drawing.Bitmap shot;
  try{shot=new Drawing.Bitmap(bounds.Width,bounds.Height,Drawing.Imaging.PixelFormat.Format32bppRgb);using(var g=Drawing.Graphics.FromImage(shot))g.CopyFromScreen(bounds.Left,bounds.Top,0,0,bounds.Size);}
  catch(Exception error){Say("Не удалось сделать снимок экрана: "+error.Message);return;}
  var snip=new PriceSnipWindow(shot,bounds,(Brush)Resources["Accent"],area=>{priceSnip=null;Drawing.Bitmap part=null;try{part=shot.Clone(area,shot.PixelFormat);}catch(Exception){}shot.Dispose();if(part==null)return;var place=new Rect(bounds.Left+area.Left,bounds.Top+area.Top,area.Width,area.Height);RecognizeAndSearch(part,place);},()=>{priceSnip=null;shot.Dispose();if(priceHidMain){priceHidMain=false;Reveal();}else ReturnToGame();});
  priceSnip=snip;snip.Show();
 }
 void ReturnToGame(){if(priceReturnWindow!=IntPtr.Zero&&IsWindow(priceReturnWindow))SetForegroundWindow(priceReturnWindow);}

 // ---- Шаг 2: распознавание ----
 async void RecognizeAndSearch(Drawing.Bitmap part,Rect pixelArea){
  ShowPriceWindow(pixelArea,null);priceStatus.Text="Распознаём текст…";int request=++priceRequest;string text;
  try{text=await CompanionOcr.Recognize(part);}catch(Exception error){if(request==priceRequest)ShowPriceProblem("Не удалось распознать текст: "+error.Message);return;}finally{part.Dispose();}
  if(request!=priceRequest||priceBody==null)return;
  string query=FletcherPrices.CleanQuery(text);priceQuery.Text=query;
  if(query.Length<2){ShowPriceProblem("Текст не распознан. Обведи только название, крупнее, или впиши его в поле выше.");priceQuery.Focus();return;}
  RunPriceSearch(query);
 }

 // ---- Шаг 3: поиск и вывод ----
 async void RunPriceSearch(string query){
  if(priceBody==null)return;query=FletcherPrices.CleanQuery(query);if(query.Length<2){priceStatus.Text="Впиши название предмета.";return;}
  int request=++priceRequest;priceStatus.Text="Ищем «"+query+"» на Fletcher Wiki…";priceBody.Children.Clear();
  FletcherLookup lookup;
  try{lookup=await FletcherPrices.Find(query,PriceFetch);}
  catch(Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException){if(request==priceRequest)ShowPriceProblem("Нужен Microsoft Edge WebView2 Runtime (его же использует браузер Companion). Установи его с сайта Microsoft.");return;}
  catch(Exception error){if(request==priceRequest)ShowPriceProblem(error.Message);return;}
  if(request!=priceRequest||priceBody==null)return;
  priceMatches=lookup.Matches;if(lookup.UpdatedAt!=null)priceUpdated=lookup.UpdatedAt;
  if(priceMatches.Count==0){ShowPriceProblem("Ничего похожего на «"+query+"» в таблице цен нет. Поправь название в поле выше и нажми Enter.");return;}
  priceStatus.Text=lookup.Exact?"Найдено.":"Точного совпадения нет. Показан самый похожий предмет, ниже другие варианты.";
  ShowPriceRow(priceMatches[0]);
 }
 void ShowPriceProblem(string message){if(priceBody==null)return;priceStatus.Text=message;priceBody.Children.Clear();}

 // Панель цен (поиск, статус, результат, подвал). Одна и та же сборка используется
 // в окне поверх игры и на странице «Цены» главного окна; активна та, куда идёт вывод.
 sealed class PricePanelParts{public TextBox Query;public TextBlock Status,Footer;public StackPanel Body;public DockPanel Search,FooterRow;}
 PricePanelParts pricePageParts,priceWindowParts;
 void UsePriceParts(PricePanelParts parts){priceQuery=parts==null?null:parts.Query;priceStatus=parts==null?null:parts.Status;priceBody=parts==null?null:parts.Body;priceFooter=parts==null?null:parts.Footer;}
 PricePanelParts BuildPriceParts(){
  var parts=new PricePanelParts();
  parts.Search=new DockPanel();var find=Btn("Найти",()=>{UsePriceParts(parts);RunPriceSearch(parts.Query.Text);},true);find.Margin=new Thickness(6,0,0,8);find.MinHeight=44;DockPanel.SetDock(find,Dock.Right);parts.Search.Children.Add(find);
  parts.Query=Input("Название предмета");parts.Query.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;UsePriceParts(parts);RunPriceSearch(parts.Query.Text);}};parts.Search.Children.Add(parts.Query);
  parts.Status=Text("",11,"Muted");parts.Body=Stack();
  parts.FooterRow=new DockPanel{Margin=new Thickness(0,10,0,0)};var site=Btn("Открыть сайт",()=>Safe(()=>OpenBrowser(FletcherPrices.SiteUrl)));site.Margin=new Thickness(6,0,0,0);site.FontSize=11;site.MinHeight=28;site.Padding=new Thickness(10,4,10,4);DockPanel.SetDock(site,Dock.Right);parts.FooterRow.Children.Add(site);
  parts.Footer=Text("Данные Fletcher Wiki · продажи за последние 30 дней",10,"Muted");parts.Footer.Margin=new Thickness(0);parts.Footer.VerticalAlignment=VerticalAlignment.Center;parts.FooterRow.Children.Add(parts.Footer);
  return parts;
 }
 void ShowPriceWindow(Rect? pixelArea,string initial){
  if(priceWindow==null){
   var window=new Window{Title="Companion · Цена на маркетплейсе",Width=410,Height=600,MinWidth=320,MinHeight=300,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=true,ShowInTaskbar=false,ResizeMode=ResizeMode.CanResizeWithGrip,Resources=Resources};
   var layout=new Grid{Margin=new Thickness(16)};for(int i=0;i<5;i++)layout.RowDefinitions.Add(new RowDefinition{Height=i==3?new GridLength(1,GridUnitType.Star):GridLength.Auto});
   var header=new DockPanel{Margin=new Thickness(0,0,0,10)};var close=Btn("×",()=>{if(priceWindow!=null)priceWindow.Close();});close.Width=34;close.MinHeight=30;close.Padding=new Thickness(0);close.Margin=new Thickness(0);close.ToolTip="Закрыть (Esc)";DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);var title=Text("Цена на маркетплейсе",17);title.Margin=new Thickness(0);title.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(title);layout.Children.Add(header);
   var parts=BuildPriceParts();Grid.SetRow(parts.Search,1);layout.Children.Add(parts.Search);Grid.SetRow(parts.Status,2);layout.Children.Add(parts.Status);
   var scroll=new ScrollViewer{Content=parts.Body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,4,0)};Grid.SetRow(scroll,3);layout.Children.Add(scroll);Grid.SetRow(parts.FooterRow,4);layout.Children.Add(parts.FooterRow);
   var border=new Border{CornerRadius=new CornerRadius(16),BorderThickness=new Thickness(1),Child=layout};Resource(border,Border.BackgroundProperty,"DockBg");Resource(border,Border.BorderBrushProperty,"Line");window.Content=border;
   window.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;window.Close();}};
   window.Closed+=(s,e)=>{priceWindow=null;priceInputGate=null;priceWindowParts=null;priceRequest++;UsePriceParts(PricePageVisible?pricePageParts:null);if(priceHidMain){priceHidMain=false;Reveal();}else ReturnToGame();};
   CompanionWindowDrag.Attach(window,()=>false);priceWindow=window;priceWindowParts=parts;priceInputGate=new CompanionInputGate(window);
  }
  UsePriceParts(priceWindowParts);
  PlacePriceWindow(pixelArea);if(initial!=null){priceQuery.Text=initial;priceStatus.Text="Впиши название и нажми Enter. Быстрее - клавишами "+PriceBinding+" прямо в игре.";priceBody.Children.Clear();}
  priceWindow.Show();priceWindow.Activate();if(initial!=null)priceQuery.Focus();
 }

 // ---- Страница «Цены» в левом меню главного окна ----
 ScrollViewer workspacePrices;TextBlock pricePageHint;bool priceHidMain;
 bool PricePageVisible {get{return workspaceInstalled&&workspacePrices!=null&&workspaceMode=="prices"&&!designing&&!compact&&IsVisible;}}
 void BuildPricePage(){
  var page=Stack();page.Children.Add(Text("Цены маркетплейса",24));page.Children.Add(Text("Fletcher Wiki: сколько продано и почём за последние 30 дней, по твоему серверу и по всем.",12,"Muted"));
  var start=Stack();var snap=Btn("⌖  Обвести название на экране",StartPriceCheckFromMain,true);snap.MinHeight=44;snap.FontSize=14;snap.HorizontalAlignment=HorizontalAlignment.Left;snap.ToolTip="Главное окно спрячется, обведи название предмета мышкой";start.Children.Add(snap);
  pricePageHint=Text("",11,"Muted");pricePageHint.Margin=new Thickness(0,4,0,0);start.Children.Add(pricePageHint);page.Children.Add(Card(start));
  page.Children.Add(Text("Или впиши название",13));pricePageParts=BuildPriceParts();pricePageParts.Status.Text="Например: Черная куртка с кардиганом и узором. Можно часть названия.";
  page.Children.Add(pricePageParts.Search);page.Children.Add(pricePageParts.Status);page.Children.Add(pricePageParts.Body);page.Children.Add(pricePageParts.FooterRow);
  workspacePrices=new ScrollViewer{Content=page,Visibility=Visibility.Collapsed,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,6,0)};
  Grid.SetRow(workspacePrices,1);Grid.SetRowSpan(workspacePrices,2);workspaceContent.Children.Add(workspacePrices);
 }
 void ShowWorkspacePrices(){
  CloseCardGames();CloseHelp();CloseArcade();if(compact)SetCompact(false);designing=false;workspaceMode="prices";ApplyWorkspaceVisibility();
  if(priceWindow!=null)priceWindow.Close();UsePriceParts(pricePageParts);
  pricePageHint.Text="В игре то же самое - клавишами "+PriceBinding+(priceHotkeyRegistered?"":" (сейчас заняты другой программой: смени их в настройках)")+".";
  workspacePrices.ScrollToTop();Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,(Action)(()=>{if(PricePageVisible)pricePageParts.Query.Focus();}));
 }
 // Главное окно закрыло бы игру на снимке: прячем его, потом возвращаем.
 void StartPriceCheckFromMain(){
  priceHidMain=true;Hide();var delay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};delay.Tick+=(s,e)=>{delay.Stop();StartPriceCheck();if(priceSnip==null&&priceWindow==null&&priceHidMain){priceHidMain=false;Reveal();}};delay.Start();
 }
 void PlacePriceWindow(Rect? pixelArea){
  var main=PresentationSource.FromVisual(this);Matrix toDip=main==null?Matrix.Identity:main.CompositionTarget.TransformFromDevice;
  Drawing.Rectangle screenArea;if(pixelArea.HasValue){var a=pixelArea.Value;screenArea=Forms.Screen.FromPoint(new Drawing.Point((int)(a.X+a.Width/2),(int)(a.Y+a.Height/2))).WorkingArea;}else screenArea=Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
  var work=new Rect(toDip.Transform(new Point(screenArea.Left,screenArea.Top)),toDip.Transform(new Point(screenArea.Right,screenArea.Bottom)));
  double width=Math.Min(priceWindow.Width,work.Width),height=Math.Min(priceWindow.Height,work.Height),x,y;
  if(pixelArea.HasValue){var area=new Rect(toDip.Transform(pixelArea.Value.TopLeft),toDip.Transform(pixelArea.Value.BottomRight));x=area.Right+16;if(x+width>work.Right)x=area.Left-width-16;y=area.Top-40;}
  else{x=work.Left+(work.Width-width)/2;y=work.Top+(work.Height-height)/2;}
  priceWindow.Width=width;priceWindow.Height=height;priceWindow.Left=Math.Max(work.Left,Math.Min(x,work.Right-width));priceWindow.Top=Math.Max(work.Top,Math.Min(y,work.Bottom-height));
 }

 static string KindText(FletcherPriceRow row){string kind=row.category=="clothes"?"Одежда":row.category=="items"?"Предмет":String.IsNullOrEmpty(row.category)?"Предмет":row.category;if(row.gender=="male")kind+=" · мужская";else if(row.gender=="female")kind+=" · женская";return kind;}
 string Count(double n){return n.ToString("N0",CultureInfo.GetCultureInfo("ru-RU"))+" шт";}
 FletcherPriceServer ChosenServer(FletcherPriceRow row){return String.IsNullOrEmpty(data.PriceServer)?null:row.servers.FirstOrDefault(s=>s.serverId==data.PriceServer);}
 string ChosenServerName(FletcherPriceRow row){if(String.IsNullOrEmpty(data.PriceServer))return "Все серверы";var server=row.servers.FirstOrDefault(s=>s.serverId==data.PriceServer);return server!=null?server.serverName:data.PriceServerName??data.PriceServer;}

 void ShowPriceRow(FletcherPriceRow row){
  if(priceBody==null)return;priceRow=row;priceBody.Children.Clear();
  // Карточка предмета
  var head=new DockPanel();var picture=new Border{Width=78,Height=78,CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Top};Resource(picture,Border.BackgroundProperty,"Field");
  LoadPriceImage(picture,row);
  DockPanel.SetDock(picture,Dock.Left);head.Children.Add(picture);var names=Stack();var name=Text(row.name,16);names.Children.Add(name);names.Children.Add(Text(KindText(row),11,"Muted"));head.Children.Add(names);
  var card=Stack();card.Children.Add(head);
  // Выбор сервера
  var serverButton=Btn("Сервер: "+ChosenServerName(row)+"  ▾",()=>{});serverButton.HorizontalAlignment=HorizontalAlignment.Left;serverButton.Margin=new Thickness(0,12,0,10);serverButton.FontSize=12;serverButton.ToolTip="Выбери свой сервер: Companion запомнит его";
  serverButton.Click+=(s,e)=>{var menu=CreateMiniMenu();menu.MaxHeight=420;AddMiniMenu(menu,"Все серверы",()=>{data.PriceServer=null;data.PriceServerName=null;Save();ShowPriceRow(row);});foreach(var server in row.servers.OrderBy(x=>ServerOrder(x.serverId))){var item=server;AddMiniMenu(menu,item.serverName+(item.soldCount>0?"  ·  "+Count(item.soldCount):""),()=>{data.PriceServer=item.serverId;data.PriceServerName=item.serverName;Save();ShowPriceRow(row);});}menu.PlacementTarget=serverButton;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;};
  card.Children.Add(serverButton);
  var chosen=ChosenServer(row);
  if(!String.IsNullOrEmpty(data.PriceServer)&&chosen==null)card.Children.Add(Text("На этом сервере предмет за 30 дней не продавался. Ниже - по всем серверам.",12,"Accent"));
  double sold=chosen!=null?chosen.soldCount:row.soldCount,average=chosen!=null?chosen.averagePrice:row.averagePrice,min=chosen!=null?chosen.minPrice:row.minPrice,max=chosen!=null?chosen.maxPrice:row.maxPrice,listed=chosen!=null?chosen.totalCount:row.totalCount;
  if(chosen==null&&!String.IsNullOrEmpty(data.PriceServer)){sold=row.soldCount;average=row.averagePrice;min=row.minPrice;max=row.maxPrice;listed=row.totalCount;}
  card.Children.Add(Text("СРЕДНЯЯ ЦЕНА"+(chosen!=null?" · "+chosen.serverName.ToUpperInvariant():" · ВСЕ СЕРВЕРЫ"),10,"Muted"));
  var big=Text(sold>0?Cash(average):"нет продаж",30,"Accent");big.Margin=new Thickness(0,0,0,6);card.Children.Add(big);
  card.Children.Add(PriceFacts(new[]{"Продано",Count(sold)},new[]{"Мин.",Cash(min)},new[]{"Макс.",Cash(max)}));
  if(listed>0)card.Children.Add(Text("Сейчас выставлено: "+Count(listed),12,"Muted"));
  if(sold>0&&sold<5)card.Children.Add(Text("Продаж мало - цена может быть случайной.",11,"Muted"));
  if(sold>0&&max>average*4)card.Children.Add(Text("Мин. и макс. часто искажены единичными сделками (по $1 или «для своих»). Ориентируйся на среднюю.",11,"Muted"));
  if(chosen!=null)card.Children.Add(Text("Все серверы: продано "+Count(row.soldCount)+" · средняя "+Cash(row.averagePrice),12,"Text"));
  priceBody.Children.Add(Card(card));
  // По серверам
  var list=row.servers.Where(x=>x.soldCount>0).OrderByDescending(x=>x.soldCount).ToList();
  if(list.Count>0){
   priceBody.Children.Add(Text("ПО СЕРВЕРАМ · ПРОДАНО · СРЕДНЯЯ",10,"Muted"));var table=new Grid{Margin=new Thickness(0,2,0,14)};table.ColumnDefinitions.Add(new ColumnDefinition());table.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});table.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(96)});
   for(int i=0;i<list.Count;i++){var server=list[i];bool mine=server.serverId==data.PriceServer;table.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});string color=mine?"Accent":"Text";
    var cells=new[]{Text(server.serverName,12,color),Text(Count(server.soldCount),12,mine?"Accent":"Muted"),Text(Cash(server.averagePrice),12,color)};cells[1].Margin=new Thickness(8,0,8,4);cells[2].TextAlignment=TextAlignment.Right;
    for(int c=0;c<3;c++){cells[c].Margin=new Thickness(c==1?8:0,0,c==1?8:0,4);if(mine)cells[c].FontWeight=FontWeights.Bold;Grid.SetRow(cells[c],i);Grid.SetColumn(cells[c],c);table.Children.Add(cells[c]);}}
   priceBody.Children.Add(table);
  }
  // Похожие
  var others=priceMatches.Where(x=>x!=row).ToList();
  if(others.Count>0){priceBody.Children.Add(Text("ПОХОЖИЕ ПРЕДМЕТЫ",10,"Muted"));foreach(var other in others){var item=other;var button=Btn("",()=>ShowPriceRow(item));button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Margin=new Thickness(0,0,0,6);var line=new DockPanel();var price=Text(item.soldCount>0?Cash(item.averagePrice):"—",12,"Accent");price.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(price,Dock.Right);line.Children.Add(price);var label=Text(item.name+(item.gender=="female"?" (жен.)":item.gender=="male"?" (муж.)":""),12);label.Margin=new Thickness(0);label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;line.Children.Add(label);button.Content=line;priceBody.Children.Add(button);}}
  DateTime updated;if(priceFooter!=null&&DateTime.TryParse(priceUpdated,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out updated))priceFooter.Text="Fletcher Wiki · за 30 дней · обновлено "+updated.ToLocalTime().ToString("dd.MM HH:mm");
 }
 // ---- Страница Fletcher Wiki в скрытом окне встроенного браузера ----
 // Тот же профиль, что у браузера Companion: если сайт однажды попросит проверку,
 // её можно пройти там, и поиск цен заработает.
 Window priceWebHost;Microsoft.Web.WebView2.Wpf.WebView2 priceWeb;Task<Microsoft.Web.WebView2.Core.CoreWebView2> priceWebTask;bool priceWebLoaded;System.Windows.Threading.DispatcherTimer priceWebIdle;
 Task<Microsoft.Web.WebView2.Core.CoreWebView2> PriceWebCore(){
  if(priceWebTask==null||priceWebTask.IsFaulted||priceWebTask.IsCanceled||(priceWebTask.IsCompleted&&!priceWebLoaded))priceWebTask=OpenPriceWeb();
  if(priceWebIdle==null){priceWebIdle=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(10)};priceWebIdle.Tick+=(s,e)=>ClosePriceWeb();}
  priceWebIdle.Stop();priceWebIdle.Start();return priceWebTask;
 }
 async Task<Microsoft.Web.WebView2.Core.CoreWebView2> OpenPriceWeb(){
  if(priceWeb==null){
   priceWebHost=new Window{Title="Companion · Fletcher Wiki",Width=900,Height=700,Left=-32000,Top=-32000,ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize};
   priceWeb=new Microsoft.Web.WebView2.Wpf.WebView2();priceWebHost.Content=priceWeb;priceWebHost.Show();
   var folder=System.IO.Path.Combine(Folder,"browser");Directory.CreateDirectory(folder);
   var environment=await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null,folder);
   await priceWeb.EnsureCoreWebView2Async(environment);
   var settings=priceWeb.CoreWebView2.Settings;settings.AreDefaultScriptDialogsEnabled=false;settings.IsPasswordAutosaveEnabled=false;settings.IsGeneralAutofillEnabled=false;priceWeb.CoreWebView2.IsMuted=true;
   priceWeb.CoreWebView2.NewWindowRequested+=(s,e)=>e.Handled=true;
  }
  var core=priceWeb.CoreWebView2;priceWebLoaded=false;
  var loaded=new TaskCompletionSource<bool>();EventHandler<Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs> handler=(s,e)=>loaded.TrySetResult(e.IsSuccess);
  core.NavigationCompleted+=handler;
  try{core.Navigate(FletcherPrices.SiteUrl);var first=await Task.WhenAny(loaded.Task,Task.Delay(25000));if(first!=loaded.Task||!loaded.Task.Result)throw new IOException("Сайт Fletcher Wiki не открывается. Проверь интернет и попробуй ещё раз.");}
  finally{core.NavigationCompleted-=handler;}
  // Ждём, пока откроется сама таблица цен (как её увидел бы человек), а не промежуточная страница.
  for(int wait=0;;wait++){
   string title=await core.ExecuteScriptAsync("document.readyState==='complete'?document.title:''");
   if(title!=null&&title.IndexOf("маркетплейс",StringComparison.OrdinalIgnoreCase)>=0)break;
   if(wait>=50)throw new IOException("Страница цен Fletcher Wiki не открылась. Нажми «Открыть сайт», дождись таблицы и попробуй снова.");
   await Task.Delay(500);
  }
  priceWebLoaded=true;return core;
 }
 void ClosePriceWeb(){if(priceWebIdle!=null)priceWebIdle.Stop();priceWebLoaded=false;priceWebTask=null;if(priceWeb!=null){try{priceWeb.Dispose();}catch(Exception){}priceWeb=null;}if(priceWebHost!=null){priceWebHost.Close();priceWebHost=null;}}
 // Запрос выполняет сама страница сайта - так же, как её строка поиска.
 async Task<string> PriceFetch(string path){
  for(int attempt=0;;attempt++){
   var core=await PriceWebCore();
   string script="fetch("+json.Serialize(path)+",{credentials:'include',headers:{accept:'application/json'}}).then(r=>r.status===200?r.text():'__HTTP '+r.status)";
   string raw=await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",json.Serialize(new Dictionary<string,object>{{"expression",script},{"awaitPromise",true},{"returnByValue",true}}));
   var reply=json.Deserialize<Dictionary<string,object>>(raw);object resultObject;var result=reply!=null&&reply.TryGetValue("result",out resultObject)?resultObject as Dictionary<string,object>:null;object valueObject=null;
   if(reply==null||reply.ContainsKey("exceptionDetails")||result==null||!result.TryGetValue("value",out valueObject)||!(valueObject is string))throw new IOException("Сайт Fletcher Wiki не ответил. Проверь интернет и попробуй ещё раз.");
   string value=(string)valueObject;
   if(value.StartsWith("__HTTP ")){priceWebLoaded=false;if(attempt==0)continue;throw new IOException("Сайт Fletcher Wiki не пустил запрос (код "+value.Substring(7)+"). Открой сайт кнопкой «Открыть сайт», дождись загрузки и попробуй снова.");}
   return value;
  }
 }
 // Картинки на сайте в WebP, его WPF не читает: страница сайта перерисовывает их в PNG.
 readonly Dictionary<string,BitmapImage> priceImages=new Dictionary<string,BitmapImage>();
 async void LoadPriceImage(Border target,FletcherPriceRow row){
  Uri uri;if(!Uri.TryCreate(row.image,UriKind.Absolute,out uri)||uri.Scheme!="https"||!(uri.Host=="fletcher-wiki.com"||uri.Host.EndsWith(".fletcher-wiki.com")))return;
  BitmapImage bitmap;
  if(!priceImages.TryGetValue(uri.AbsoluteUri,out bitmap)){
   try{
    var core=await PriceWebCore();
    string script="fetch("+json.Serialize(uri.AbsoluteUri)+").then(r=>r.blob()).then(b=>createImageBitmap(b)).then(i=>{const s=Math.min(1,160/Math.max(i.width,i.height));const c=document.createElement('canvas');c.width=Math.max(1,Math.round(i.width*s));c.height=Math.max(1,Math.round(i.height*s));c.getContext('2d').drawImage(i,0,0,c.width,c.height);return c.toDataURL('image/png');})";
    string raw=await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",json.Serialize(new Dictionary<string,object>{{"expression",script},{"awaitPromise",true},{"returnByValue",true}}));
    var reply=json.Deserialize<Dictionary<string,object>>(raw);object r;var result=reply!=null&&reply.TryGetValue("result",out r)?r as Dictionary<string,object>:null;object v=null;
    if(result==null||!result.TryGetValue("value",out v)||!(v is string)||!((string)v).StartsWith("data:image/png;base64,"))return;
    var bytes=Convert.FromBase64String(((string)v).Substring(22));bitmap=new BitmapImage();using(var memory=new MemoryStream(bytes)){bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=memory;bitmap.EndInit();}bitmap.Freeze();
    if(priceImages.Count>100)priceImages.Clear();priceImages[uri.AbsoluteUri]=bitmap;
   }catch(Exception){return;}
  }
  if(priceRow==row&&target!=null)target.Child=new Image{Source=bitmap,Stretch=Stretch.Uniform,Margin=new Thickness(4)};
 }
 static int ServerOrder(string id){int n;return id!=null&&id.StartsWith("RU")&&Int32.TryParse(id.Substring(2),out n)?n:1000;}
 UIElement PriceFacts(params string[][] facts){var grid=new Grid{Margin=new Thickness(0,0,0,8)};for(int i=0;i<facts.Length;i++){grid.ColumnDefinitions.Add(new ColumnDefinition());var cell=Stack();var label=Text(facts[i][0].ToUpperInvariant(),9,"Muted");label.Margin=new Thickness(0,0,0,2);cell.Children.Add(label);var value=Text(facts[i][1],14);value.Margin=new Thickness(0);cell.Children.Add(value);Grid.SetColumn(cell,i);grid.Children.Add(cell);}return grid;}
}