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
public class FletcherPriceRow {public string key{get;set;}public string category{get;set;}public string name{get;set;}public string image{get;set;}public FletcherPriceRef @ref{get;set;}public string gender{get;set;}public string clothesType{get;set;}public double totalCount{get;set;}public double soldCount{get;set;}public double averagePrice{get;set;}public double minPrice{get;set;}public double maxPrice{get;set;}public List<FletcherPriceServer> servers{get;set;}
 // Origin - откуда вещь; Catalog - найдена в каталоге, а не в таблице; Market - на её странице есть цены; Failed - цену загрузить не удалось.
 [ScriptIgnore] public string Origin;[ScriptIgnore] public bool Catalog,Market,Failed;}
public class FletcherPriceResponse {public string status{get;set;}public string updatedAt{get;set;}public int total{get;set;}public bool hasMore{get;set;}public List<FletcherPriceRow> rows{get;set;}}
public sealed class FletcherLookup {public List<FletcherPriceRow> Matches=new List<FletcherPriceRow>();public string UpdatedAt;public bool Partial;
 // Вещи точно с таким названием. Их может быть несколько, с разной ценой.
 public List<FletcherPriceRow> Same=new List<FletcherPriceRow>();}

public static class FletcherPrices {
 public const string SiteUrl="https://fletcher-wiki.com/majestic/marketplace-prices";
 // Путь запроса, который делает строка поиска на странице цен.
 const string ApiPath="/api/marketplace/prices?categories=all&clothesTypes=all&server=all&source=&sort=soldCount&dir=desc&project=majestic";
 static readonly Dictionary<string,KeyValuePair<DateTime,FletcherPriceResponse>> cache=new Dictionary<string,KeyValuePair<DateTime,FletcherPriceResponse>>();
 const string Changed="Сайт Fletcher Wiki изменил формат данных. Нужно обновление Companion.";
 static T Read<T>(string text){
  if(text==null||text.Length>8000000)throw new InvalidDataException("Сайт прислал неожиданный ответ.");
  try{return new JavaScriptSerializer{MaxJsonLength=8000000}.Deserialize<T>(text);}catch(Exception){throw new InvalidDataException(Changed);}
 }
 static FletcherPriceResponse ReadRows(string text){
  var result=Read<FletcherPriceResponse>(text);if(result==null||result.rows==null||result.status!="ok")throw new InvalidDataException("Сайт Fletcher Wiki не отдал таблицу цен. Попробуй позже.");
  result.rows=result.rows.Where(r=>r!=null&&!String.IsNullOrWhiteSpace(r.name)).ToList();foreach(var row in result.rows){if(row.servers==null)row.servers=new List<FletcherPriceServer>();if(row.key==null)row.key=row.name+"|"+row.gender;}return result;
 }

 // Один запрос к таблице цен. Ответы хранятся 10 минут, чтобы не нагружать сайт.
 // Сам запрос выполняет страница сайта во встроенном браузере (fetchJson): напрямую
 // сайт отвечает программам «401» - у него защита от ботов, обходить её нельзя.
 public static async Task<FletcherPriceResponse> Get(string path,Func<string,Task<string>> fetchJson){
  KeyValuePair<DateTime,FletcherPriceResponse> hit;if(cache.TryGetValue(path,out hit)&&hit.Key>DateTime.UtcNow)return hit.Value;
  var result=ReadRows(await fetchJson(path));if(cache.Count>200)cache.Clear();cache[path]=new KeyValuePair<DateTime,FletcherPriceResponse>(DateTime.UtcNow.AddMinutes(10),result);return result;
 }
 public static Task<FletcherPriceResponse> Search(string query,int limit,Func<string,Task<string>> fetchJson,int page=1){return Get(ApiPath+"&page="+page+"&limit="+limit+"&search="+Uri.EscapeDataString(query),fetchJson);}
 // Предметы по их ключам - так сайт показывает избранное.
 public static async Task<List<FletcherPriceRow>> ByKeys(List<string> keys,Func<string,string,Task<string>> post){
  return ReadRows(await post("/api/marketplace/prices",new JavaScriptSerializer().Serialize(new Dictionary<string,object>{{"keys",keys.Take(500).ToList()},{"server","all"},{"project","majestic"}}))).rows;
 }
 public static async Task<FletcherStats> Stats(string path,Func<string,Task<string>> fetchJson){var result=Read<FletcherStats>(await fetchJson(path));if(result==null||result.status!="ok")throw new InvalidDataException("Сайт Fletcher Wiki не отдал статистику. Попробуй позже.");return result;}

 // Поиск на сайте ищет сплошной кусок названия вместе со скобками. Если такого куска нет
 // (ошибка в букве, другая буква в скобках), убираем уточнение в скобках, потом ищем куски
 // названия покороче и отдельные слова, а из найденного выбираем самые похожие названия.
 public static async Task<FletcherLookup> Find(string text,string gender,Func<string,Task<string>> fetchJson,Func<string,string,Task<string>> post,Func<string,Task<string>> run){
  var lookup=new FletcherLookup();string query=CleanQuery(text);if(query.Length<2)return lookup;string target=Normalize(query);
  var found=new Dictionary<string,FletcherPriceRow>();var asked=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  Func<double> best=()=>found.Count==0?0:found.Values.Max(r=>Likeness(target,r.name));
  Func<string,Task> ask=async part=>{part=part.Trim();if(part.Length<2||!asked.Add(part))return;var r=await Search(part,100,fetchJson);if(lookup.UpdatedAt==null)lookup.UpdatedAt=r.updatedAt;foreach(var row in r.rows)found[row.key]=row;};
  var catalog=Models(query,run);
  await ask(query);
  // Короткое название входит в сотни других: смотрим дальше, иначе точное совпадение останется за краем списка.
  for(int page=2;page<=5;page++){var more=await Search(query,100,fetchJson,page-1);if(!more.hasMore)break;foreach(var row in (await Search(query,100,fetchJson,page)).rows)found[row.key]=row;}
  // Без скобок спрашиваем всегда: на сайте у мужской и женской версии уточнение бывает набрано разными буквами.
  await ask(WithoutNote(query));
  List<FletcherCatalogModel> models=null;try{models=await catalog;}catch(Exception){lookup.Partial=true;}
  var fresh=(models??new List<FletcherCatalogModel>()).SelectMany(FletcherCatalog.Rows).ToList();var origins=new Dictionary<string,string>();foreach(var row in fresh)origins[row.key]=row.Origin;
  var add=fresh.Where(r=>!found.ContainsKey(r.key)).Select(r=>new KeyValuePair<double,FletcherPriceRow>(Likeness(target,r.name),r)).Where(p=>p.Key>=.34).OrderByDescending(p=>p.Key).Take(14).Select(p=>p.Value).ToList();
  foreach(var row in await FletcherCatalog.Complete(add,fetchJson,post))found[row.key]=row;
  foreach(var row in found.Values)if(row.Origin==null&&origins.ContainsKey(row.key))row.Origin=origins[row.key];
  if(best()<.8){
   var words=Regex.Split(Regex.Replace(query,@"[^\p{L}\p{Nd}\s\-\.']"," ").Trim(),@"\s+").Where(w=>w.Length>0).ToArray();
   for(int size=words.Length-1;size>=2&&best()<.8&&asked.Count<9;size--)for(int start=0;start+size<=words.Length&&asked.Count<9;start++)await ask(String.Join(" ",words.Skip(start).Take(size)));
   if(best()<.8){var longest=words.Where(w=>w.Length>=4).Distinct().OrderByDescending(w=>w.Length).Take(3).ToList();foreach(var word in longest)await ask(word);if(found.Count==0)foreach(var word in longest.Where(w=>w.Length>=6))await ask(word.Substring(0,5));}
  }
  lookup.Matches=found.Values.Select(r=>new KeyValuePair<double,FletcherPriceRow>(Likeness(target,r.name),r)).Where(p=>p.Key>=.34).OrderByDescending(p=>p.Key).ThenBy(p=>String.IsNullOrEmpty(gender)||p.Value.gender==gender?0:1).ThenByDescending(p=>p.Value.soldCount).Take(12).Select(p=>p.Value).ToList();
  lookup.Same=found.Values.Where(r=>Normalize(r.name)==target).OrderByDescending(r=>r.soldCount).ToList();
  return lookup;
 }
 static async Task<List<FletcherCatalogModel>> Models(string query,Func<string,Task<string>> run){var list=await FletcherCatalog.Ask(query,run);if(list.Count==0&&WithoutNote(query)!=query)list=await FletcherCatalog.Ask(WithoutNote(query),run);if(list.Count>0)return list;
  // Ошибка в одной букве: ищем по остальным словам, чтобы нужная вещь всё же попала в список.
  var words=Regex.Matches(query,@"[\p{L}\p{Nd}]+").Cast<Match>().Select(m=>m.Value).Where(w=>w.Length>=3).ToList();var asks=new List<string>();for(int skip=0;skip<words.Count&&words.Count>=2&&asks.Count<5;skip++)asks.Add(String.Join(" ",words.Where((w,i)=>i!=skip)));
  foreach(var part in asks){foreach(var model in await FletcherCatalog.Ask(part,run))if(list.All(m=>m.key!=model.key))list=list.Concat(new[]{model}).ToList();}return list;}
 static readonly string latin="aceopxykmthb",cyrillic="асеорхукмтнв";
 // Буквы-двойники: в слове, где смешаны два алфавита, оставляем тот, чьих собственных букв больше.
 static string OneAlphabet(string word){
  if(!Regex.IsMatch(word,@"\p{IsCyrillic}")||!Regex.IsMatch(word,"[a-zA-Z]"))return word;
  int own=word.ToLowerInvariant().Count(c=>c>='a'&&c<='z'&&latin.IndexOf(c)<0),other=word.ToLowerInvariant().Count(c=>c>='а'&&c<='я'&&cyrillic.IndexOf(c)<0);string from=own>other?cyrillic:latin,to=own>other?latin:cyrillic;
  return new string(word.Select(c=>{int at=from.IndexOf(Char.ToLowerInvariant(c));return at<0?c:Char.IsUpper(c)?Char.ToUpperInvariant(to[at]):to[at];}).ToArray());
 }
 static string Letters(string text){
  text=Regex.Replace(text,@"[\p{L}]+",m=>OneAlphabet(m.Value));
  // На сайте это слово написано латиницей.
  return Regex.Replace(text,@"люминофор\p{L}*","Luminoforo",RegexOptions.IgnoreCase);
 }
 // Текст с экрана: строки в одну, без мусора. Скобки оставляем: они часть названия,
 // «(Luminoforo)» или «(На спину)» - это другой предмет с другой ценой.
 public static string CleanQuery(string text){
  text=Regex.Replace(text??"","[\u2010-\u2015\u2212]","-");text=Regex.Replace(text,@"(?<=\p{L})-\s+(?=\p{L})|(?<=\p{L})\s+-(?=\p{L})","-");text=Regex.Replace(text,"[\\[{]","(");text=Regex.Replace(text,"[\\]}]",")");text=Regex.Replace(text,@"[^\p{L}\p{Nd}\s\-\.'()№#&+/,!%:""«»]"," ");
  text=Regex.Replace(text,@"\s+"," ");text=Regex.Replace(text,@"\(\s+","(");text=Regex.Replace(text,@"\s+\)",")");text=Regex.Replace(text,@"(?<=[\p{L}\p{Nd}])\("," (");
  string result=Letters(text).Trim(' ','-','.','\'',',',':');return result.Length>120?result.Substring(0,120):result;
 }
 public static string Normalize(string text){return Regex.Replace(Regex.Replace(Letters((text??"").ToLowerInvariant()).ToLowerInvariant().Replace('ё','е'),@"[^\p{L}\p{Nd}]+"," "),@"\s+"," ").Trim();}
 public static string WithoutNote(string name){string rest=Regex.Replace(name??"",@"\s*\([^)]*\)?\s*"," ").Trim();return rest.Length<3?(name??"").Trim():rest;}
 // Уточнение в скобках человек мог не написать, поэтому сравниваем и с названием без него.
 public static double Likeness(string target,string name){return Math.Max(Score(target,Normalize(name)),.96*Score(target,Normalize(WithoutNote(name))));}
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
 Window priceWindow,priceSnip;TextBox priceQuery;TextBlock priceStatus;StackPanel priceBody;int priceRequest;
 FletcherPriceRow priceRow;List<FletcherPriceRow> priceMatches=new List<FletcherPriceRow>();string priceUpdated;IntPtr priceReturnWindow;
 CompanionHotkey priceBinding;TextBox priceKeyEditor;bool priceHotkeyRegistered;
 CompanionHotkey PriceBinding {get{return priceBinding??CompanionHotkey.OrDefault(data.PriceHotkey,"Ctrl+Shift+P");}}

 // Служебная проверка без мыши: --price-text=<название> или --price-image=<файл.png>.
 void RunPriceSelfTest(){
  foreach(var arg in Environment.GetCommandLineArgs()){
   if(arg=="--price-snip"){StartPriceCheck();return;}
   if(arg.StartsWith("--price-page=")){SearchMarket(arg.Substring(13));return;}
   if(arg.StartsWith("--price-text=")){string text=arg.Substring(13);ShowPriceWindow(null,text);RunPriceSearch(text);return;}
   if(arg.StartsWith("--price-image=")){Drawing.Bitmap image;try{using(var file=new Drawing.Bitmap(arg.Substring(14)))image=new Drawing.Bitmap(file);}catch(Exception error){Say("Тест цены: "+error.Message);return;}var area=Forms.Screen.PrimaryScreen.WorkingArea;RecognizeAndSearch(image,new Rect(area.Left+area.Width/2-image.Width/2,area.Top+120,image.Width,image.Height));return;}
  }
 }
 void SchedulePriceSelfTest(){Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,(Action)(()=>{if(startupSplashPending){var wait=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};wait.Tick+=(s,e)=>{if(startupSplashPending)return;wait.Stop();RunPriceSelfTest();};wait.Start();}else RunPriceSelfTest();}));}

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
  // Строка из одних цифр рядом с названием - это цена из объявления, в поиске она мешает.
  var lines=text.Split('\n').Where(l=>!Regex.IsMatch(l,@"^\s*[$SЅ]?\s*\d[\d\s.,]*\s*[$]?\s*$")).ToList();if(lines.Count>0)text=String.Join("\n",lines);
  string query=FletcherPrices.CleanQuery(text);priceQuery.Text=query;
  if(query.Length<2){ShowPriceProblem("Текст не распознан. Обведи только название, крупнее, или впиши его в поле выше.");priceQuery.Focus();return;}
  RunPriceSearch(query);
 }

 // ---- Шаг 3: поиск и вывод ----
 async void RunPriceSearch(string query){
  if(priceBody==null)return;query=FletcherPrices.CleanQuery(query);if(query.Length<2){priceStatus.Text="Впиши название предмета.";return;}
  int request=++priceRequest;priceStatus.Text="Ищем «"+query+"» на Fletcher Wiki…";priceBody.Children.Clear();
  FletcherLookup lookup;
  try{lookup=await FletcherPrices.Find(query,data.PriceGender,PriceFetch,PriceFetch,s=>PriceEval(s,false));}
  catch(Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException){if(request==priceRequest)ShowPriceProblem("Нужен Microsoft Edge WebView2 Runtime (его же использует браузер Companion). Установи его с сайта Microsoft.");return;}
  catch(Exception error){if(request==priceRequest)ShowPriceProblem(error.Message);return;}
  if(request!=priceRequest||priceBody==null)return;
  priceMatches=lookup.Matches;if(lookup.UpdatedAt!=null)priceUpdated=lookup.UpdatedAt;
  if(priceMatches.Count==0){ShowPriceProblem("Ничего похожего на «"+query+"» на сайте нет. Поправь название в поле выше и нажми Enter.");return;}
  priceStatus.Text="";ShowPriceFound(lookup,query);
 }
 void ShowPriceProblem(string message){if(priceBody==null)return;priceStatus.Text=message;priceBody.Children.Clear();}

 // Серверы Majestic на 23.12.2026; новые добавятся из ответа сайта.
 static readonly string[] priceServerNames={"New York","Detroit","Chicago","San Francisco","Atlanta","San Diego","Los Angeles","Miami","Las Vegas","Washington","Dallas","Boston","Houston","Seattle","Phoenix","Denver","Portland","Orlando","Memphis"};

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

 static string KindText(FletcherPriceRow row){string kind=row.category=="clothes"?"Одежда":row.category=="items"?"Предмет":row.category=="transport"?"Транспорт":row.category=="houses"?"Дом":row.category=="apartments"?"Квартира":String.IsNullOrEmpty(row.category)?"Предмет":row.category;if(row.gender=="male")kind+=" · мужская";else if(row.gender=="female")kind+=" · женская";string type=FletcherMarketQuery.TypeName(row.clothesType);return type==null?kind:kind+" · "+type.ToLowerInvariant();}
 string Count(double n){return n.ToString("N0",CultureInfo.GetCultureInfo("ru-RU"))+" шт";}
 bool PickedServer {get{return !String.IsNullOrEmpty(data.PriceServer);}}
 string ServerTitle {get{return data.PriceServerName??data.PriceServer;}}
 // Подсказка для вещей без продаж на своём сервере: чужая цена только с подписью.
 string Elsewhere(FletcherPriceRow row){return PickedServer&&row.soldCount>0?"\nПо всем серверам: "+Cash(row.averagePrice)+", продано "+Count(row.soldCount):"";}

 // ---- Страница Fletcher Wiki в скрытом окне встроенного браузера ----
 // Тот же профиль, что у браузера Companion: если сайт однажды попросит проверку,
 // её можно пройти там, и поиск цен заработает.
 Window priceWebHost;Microsoft.Web.WebView2.Wpf.WebView2CompositionControl priceWeb;Task<Microsoft.Web.WebView2.Core.CoreWebView2> priceWebTask;bool priceWebLoaded;System.Windows.Threading.DispatcherTimer priceWebIdle;
 Task<Microsoft.Web.WebView2.Core.CoreWebView2> PriceWebCore(){
  if(priceWebTask==null||priceWebTask.IsFaulted||priceWebTask.IsCanceled||(priceWebTask.IsCompleted&&!priceWebLoaded))priceWebTask=OpenPriceWeb();
  if(priceWebIdle==null){priceWebIdle=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(10)};priceWebIdle.Tick+=(s,e)=>ClosePriceWeb();}
  priceWebIdle.Stop();priceWebIdle.Start();return priceWebTask;
 }
 async Task<Microsoft.Web.WebView2.Core.CoreWebView2> OpenPriceWeb(){
  if(priceWeb==null){
   priceWebHost=new Window{Title="Companion · Fletcher Wiki",Width=900,Height=700,Left=-32000,Top=-32000,ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize};
   priceWeb=new Microsoft.Web.WebView2.Wpf.WebView2CompositionControl();priceWebHost.Content=priceWeb;priceWebHost.Show();
   var folder=System.IO.Path.Combine(Folder,"browser");Directory.CreateDirectory(folder);
   var environment=await CompanionAdblock.OpenEnvironment(folder);
   await priceWeb.EnsureCoreWebView2Async(environment);
   var settings=priceWeb.CoreWebView2.Settings;settings.AreDefaultScriptDialogsEnabled=false;settings.IsPasswordAutosaveEnabled=false;settings.IsGeneralAutofillEnabled=false;priceWeb.CoreWebView2.IsMuted=true;
   priceWeb.CoreWebView2.NewWindowRequested+=(s,e)=>e.Handled=true;priceWeb.CoreWebView2.WebResourceResponseReceived+=(s,e)=>ReadPriceSources(e);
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
   if(title!=null&&title.IndexOf("технические работы",StringComparison.OrdinalIgnoreCase)>=0)throw new IOException("На сайте Fletcher Wiki сейчас технические работы. Попробуй через несколько минут.");
   if(wait>=50)throw new IOException("Страница цен Fletcher Wiki не открылась. Открой fletcher-wiki.com в браузере Companion, дождись загрузки и попробуй снова.");
   await Task.Delay(500);
  }
  priceWebLoaded=true;return core;
 }
 void ClosePriceWeb(){if(priceWebIdle!=null)priceWebIdle.Stop();priceWebLoaded=false;priceWebTask=null;if(priceWeb!=null){try{priceWeb.Dispose();}catch(Exception){}priceWeb=null;}if(priceWebHost!=null){priceWebHost.Close();priceWebHost=null;}}
 // Запрос выполняет сама страница сайта - так же, как её строка поиска.
 Task<string> PriceFetch(string path){return PriceFetch(path,null);}
 Task<string> PriceFetch(string path,string body){string script="fetch("+json.Serialize(path)+",{credentials:'include',"+(body==null?"":"method:'POST',body:"+json.Serialize(body)+",")+"headers:{accept:'application/json'"+(body==null?"":",'content-type':'application/json'")+"}}).then(r=>r.status===200?r.text():'__HTTP '+r.status)";return PriceEval(script,true);}
 // strict: ответ с ошибкой значит, что страницу пора открыть заново.
 async Task<string> PriceEval(string script,bool strict){
  for(int attempt=0;;attempt++){
   var core=await PriceWebCore();
   string raw=await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",json.Serialize(new Dictionary<string,object>{{"expression",script},{"awaitPromise",true},{"returnByValue",true}}));
   var reply=json.Deserialize<Dictionary<string,object>>(raw);object resultObject;var result=reply!=null&&reply.TryGetValue("result",out resultObject)?resultObject as Dictionary<string,object>:null;object valueObject=null;
   if(reply==null||reply.ContainsKey("exceptionDetails")||result==null||!result.TryGetValue("value",out valueObject)||!(valueObject is string))throw new IOException("Сайт Fletcher Wiki не ответил. Проверь интернет и попробуй ещё раз.");
   string value=(string)valueObject;
   if(strict&&value.StartsWith("__HTTP ")){priceWebLoaded=false;if(attempt==0)continue;throw new IOException("Сайт Fletcher Wiki не пустил запрос (код "+value.Substring(7)+"). Открой fletcher-wiki.com в браузере Companion, дождись загрузки и попробуй снова.");}
   return value;
  }
 }
 // Картинки на сайте в WebP, его WPF не читает: страница сайта перерисовывает их в PNG.
 readonly Dictionary<string,BitmapImage> priceImages=new Dictionary<string,BitmapImage>();
 readonly System.Threading.SemaphoreSlim priceImageGate=new System.Threading.SemaphoreSlim(6);
 async void LoadPriceImage(Border target,FletcherPriceRow row){var bitmap=await PriceImage(row.image,160);if(bitmap!=null&&priceRow==row&&target!=null)target.Child=new Image{Source=bitmap,Stretch=Stretch.Uniform,Margin=new Thickness(4)};}
 async Task<BitmapImage> PriceImage(string address,int size){
  Uri uri;if(!Uri.TryCreate(address,UriKind.Absolute,out uri)||uri.Scheme!="https"||!(uri.Host=="fletcher-wiki.com"||uri.Host.EndsWith(".fletcher-wiki.com")))return null;
  string key=size+"|"+uri.AbsoluteUri;BitmapImage bitmap;if(priceImages.TryGetValue(key,out bitmap))return bitmap;
  await priceImageGate.WaitAsync();
  try{
   var core=await PriceWebCore();
   string script="fetch("+json.Serialize(uri.AbsoluteUri)+").then(r=>r.blob()).then(b=>createImageBitmap(b)).then(i=>{const s=Math.min(1,"+size+"/Math.max(i.width,i.height));const c=document.createElement('canvas');c.width=Math.max(1,Math.round(i.width*s));c.height=Math.max(1,Math.round(i.height*s));c.getContext('2d').drawImage(i,0,0,c.width,c.height);return c.toDataURL('image/png');})";
   string raw=await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",json.Serialize(new Dictionary<string,object>{{"expression",script},{"awaitPromise",true},{"returnByValue",true}}));
   var reply=json.Deserialize<Dictionary<string,object>>(raw);object r;var result=reply!=null&&reply.TryGetValue("result",out r)?r as Dictionary<string,object>:null;object v=null;
   if(result==null||!result.TryGetValue("value",out v)||!(v is string)||!((string)v).StartsWith("data:image/png;base64,"))return null;
   var bytes=Convert.FromBase64String(((string)v).Substring(22));bitmap=new BitmapImage();using(var memory=new MemoryStream(bytes)){bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=memory;bitmap.EndInit();}bitmap.Freeze();
   if(priceImages.Count>600)priceImages.Clear();priceImages[key]=bitmap;return bitmap;
  }catch(Exception){return null;}finally{priceImageGate.Release();}
 }
 static int ServerOrder(string id){int n;return id!=null&&id.StartsWith("RU")&&Int32.TryParse(id.Substring(2),out n)?n:1000;}
}