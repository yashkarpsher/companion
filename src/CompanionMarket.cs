using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Раздел «Цены»: маркетплейс Fletcher Wiki внутри программы - таблица с фильтрами и
// сортировкой, статистика и избранное. Запросы те же, что делает сама страница сайта.

public class FletcherStatsSummary {public double sold30d{get;set;}public double soldSum{get;set;}}
public class FletcherStatsSection {public double sold30d{get;set;}public double onServer{get;set;}}
public class FletcherStats {public string status{get;set;}public string updatedAt{get;set;}public FletcherStatsSummary summary{get;set;}public Dictionary<string,FletcherStatsSection> sections{get;set;}public Dictionary<string,List<FletcherPriceRow>> top10{get;set;}}
public class FletcherSource {public string value{get;set;}public string label{get;set;}}
public class FletcherSources {public string status{get;set;}public List<FletcherSource> items{get;set;}}

public sealed class FletcherMarketQuery {
 // Названия и порядок - как в фильтре на сайте.
 public static readonly string[][] AllCategories={new[]{"transport","Транспорт"},new[]{"items","Предметы"},new[]{"houses","Дома"},new[]{"apartments","Квартиры"},new[]{"clothes","Одежда"}};
 public static readonly string[][] AllTypes={new[]{"top","Верх"},new[]{"legs","Низ"},new[]{"undershirt","Майки"},new[]{"shoes","Обувь"},new[]{"watch","Часы"},new[]{"mask","Маски"},new[]{"decal","Нашивки"},new[]{"accessory","Аксессуары"},new[]{"head","Головные уборы"},new[]{"bag","Рюкзаки"},new[]{"glasses","Очки"},new[]{"ear","Уши"},new[]{"gloves","Перчатки"}};
 public static string TypeName(string id){var found=AllTypes.FirstOrDefault(t=>t[0]==id);return found==null?null:found[1];}
 public string Search="",Server,Source,Sort="soldCount";public bool Descending=true;
 public readonly List<string> Categories=new List<string>(),Types=new List<string>();
 static string Many(List<string> list){return list.Count==0?"all":String.Join(",",list);}
 string Common(){return "categories="+Many(Categories)+"&clothesTypes="+Many(Types)+"&server="+(String.IsNullOrEmpty(Server)?"all":Uri.EscapeDataString(Server))+"&project=majestic";}
 public string TablePath(int page,int limit){return "/api/marketplace/prices?"+Common()+"&source="+Uri.EscapeDataString(Source??"")+"&search="+Uri.EscapeDataString(Search??"")+"&sort="+Sort+"&dir="+(Descending?"desc":"asc")+"&page="+page+"&limit="+limit;}
 public string StatsPath(){return "/api/marketplace/prices/stats?"+Common();}
 public void Reset(){Categories.Clear();Types.Clear();Source=null;}
 // Одежда без уточнения - вся; если выбран хотя бы один вид, категория «Одежда» тоже включена.
 public void ToggleCategory(string id){if(!Categories.Remove(id))Categories.Add(id);if(!Categories.Contains("clothes"))Types.Clear();}
 public void ToggleType(string id){if(!Types.Remove(id)){Types.Add(id);if(!Categories.Contains("clothes"))Categories.Add("clothes");}}
 public bool Fits(FletcherPriceRow row){return (Categories.Count==0||Categories.Contains(row.category))&&(row.category!="clothes"||Types.Count==0||Types.Contains(row.clothesType));}
 public string CategoryLabel(){
  if(Categories.Count==0)return "Все объекты";if(Categories.Count>1)return "Категорий: "+Categories.Count;
  if(Types.Count==1)return TypeName(Types[0]);if(Types.Count>1)return "Одежда: "+Types.Count;return AllCategories.First(c=>c[0]==Categories[0])[1];
 }
}

public partial class Companion {
 readonly FletcherMarketQuery market=new FletcherMarketQuery();
 string marketTab="table",marketTop="bySold",marketFavoriteSort,marketNote;bool marketFavoriteDown=true,marketStale=true,marketMore,marketSetting;
 int marketRequest,marketPageNumber,marketTotal;double marketScroll;
 readonly List<FletcherPriceRow> marketRows=new List<FletcherPriceRow>();readonly List<Grid> marketGrids=new List<Grid>();
 HashSet<string> marketSame=new HashSet<string>();
 readonly List<KeyValuePair<Border,FletcherPriceRow>> marketPictures=new List<KeyValuePair<Border,FletcherPriceRow>>();
 WrapPanel marketTabs,marketFilters;StackPanel marketList,marketDetail;Button marketCategory,marketSource;FrameworkElement marketGender;TextBlock marketStatus;DispatcherTimer marketTyping;
 readonly List<Button> marketTabButtons=new List<Button>();List<FletcherSource> priceSources;
 bool MarketDetailOpen {get{return marketDetail!=null&&marketDetail.Visibility==Visibility.Visible;}}

 // ---- Страница ----
 void BuildPricePage(){
  var page=Stack();var parts=pricePageParts=new PricePanelParts();
  var line=new DockPanel{Margin=new Thickness(0,0,0,8)};var snap=IconTextBtn("snip","С экрана",()=>Safe(StartPriceCheckFromMain));snap.ToolTip="Обвести название предмета на экране. Окно на это время спрячется";snap.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(snap,Dock.Right);line.Children.Add(snap);
  line.Children.Add(SearchField("Название предмета",out parts.Query));page.Children.Add(line);
  marketTyping=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};marketTyping.Tick+=(s,e)=>MarketSearchNow();Closed+=(s,e)=>marketTyping.Stop();
  parts.Query.TextChanged+=(s,e)=>{if(marketSetting)return;marketTyping.Stop();marketTyping.Start();};parts.Query.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;MarketSearchNow();}};

  marketTabs=new WrapPanel{Margin=new Thickness(0,0,0,2)};page.Children.Add(marketTabs);
  foreach(var item in new[]{new[]{"table","Таблица"},new[]{"stats","Статистика"},new[]{"favorites","Избранное"}}){string id=item[0];var chip=Btn(item[1],()=>{marketTab=id;LoadMarket(false);});chip.Tag=id;chip.MinHeight=28;chip.Padding=new Thickness(12,3,12,3);marketTabButtons.Add(chip);marketTabs.Children.Add(chip);}
  marketFilters=new WrapPanel{Margin=new Thickness(0,0,0,2)};page.Children.Add(marketFilters);
  parts.Server=DropButton(()=>ChoosePriceServer(parts));parts.Server.ToolTip="Выбери свой сервер один раз: Companion запомнит его для всех поисков";ShowServerLabel(parts);marketFilters.Children.Add(parts.Server);
  marketGender=GenderSwitch(parts);marketFilters.Children.Add(marketGender);
  marketCategory=DropButton(ChooseMarketCategory);marketFilters.Children.Add(marketCategory);
  marketSource=DropButton(ChooseMarketSource);marketSource.ToolTip="Откуда предмет: кейс, пропуск, магазин, ивент";marketFilters.Children.Add(marketSource);

  marketStatus=Text("",11,"Muted");marketStatus.Margin=new Thickness(0,0,0,6);page.Children.Add(marketStatus);
  marketList=Stack();marketList.SizeChanged+=(s,e)=>{if(e.WidthChanged)foreach(var grid in marketGrids)FitMarketColumns(grid);};page.Children.Add(marketList);
  marketDetail=Stack();marketDetail.Visibility=Visibility.Collapsed;page.Children.Add(marketDetail);
  var back=IconTextBtn("back","К списку",CloseMarketRow);back.MinHeight=28;back.Padding=new Thickness(9,3,12,3);back.HorizontalAlignment=HorizontalAlignment.Left;back.Margin=new Thickness(0,0,0,10);marketDetail.Children.Add(back);
  parts.Status=Text("",12,"Muted");parts.Status.Style=HideWhenEmpty();marketDetail.Children.Add(parts.Status);parts.Body=Stack();marketDetail.Children.Add(parts.Body);

  workspacePrices=PageScroll(page);workspacePrices.Visibility=Visibility.Collapsed;workspacePrices.ScrollChanged+=(s,e)=>LoadVisiblePictures();workspacePages.Children.Add(workspacePrices);ShowMarketFilters();
 }
 static Style HideWhenEmpty(){var style=new Style(typeof(TextBlock));var empty=new Trigger{Property=TextBlock.TextProperty,Value=""};empty.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Collapsed));style.Triggers.Add(empty);return style;}
 Button DropButton(Action action){var b=Btn("",action);b.MinHeight=28;b.Padding=new Thickness(10,3,10,3);b.VerticalAlignment=VerticalAlignment.Top;return b;}
 void SetDrop(Button button,string text,string name){var arrow=Glyph("chevron",12,"Muted");arrow.Margin=new Thickness(6,1,0,0);button.Content=Row(new TextBlock{Text=text,VerticalAlignment=VerticalAlignment.Center,MaxWidth=230,TextTrimming=TextTrimming.CharacterEllipsis},arrow);AutomationProperties.SetName(button,name+": "+text);}

 // ---- Мужская или женская одежда: выбор один на все поиски, как и сервер ----
 readonly List<Button> genderButtons=new List<Button>();
 FrameworkElement GenderSwitch(PricePanelParts parts){
  var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,6,6)};var ids=new[]{"","male","female"};var names=new[]{"Все","Мужское","Женское"};
  for(int i=0;i<3;i++){string id=ids[i];var b=Btn(names[i],()=>SetPriceGender(parts,id));b.MinHeight=28;b.Padding=new Thickness(9,3,9,3);b.Margin=new Thickness(0,0,i<2?2:0,0);b.Tag=id;b.ToolTip=i==0?"Мужская и женская одежда вместе":i==1?"Сначала мужская версия вещи":"Сначала женская версия вещи";AutomationProperties.SetName(b,"Одежда: "+names[i].ToLowerInvariant());genderButtons.Add(b);row.Children.Add(b);}
  ShowGenderLabels();return row;
 }
 void PaintChip(Button b,bool on){Resource(b,Control.BackgroundProperty,on?"AccentFill":"Field");Resource(b,Control.ForegroundProperty,on?"AccentText":"Text");}
 void ShowGenderLabels(){foreach(var b in genderButtons)PaintChip(b,(string)b.Tag==(data.PriceGender??""));}
 async void SetPriceGender(PricePanelParts parts,string id){
  data.PriceGender=id==""?null:id;Save();ShowGenderLabels();
  if(parts.Row!=null&&parts.Body.Children.Count>0&&id!=""&&parts.Row.gender!=null&&parts.Row.gender!=id){UsePriceParts(parts);priceMatches=parts.Matches??priceMatches;var shown=parts.Row;var twins=new List<FletcherPriceRow>();try{twins=(await FindNamesakes(shown)).Where(x=>x.gender==id).ToList();}catch(Exception){}if(parts.Row!=shown||priceBody!=parts.Body)return;if(twins.Count==1){priceStatus.Text="";ShowPriceRow(twins[0]);}else if(twins.Count>1)ShowPriceChoices(twins,"С этим названием разных вещей: "+twins.Count+". Выбери свою по картинке и происхождению.",null);else priceStatus.Text=(id=="male"?"Мужской":"Женской")+" версии с таким названием на сайте нет.";}
  else if(parts==priceWindowParts&&parts.Row==null&&parts.Again!=null&&parts.Body.Children.Count>0){UsePriceParts(parts);RunPriceSearch(parts.Query.Text);}
  MarketChanged();
 }
 // Та же вещь для другого пола: название одинаковое, цена обычно совсем другая.
 FletcherPriceRow GenderTwin(FletcherPriceRow row){
  if(row==null||String.IsNullOrEmpty(row.gender))return null;
  List<FletcherPriceRow> known;return TwinIn(priceMatches,row)??(priceNamesakes.TryGetValue(row.key,out known)?TwinIn(known,row):null);
 }
 static FletcherPriceRow TwinIn(List<FletcherPriceRow> rows,FletcherPriceRow row){string name=FletcherPrices.Normalize(row.name);return rows.Where(x=>!String.IsNullOrEmpty(x.gender)&&x.gender!=row.gender&&x.clothesType==row.clothesType&&FletcherPrices.Normalize(x.name)==name).OrderByDescending(x=>x.soldCount).FirstOrDefault();}
 UIElement GenderChoice(FletcherPriceRow row,List<FletcherPriceRow> twins){
  var twin=twins.FirstOrDefault();
  if(twin==null){var alone=Note(row.gender=="male"?"Мужская версия. Женской с таким названием в продаже нет.":"Женская версия. Мужской с таким названием в продаже нет.");alone.FontSize=11;return alone;}
  var grid=new UniformGrid{Rows=1,Margin=new Thickness(0,0,-6,10)};
  foreach(var gender in new[]{"male","female"}){
   var item=row.gender==gender?row:twin;var n=MarketNumbers(item,data.PriceServer);
   bool many=item!=row&&twins.Count>1;string label=gender=="male"?"Мужская":"Женская",price=many?twins.Count+" разных":n.soldCount>0?Cash(n.averagePrice):NoSale(item);
   var b=Btn("",()=>{if(many)ShowPriceChoices(twins,"С этим названием разных вещей: "+twins.Count+". Выбери свою по картинке и происхождению.",null);else if(item!=priceRow){priceStatus.Text="";ShowPriceRow(item);}});
   var cell=Stack();cell.Children.Add(new TextBlock{Text=label,FontSize=11,HorizontalAlignment=HorizontalAlignment.Center});cell.Children.Add(new TextBlock{Text=price,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center});b.Content=cell;b.Margin=new Thickness(0,0,6,0);b.Padding=new Thickness(8,5,8,6);PaintChip(b,item==row);b.ToolTip=many?"Вещей с таким названием несколько, нажми и выбери":(PickedServer?ServerTitle:"Все серверы вместе")+": "+price+Elsewhere(item);AutomationProperties.SetName(b,label+" версия: "+price);grid.Children.Add(b);
  }
  return grid;
 }

 // ---- Фильтры ----
 void ShowMarketFilters(){
  foreach(var b in marketTabButtons)PaintChip(b,(string)b.Tag==marketTab);
  SetDrop(marketCategory,market.CategoryLabel(),"Объекты");var chosen=priceSources==null?null:priceSources.FirstOrDefault(x=>x.value==market.Source);SetDrop(marketSource,market.Source==null?"Происхождение":chosen!=null?chosen.label:market.Source,"Происхождение");
  marketSource.Visibility=marketTab=="table"?Visibility.Visible:Visibility.Collapsed;marketGender.Visibility=marketTab=="stats"?Visibility.Collapsed:Visibility.Visible;
 }
 void ChooseMarketCategory(){
  var menu=CreateMiniMenu();menu.MaxHeight=420;var refresh=new List<Action>();
  Action<string,Func<bool>,Action> add=(title,on,toggle)=>{var item=new MenuItem{StaysOpenOnClick=true};refresh.Add(()=>{item.Header=(on()?"✓ ":"")+title;});item.Click+=(s,e)=>{toggle();foreach(var again in refresh)again();MarketChanged();};menu.Items.Add(item);};
  add("Все объекты",()=>market.Categories.Count==0,()=>{market.Categories.Clear();market.Types.Clear();});
  foreach(var category in FletcherMarketQuery.AllCategories){string id=category[0];add(category[1],()=>market.Categories.Contains(id),()=>market.ToggleCategory(id));}
  foreach(var type in FletcherMarketQuery.AllTypes){string id=type[0];add("     "+type[1],()=>market.Types.Contains(id),()=>market.ToggleType(id));}
  foreach(var first in refresh)first();menu.PlacementTarget=marketCategory;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
 }
 // Происхождений больше сотни, поэтому список с поиском.
 async void ChooseMarketSource(){
  var popup=new Popup{PlacementTarget=marketSource,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true};var body=new DockPanel{Width=290,Height=330,Margin=new Thickness(10)};TextBox find;var field=SearchField("Найти происхождение",out find);field.Margin=new Thickness(0,0,0,6);DockPanel.SetDock(field,Dock.Top);body.Children.Add(field);
  var list=Stack();body.Children.Add(PageScroll(list));var border=new Border{Child=body,CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),Resources=Resources};Resource(border,Border.BackgroundProperty,"DockBg");Resource(border,Border.BorderBrushProperty,"FrameLine");popup.Child=border;
  Action<string,string> add=(title,id)=>list.Children.Add(ListRow(LinkBtn(OneLine(title,12,market.Source==id?"Accent":"Text"),()=>{market.Source=id;popup.IsOpen=false;MarketChanged();},title),28));
  Action show=()=>{list.Children.Clear();if(priceSources==null)return;string text=find.Text.Trim();if(text=="")add("Любое происхождение",null);foreach(var item in priceSources.Where(x=>x.label.IndexOf(text,StringComparison.CurrentCultureIgnoreCase)>=0))add(item.label,item.value);if(list.Children.Count==0)list.Children.Add(Note("Ничего не найдено."));};
  find.TextChanged+=(s,e)=>show();popup.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;popup.IsOpen=false;}};list.Children.Add(Note("Загружаем список…"));popup.IsOpen=true;find.Focus();
  try{await PriceWebCore();for(int i=0;i<24&&priceSources==null;i++)await Task.Delay(250);}catch(Exception){}
  if(priceSources!=null)show();else{list.Children.Clear();list.Children.Add(Note("Сайт не отдал список происхождений. Попробуй позже."));}
 }
 // Встроенный браузер иногда отдаёт такой ответ, приняв русские буквы за западные: «Авто» превращается в «ÐÐ²Ñ‚Ð¾».
 static string RepairText(string text){
  if(Regex.IsMatch(text,@"\p{IsCyrillic}")||text.IndexOf('\u00D0')<0)return text;var western=System.Text.Encoding.GetEncoding(1252);
  try{return new System.Text.UTF8Encoding(false,true).GetString(text.Select(c=>c<256?(byte)c:western.GetBytes(new[]{c})[0]).ToArray());}catch(ArgumentException){return text;}
 }
 // Список происхождений сайт присылает сам, когда открывается страница цен.
 async void ReadPriceSources(Microsoft.Web.WebView2.Core.CoreWebView2WebResourceResponseReceivedEventArgs e){
  try{
   if(e.Request.Method!="POST"||!e.Request.Uri.StartsWith(FletcherPrices.SiteUrl))return;var stream=await e.Response.GetContentAsync();if(stream==null)return;string text;using(var reader=new StreamReader(stream,System.Text.Encoding.UTF8))text=RepairText(reader.ReadToEnd());
   var match=Regex.Match(text,@"\{""status"":""ok"",""items"":\[.*?\]\}",RegexOptions.Singleline);if(!match.Success)return;var found=new JavaScriptSerializer{MaxJsonLength=4000000}.Deserialize<FletcherSources>(match.Value);
   var items=(found.items??new List<FletcherSource>()).Where(x=>x!=null&&!String.IsNullOrEmpty(x.value)&&!String.IsNullOrEmpty(x.label)).ToList();if(items.Count>0){priceSources=items;if(marketSource!=null)ShowMarketFilters();}
  }catch(Exception){}
 }

 // ---- Загрузка ----
 void MarketChanged(){if(marketList==null)return;ShowMarketFilters();if(PricePageVisible&&!MarketDetailOpen)LoadMarket(false);else marketStale=true;}
 void MarketSearchNow(){marketTyping.Stop();if(marketTab=="stats")marketTab="table";CloseMarketRow();LoadMarket(false);}
 void SearchMarket(string text){marketSetting=true;pricePageParts.Query.Text=text;marketSetting=false;marketTab="table";market.Reset();marketStale=true;marketDetail.Visibility=Visibility.Collapsed;ShowWorkspacePrices();}
 void ShowWorkspacePrices(){
  GoTo("prices");if(priceWindow!=null)priceWindow.Close();UsePriceParts(pricePageParts);ShowMarketPanels();if(marketStale&&!MarketDetailOpen)LoadMarket(false);
  Dispatcher.BeginInvoke(DispatcherPriority.Input,(Action)(()=>{if(PricePageVisible&&!MarketDetailOpen)pricePageParts.Query.Focus();}));
 }
 void ShowMarketPanels(){var list=MarketDetailOpen?Visibility.Collapsed:Visibility.Visible;marketList.Visibility=marketTabs.Visibility=marketFilters.Visibility=marketStatus.Visibility=list;}
 async void LoadMarket(bool more){
  int request=++marketRequest;marketTyping.Stop();marketStale=false;market.Server=data.PriceServer;string gender=data.PriceGender;ShowMarketFilters();
  if(!more){marketRows.Clear();marketPageNumber=0;marketTotal=0;marketMore=false;marketNote=null;marketStatus.Text="Загружаем…";marketList.Opacity=.45;}
  try{
   if(marketTab=="stats"){var stats=await FletcherPrices.Stats(market.StatsPath(),PriceFetch);if(request!=marketRequest)return;priceUpdated=stats.updatedAt;ShowMarketStats(stats);return;}
   string text=FletcherPrices.CleanQuery(pricePageParts.Query.Text);market.Search=text;
   if(marketTab=="favorites"){
    var keys=data.PriceFavorites??new List<string>();var rows=keys.Count==0?new List<FletcherPriceRow>():await FletcherPrices.ByKeys(keys,PriceFetch);
    // Новых вещей в таблице ещё нет - достаём их по странице самой вещи.
    foreach(var key in keys.Where(k=>rows.All(r=>r.key!=k)).Take(40).ToList()){var lost=FletcherCatalog.FromKey(key);if(lost==null)continue;try{var page=await FletcherItems.Load(lost,s=>PriceEval(s,false),PriceFetch,PriceFetch);var back=page==null?null:page.Colors.FirstOrDefault(r=>r.key==key);if(back!=null){back.Catalog=true;rows.Add(back);}}catch(Exception){}}
    if(request!=marketRequest)return;
    string part=FletcherPrices.Normalize(text);marketRows.AddRange(rows.Where(r=>market.Fits(r)&&(gender==null||String.IsNullOrEmpty(r.gender)||r.gender==gender)&&FletcherPrices.Normalize(r.name).Contains(part)).OrderBy(r=>keys.IndexOf(r.key)));marketTotal=marketRows.Count;ShowMarketRows(0);return;
   }
   // Сайт не умеет отбирать по полу, поэтому лишнее убираем сами и при нехватке берём следующую страницу.
   int before=marketRows.Count,asked=0;var others=new List<FletcherPriceRow>();var known=new HashSet<string>(marketRows.Select(r=>r.key));
   do{
    var part=await FletcherPrices.Get(market.TablePath(marketPageNumber+1,gender==null?50:100),PriceFetch);if(request!=marketRequest)return;
    marketPageNumber++;marketTotal=part.total;marketMore=part.hasMore;priceUpdated=part.updatedAt??priceUpdated;asked++;
    foreach(var row in part.rows)if(known.Add(row.key))(gender==null||String.IsNullOrEmpty(row.gender)||row.gender==gender?marketRows:others).Add(row);
   }while(gender!=null&&marketMore&&marketRows.Count<before+40&&asked<6);
   // То же название, но уточнение в скобках на сайте набрано другими буквами.
   if(before==0&&!marketMore&&marketRows.Count+others.Count>0&&text.Contains("(")){
    string wanted=FletcherPrices.Normalize(text),whole=market.Search;market.Search=FletcherPrices.WithoutNote(text);string path=market.TablePath(1,100);market.Search=whole;var wide=await FletcherPrices.Get(path,PriceFetch);if(request!=marketRequest)return;
    foreach(var row in wide.rows)if(FletcherPrices.Normalize(row.name).Contains(wanted)&&known.Add(row.key)){marketTotal++;(gender==null||String.IsNullOrEmpty(row.gender)||row.gender==gender?marketRows:others).Add(row);}
   }
   if(before==0&&text.Length>=3&&market.Source==null&&(market.Categories.Count==0||market.Categories.Contains("clothes"))){var fresh=await MarketCatalog(text,gender,known);if(request!=marketRequest)return;if(fresh==null)marketNote="Каталог одежды сейчас не ответил, самых новых вещей в списке может не быть.";else if(fresh.Count>0){marketTotal+=fresh.Count;marketRows.AddRange(fresh);var order=SortRows(marketRows,market.Sort,market.Descending).ToList();marketRows.Clear();marketRows.AddRange(order);}}
   if(marketRows.Count==0&&!marketMore){
    if(others.Count>0){marketRows.AddRange(others);marketNote=(gender=="male"?"Мужского":"Женского")+" ничего не нашлось, показано всё.";}
    else if(text.Length>=2){var near=await FletcherPrices.Find(text,gender,PriceFetch,PriceFetch,s=>PriceEval(s,false));if(request!=marketRequest)return;marketRows.AddRange(near.Matches.Where(market.Fits));marketTotal=marketRows.Count;if(marketRows.Count>0&&near.Same.Count==0)marketNote="«"+text+"» не найдено. Ниже другие вещи, похожие по названию. Цена у них может быть совсем другой.";}
   }
   ShowMarketRows(before);
  }
  catch(Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException){if(request==marketRequest)MarketProblem("Нужен Microsoft Edge WebView2 Runtime (его же использует браузер Companion). Установи его с сайта Microsoft.");}
  catch(Exception error){if(request==marketRequest)MarketProblem(error.Message);}
 }
 // Вещи из каталога, которых нет в таблице цен. null - каталог не ответил.
 async Task<List<FletcherPriceRow>> MarketCatalog(string text,string gender,HashSet<string> known){
  try{
   string wanted=FletcherPrices.Normalize(text);var models=await FletcherCatalog.Ask(text,s=>PriceEval(s,false));
   var rows=models.SelectMany(FletcherCatalog.Rows).Where(r=>!known.Contains(r.key)&&market.Fits(r)&&(gender==null||r.gender==gender)&&(FletcherPrices.Normalize(r.name)==wanted||r.Market&&FletcherPrices.Normalize(r.name).Contains(wanted))).OrderByDescending(r=>FletcherPrices.Normalize(r.name)==wanted).Take(24).ToList();
   rows=await FletcherCatalog.Complete(rows,PriceFetch,PriceFetch);return rows.Where(r=>known.Add(r.key)&&(FletcherPrices.Normalize(r.name)==wanted||r.Failed||MarketNumbers(r,data.PriceServer).soldCount>0)).ToList();
  }catch(Exception){return null;}
 }
 void MarketProblem(string message){marketStale=true;marketList.Opacity=1;marketStatus.Text="";ClearMarketList();marketList.Children.Add(Text(message,12));var again=Btn("Повторить",()=>LoadMarket(false));again.HorizontalAlignment=HorizontalAlignment.Left;again.Margin=new Thickness(0,6,0,0);marketList.Children.Add(again);}
 void ClearMarketList(){marketList.Children.Clear();marketGrids.Clear();marketPictures.Clear();}
 string MarketUpdated(){DateTime at;return DateTime.TryParse(priceUpdated,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out at)?" · обновлено "+at.ToLocalTime().ToString("dd.MM HH:mm"):"";}

 // ---- Таблица и избранное ----
 static readonly double[] MarketWidths={44,0,70,74,94,62,70,30};
 Grid MarketGrid(){var grid=new Grid{Background=Brushes.Transparent};for(int i=0;i<MarketWidths.Length;i++)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=i==1?new GridLength(1,GridUnitType.Star):new GridLength(MarketWidths[i])});marketGrids.Add(grid);return grid;}
 // В узком окне остаются название, продажи и средняя цена.
 void FitMarketColumns(Grid grid){
  double width=marketList.ActualWidth;bool wide=width<=0||width>=590;
  foreach(int column in new[]{3,5,6}){grid.ColumnDefinitions[column].Width=new GridLength(wide?MarketWidths[column]:0);foreach(UIElement child in grid.Children)if(Grid.GetColumn(child)==column)child.Visibility=wide?Visibility.Visible:Visibility.Collapsed;}
 }
 void MarketCell(Grid grid,int column,FrameworkElement child){Grid.SetColumn(child,column);child.VerticalAlignment=VerticalAlignment.Center;grid.Children.Add(child);}
 // Числа для выбранного сервера; без сервера - по всем.
 static FletcherPriceServer MarketNumbers(FletcherPriceRow row,string server){
  if(!String.IsNullOrEmpty(server))return row.servers.FirstOrDefault(s=>s.serverId==server)??new FletcherPriceServer();
  return new FletcherPriceServer{totalCount=row.totalCount,soldCount=row.soldCount,averagePrice=row.averagePrice,minPrice=row.minPrice,maxPrice=row.maxPrice};
 }
 UIElement MarketHeader(){
  var grid=MarketGrid();var ids=new[]{"name","soldCount","totalCount","averagePrice","minPrice","maxPrice"};var names=new[]{"Название","Продано","Всего","Средняя","Мин.","Макс."};bool favorites=marketTab=="favorites";
  for(int i=0;i<ids.Length;i++){
   string id=ids[i];bool on=favorites?marketFavoriteSort==id:market.Sort==id,down=favorites?marketFavoriteDown:market.Descending;var label=OneLine(names[i]+(on?down?" ▼":" ▲":""),11,on?"Accent":"Muted");label.TextTrimming=TextTrimming.None;if(i>0)label.TextAlignment=TextAlignment.Right;
   var button=LinkBtn(label,()=>SortMarket(id),"Сортировать: "+names[i]);button.ToolTip=i==1?"Продано за 30 дней":i==2?"Сколько таких предметов у игроков":"Нажми, чтобы отсортировать";MarketCell(grid,i==0?1:i+1,button);
  }
  FitMarketColumns(grid);return ListRow(grid,26);
 }
 void SortMarket(string id){
  if(marketTab=="favorites"){if(marketFavoriteSort!=id){marketFavoriteSort=id;marketFavoriteDown=id!="name";}else if(marketFavoriteDown==(id!="name"))marketFavoriteDown=!marketFavoriteDown;else marketFavoriteSort=null;ShowMarketRows(0);return;}
  if(market.Sort==id)market.Descending=!market.Descending;else{market.Sort=id;market.Descending=id!="name";}LoadMarket(false);
 }
 IEnumerable<FletcherPriceRow> FavoriteOrder(){
  return marketFavoriteSort==null?marketRows:SortRows(marketRows,marketFavoriteSort,marketFavoriteDown);
 }
 IEnumerable<FletcherPriceRow> SortRows(List<FletcherPriceRow> rows,string sort,bool down){
  if(sort=="name")return down?rows.OrderByDescending(r=>r.name,StringComparer.CurrentCulture):rows.OrderBy(r=>r.name,StringComparer.CurrentCulture);
  Func<FletcherPriceRow,double> value=r=>{var n=MarketNumbers(r,data.PriceServer);return sort=="soldCount"?n.soldCount:sort=="totalCount"?n.totalCount:sort=="averagePrice"?n.averagePrice:sort=="minPrice"?n.minPrice:n.maxPrice;};
  return down?rows.OrderByDescending(value):rows.OrderBy(value);
 }
 void ShowMarketRows(int from){
  marketList.Opacity=1;if(from==0){ClearMarketList();if(!MarketDetailOpen)workspacePrices.ScrollToTop();}else if(marketList.Children.Count>0&&marketList.Children[marketList.Children.Count-1] is Button)marketList.Children.RemoveAt(marketList.Children.Count-1);
  bool favorites=marketTab=="favorites";
  if(marketRows.Count==0){marketStatus.Text="";marketList.Children.Add(Note(!favorites?"Ничего не найдено. Попробуй часть названия или сними фильтры.":data.PriceFavorites==null||data.PriceFavorites.Count==0?"В избранном пока пусто. Отметь предмет звёздочкой в таблице.":"В избранном есть предметы, но их скрывают поиск или фильтры."));return;}
  string count=favorites&&marketRows.Count<data.PriceFavorites.Count?"Показано: "+marketRows.Count+" из "+data.PriceFavorites.Count:data.PriceGender==null||favorites||marketNote!=null?"Найдено: "+marketTotal.ToString("N0",CultureInfo.GetCultureInfo("ru-RU")):"Показано: "+marketRows.Count;
  marketStatus.Text=count+" · цены: "+(PickedServer?ServerTitle:"все серверы вместе")+" · за 30 дней"+(favorites?"":MarketUpdated());
  if(from==0&&marketNote!=null){var note=Text(marketNote,12,"Accent");note.Margin=new Thickness(0,0,0,8);marketList.Children.Add(note);}
  marketSame=new HashSet<string>(marketRows.GroupBy(r=>FletcherPrices.Normalize(r.name)+"|"+r.gender+"|"+r.category).Where(g=>g.Count()>1).SelectMany(g=>g.Select(r=>r.key)));
  if(from==0)marketList.Children.Add(MarketHeader());foreach(var row in favorites?FavoriteOrder():marketRows.Skip(from))marketList.Children.Add(MarketRow(row));
  if(marketMore&&!favorites){var more=Btn("Загрузить ещё",()=>{});more.Click+=(s,e)=>{more.IsEnabled=false;more.Content="Загружаем…";LoadMarket(true);};more.HorizontalAlignment=HorizontalAlignment.Center;more.Margin=new Thickness(0,10,0,0);marketList.Children.Add(more);}
  Dispatcher.BeginInvoke(DispatcherPriority.Background,(Action)LoadVisiblePictures);
 }
 UIElement MarketRow(FletcherPriceRow row){
  var grid=MarketGrid();var n=MarketNumbers(row,data.PriceServer);var picture=new Border{Width=36,Height=36,CornerRadius=new CornerRadius(6),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,4,0,4)};Resource(picture,Border.BackgroundProperty,"Field");marketPictures.Add(new KeyValuePair<Border,FletcherPriceRow>(picture,row));MarketCell(grid,0,picture);
  // Название целиком: в скобках бывает главное - «На груди» или «На спину».
  var names=Stack();names.Margin=new Thickness(0,4,6,4);var name=Text(row.name,12);name.FontWeight=FontWeights.Normal;name.Margin=new Thickness(0);names.Children.Add(name);names.Children.Add(OneLine(KindText(row),11,"Muted"));if(marketSame.Contains(row.key)){var same=Text("Название как у другой вещи, сверь картинку",11,"Accent");same.FontWeight=FontWeights.Normal;same.Margin=new Thickness(0);names.Children.Add(same);}MarketCell(grid,1,names);
  bool sold=n.soldCount>0;Action<int,string,string,string> number=(column,text,hint,color)=>{var cell=Digits(text,12,color);if(column!=4)cell.FontWeight=FontWeights.Normal;cell.TextAlignment=TextAlignment.Right;cell.ToolTip=hint;MarketCell(grid,column,cell);};
  number(2,PriceChart.Short(n.soldCount),"Продано за 30 дней: "+Count(n.soldCount),"Muted");number(3,n.totalCount>0?PriceChart.Short(n.totalCount):"—",n.totalCount>0?"Всего у игроков: "+Count(n.totalCount):"Для этой категории сайт не показывает","Muted");
  number(4,sold?Cash(n.averagePrice):"—",(PickedServer?"Средняя цена на "+ServerTitle:"Средняя по всем серверам")+(sold?"":": продаж не было"),"Text");number(5,sold?PriceChart.Short(n.minPrice):"—","Самая низкая: "+Cash(n.minPrice),"Muted");number(6,sold?PriceChart.Short(n.maxPrice):"—","Самая высокая: "+Cash(n.maxPrice),"Muted");
  MarketCell(grid,7,StarButton(row));FitMarketColumns(grid);
  var line=ListRow(grid,44);var open=LinkBtn(line,()=>OpenMarketRow(row),row.name+(row.gender=="male"?" (муж.)":row.gender=="female"?" (жен.)":""));
  if(marketTab=="favorites")open.MouseRightButtonUp+=(s,e)=>{e.Handled=true;var menu=CreateMiniMenu();AddMiniMenu(menu,"Поднять выше",()=>MoveFavorite(row.key,-1));AddMiniMenu(menu,"Опустить ниже",()=>MoveFavorite(row.key,1));AddMiniMenu(menu,"Убрать из избранного",()=>{ToggleFavorite(row.key);LoadMarket(false);});menu.PlacementTarget=open;menu.Placement=PlacementMode.MousePoint;menu.IsOpen=true;};
  return open;
 }
 Button StarButton(FletcherPriceRow row){
  Func<bool> on=()=>data.PriceFavorites!=null&&data.PriceFavorites.Contains(row.key);Button star=null;Action paint=()=>{SetIcon(star,on()?"starred":"star",on()?"Убрать из избранного":"В избранное");Resource((FrameworkElement)star.Content,CompanionGlyph.InkProperty,on()?"Accent":"Muted");};
  star=IconBtn("star",()=>{ToggleFavorite(row.key);paint();},"В избранное");star.Click+=(s,e)=>e.Handled=true;star.HorizontalAlignment=HorizontalAlignment.Right;paint();return star;
 }
 void ToggleFavorite(string key){if(String.IsNullOrEmpty(key))return;if(data.PriceFavorites==null)data.PriceFavorites=new List<string>();if(!data.PriceFavorites.Remove(key)){if(data.PriceFavorites.Count>=500){Say("В избранном может быть до 500 предметов.");return;}data.PriceFavorites.Add(key);}Save();if(marketTab=="favorites")marketStale=true;}
 // Меняем местами с соседом, который виден в списке (часть избранного может быть скрыта фильтром).
 void MoveFavorite(string key,int step){marketFavoriteSort=null;int at=marketRows.FindIndex(r=>r.key==key),to=at+step;if(at<0||to<0||to>=marketRows.Count)return;var keys=data.PriceFavorites;int a=keys.IndexOf(key),b=keys.IndexOf(marketRows[to].key);if(a<0||b<0)return;keys[a]=keys[b];keys[b]=key;Save();LoadMarket(false);}

 // Картинки грузим только для строк, которые видно.
 void LoadVisiblePictures(){
  if(!PricePageVisible||MarketDetailOpen)return;
  foreach(var pair in marketPictures.ToList()){
   if(!pair.Key.IsVisible||!workspacePrices.IsAncestorOf(pair.Key))continue;double top=pair.Key.TranslatePoint(new Point(0,0),workspacePrices).Y;if(top<-250||top>workspacePrices.ActualHeight+250)continue;
   marketPictures.Remove(pair);FillPicture(pair.Key,pair.Value,72,3);
  }
 }
 async void FillPicture(Border target,FletcherPriceRow row,int size,double margin){var image=await PriceImage(row.image,size);if(image!=null)target.Child=new Image{Source=image,Stretch=Stretch.Uniform,Margin=new Thickness(margin)};}

 // ---- Карточка предмета ----
 async void OpenMarketRow(FletcherPriceRow row){
  UsePriceParts(pricePageParts);if(!MarketDetailOpen)marketScroll=workspacePrices.VerticalOffset;int request=++priceRequest;marketDetail.Visibility=Visibility.Visible;ShowMarketPanels();workspacePrices.ScrollToTop();pricePageParts.Row=null;priceBody.Children.Clear();priceStatus.Text="Загружаем…";
  // Поиск по точному названию даёт цены по всем серверам, версию для другого пола и похожие вещи.
  FletcherPriceRow full=null;try{var found=await FletcherPrices.Search(FletcherPrices.WithoutNote(row.name),100,PriceFetch);string name=FletcherPrices.Normalize(row.name);full=found.rows.FirstOrDefault(r=>r.key==row.key);var near=found.rows.Where(r=>r.key!=row.key).OrderByDescending(r=>FletcherPrices.Likeness(name,r.name)).ThenByDescending(r=>r.soldCount).Take(11).ToList();if(full==null)full=(await FletcherPrices.ByKeys(new List<string>{row.key},PriceFetch)).FirstOrDefault();if(request!=priceRequest)return;priceMatches=near;if(full!=null)priceMatches.Insert(0,full);}
  catch(Exception error){if(request==priceRequest&&priceBody==pricePageParts.Body)ShowPriceProblem(error.Message);return;}
  if(full==null&&row.Catalog){if(row.Failed)await FletcherCatalog.Fill(row,PriceFetch);if(request!=priceRequest)return;full=row;priceMatches.Insert(0,row);}
  if(!MarketDetailOpen||priceBody!=pricePageParts.Body)return;if(full==null){ShowPriceProblem("Сайт не отдал данные по этому предмету. Попробуй позже.");return;}
  priceStatus.Text="";ShowPriceRow(full);
 }
 void CloseMarketRow(){
  if(!MarketDetailOpen)return;priceRequest++;marketDetail.Visibility=Visibility.Collapsed;pricePageParts.Row=null;pricePageParts.Body.Children.Clear();ShowMarketPanels();
  if(marketStale){LoadMarket(false);return;}
  workspacePrices.UpdateLayout();workspacePrices.ScrollToVerticalOffset(marketScroll);Dispatcher.BeginInvoke(DispatcherPriority.Background,(Action)LoadVisiblePictures);
 }

 // ---- Статистика ----
 void ShowMarketStats(FletcherStats stats){
  marketList.Opacity=1;ClearMarketList();workspacePrices.ScrollToTop();marketStatus.Text=(String.IsNullOrEmpty(data.PriceServer)?"Все серверы":data.PriceServerName??data.PriceServer)+" · за 30 дней"+MarketUpdated();
  var summary=stats.summary??new FletcherStatsSummary();var totals=new Grid{Margin=new Thickness(0,0,0,12)};Fact(totals,"Продано",Count(summary.sold30d)).FontSize=16;var money=Fact(totals,"На сумму","≈ $ "+PriceChart.Short(summary.soldSum));money.FontSize=16;money.ToolTip=Cash(summary.soldSum)+" (средняя цена × продано)";marketList.Children.Add(totals);
  if(stats.sections!=null)foreach(var item in new[]{new[]{"transport","Транспорт"},new[]{"items","Предметы"},new[]{"clothes","Одежда"}}){
   FletcherStatsSection section;if(!stats.sections.TryGetValue(item[0],out section)||section==null)continue;var line=new DockPanel();var value=Digits("продано "+PriceChart.Short(section.sold30d)+(item[0]=="clothes"?"":" · всего "+PriceChart.Short(section.onServer)),12,"Muted");value.FontWeight=FontWeights.Normal;value.ToolTip="Продано: "+Count(section.sold30d)+(item[0]=="clothes"?"":". Всего у игроков: "+Count(section.onServer));DockPanel.SetDock(value,Dock.Right);line.Children.Add(value);line.Children.Add(OneLine(item[1],12));marketList.Children.Add(ListRow(line,28));
  }
  var heading=Heading("Топ 10");heading.Margin=new Thickness(0,16,0,6);marketList.Children.Add(heading);var chips=new WrapPanel();marketList.Children.Add(chips);var place=Stack();marketList.Children.Add(place);var buttons=new List<Button>();
  Func<string,List<FletcherPriceRow>> rows=id=>{List<FletcherPriceRow> found;return stats.top10!=null&&stats.top10.TryGetValue(id,out found)&&found!=null?found.Where(r=>r!=null&&!String.IsNullOrEmpty(r.name)).ToList():new List<FletcherPriceRow>();};
  if(rows(marketTop).Count==0)marketTop="bySold";
  Action show=()=>{foreach(var b in buttons)PaintChip(b,(string)b.Tag==marketTop);place.Children.Clear();marketGrids.Clear();marketPictures.Clear();foreach(var row in rows(marketTop)){if(row.servers==null)row.servers=new List<FletcherPriceServer>();place.Children.Add(MarketRow(row));}if(place.Children.Count==0)place.Children.Add(Note("По этим фильтрам продаж нет."));Dispatcher.BeginInvoke(DispatcherPriority.Background,(Action)LoadVisiblePictures);};
  foreach(var item in new[]{new[]{"bySold","По продажам"},new[]{"byCount","По количеству"},new[]{"byAvg","По средней цене"}}){string id=item[0];if(rows(id).Count==0&&id!="bySold")continue;var chip=Btn(item[1],()=>{marketTop=id;show();});chip.Tag=id;chip.MinHeight=28;chip.Padding=new Thickness(10,3,10,3);buttons.Add(chip);chips.Children.Add(chip);}
  show();
 }
}
