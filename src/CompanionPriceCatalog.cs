using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

// Вещи из новых кейсов в общую таблицу цен сайта попадают не сразу, хотя на странице самой
// вещи цены уже есть. Поэтому ищем ещё и по каталогу одежды, а цены берём со страницы вещи.

public class FletcherCatalogModel {public string key{get;set;}public string gender{get;set;}public string slot{get;set;}public bool market{get;set;}public List<FletcherTexture> textures{get;set;}public List<string> sources{get;set;}
 public string Origin(){return sources==null?"":String.Join(", ",sources.Where(s=>!String.IsNullOrEmpty(s)).Select(s=>s.Replace("\\\"","\"")).Distinct());}
}

public static class FletcherCatalog {
 const string Files="https://files.fletcher-wiki.com/";
 // Вид одежды в ключе таблицы цен: группа и номер, между ними пол.
 static readonly Dictionary<string,string[]> slots=new Dictionary<string,string[]>{{"mask",new[]{"0","1"}},{"gloves",new[]{"0","3"}},{"legs",new[]{"0","4"}},{"bag",new[]{"0","5"}},{"shoes",new[]{"0","6"}},{"accessory",new[]{"0","7"}},{"undershirt",new[]{"0","8"}},{"decal",new[]{"0","10"}},{"top",new[]{"0","11"}},{"head",new[]{"1","0"}},{"glasses",new[]{"1","1"}},{"ear",new[]{"1","2"}},{"watch",new[]{"1","6"}}};
 static readonly Dictionary<string,KeyValuePair<DateTime,List<FletcherCatalogModel>>> cache=new Dictionary<string,KeyValuePair<DateTime,List<FletcherCatalogModel>>>();
 static string Script(string path){
  return "fetch("+new JavaScriptSerializer().Serialize(path)+",{credentials:'include'}).then(async r=>{if(r.status!==200)return '__HTTP '+r.status;const h=await r.text();"
   +@"const t=[...h.matchAll(/self\.__next_f\.push\(\[1,(""(?:[^""\\]|\\.)*"")\]\)/g)].map(m=>JSON.parse(m[1])).join('');if(!t)return '__HTTP 0';"
   +@"const cut=b=>{let d=0,s=false;for(let j=b;j<t.length;j++){const c=t[j];if(s){if(c==='\\')j++;else if(c==='""')s=false;}else if(c==='""')s=true;else if(c==='{'||c==='[')d++;else if((c==='}'||c===']')&&--d===0)return JSON.parse(t.slice(b,j+1));}return null;};"
   +@"const label={};for(const m of t.matchAll(/\{""value"":""([^""]+)"",""label"":""((?:[^""\\]|\\.)*)""/g))label[m[1]]=m[2];"
   +@"const text=v=>typeof v==='string'&&v[0]!=='$'?v:null,list=v=>Array.isArray(v)?v:[],out=[];let i=-1;while((i=t.indexOf('""item"":{""key"":""',i+1))>=0){let o;try{o=cut(i+7);}catch(e){continue;}if(!o||!list(o.textures).length)continue;"
   +"out.push({key:text(o.key),gender:text(o.gender),slot:text(o.slot),market:o.hasMarket!==false,textures:list(o.textures).map(x=>({id:typeof x.id==='number'?x.id:0,image:text(x.image),name:text(x.name)})),sources:list(o.sources).filter(x=>x&&x.active!==false).map(x=>text(x.label)||label[x.key]||null)});}return JSON.stringify(out);})";
 }
 public static async Task<List<FletcherCatalogModel>> Ask(string query,Func<string,Task<string>> run){
  string path="/majestic/clothes?q="+Uri.EscapeDataString(query);KeyValuePair<DateTime,List<FletcherCatalogModel>> hit;if(cache.TryGetValue(path,out hit)&&hit.Key>DateTime.UtcNow)return hit.Value;
  string text=await run(Script(path));if(String.IsNullOrEmpty(text)||text.StartsWith("__HTTP"))throw new IOException("Каталог одежды Fletcher Wiki не ответил.");
  List<FletcherCatalogModel> list;try{list=new JavaScriptSerializer{MaxJsonLength=8000000}.Deserialize<List<FletcherCatalogModel>>(text);}catch(Exception){throw new InvalidDataException("Сайт изменил каталог одежды.");}
  list=(list??new List<FletcherCatalogModel>()).Where(m=>m!=null&&m.key!=null&&m.key.Split(':').Length==3&&m.slot!=null&&slots.ContainsKey(m.slot)&&m.textures!=null).ToList();
  if(cache.Count>200)cache.Clear();cache[path]=new KeyValuePair<DateTime,List<FletcherCatalogModel>>(DateTime.UtcNow.AddMinutes(10),list);return list;
 }
 public static List<FletcherPriceRow> Rows(FletcherCatalogModel model){
  var slot=slots[model.slot];string start="c:"+slot[0]+":"+(model.gender=="female"?"1":"0")+":"+slot[1]+":"+model.key.Split(':')[2]+":",origin=model.Origin();
  return model.textures.Where(t=>t!=null&&!String.IsNullOrEmpty(t.name)&&t.image!=null).Select(t=>new FletcherPriceRow{key=start+t.id,category="clothes",name=t.name,image=t.image.StartsWith("https://")?t.image:Files+t.image,@ref=new FletcherPriceRef{kind="clothes",id=model.key},gender=model.gender,clothesType=model.slot,servers=new List<FletcherPriceServer>(),Origin=origin,Catalog=true,Market=model.market}).ToList();
 }
 static string Model(FletcherPriceRow row){return row.key.Substring(0,row.key.LastIndexOf(':'));}
 // Цены: сначала из таблицы. Если модели там нет ни в одном цвете - со страницы самой вещи.
 public static async Task<List<FletcherPriceRow>> Complete(List<FletcherPriceRow> rows,Func<string,Task<string>> fetch,Func<string,string,Task<string>> post){
  if(rows.Count==0)return rows;var known=new Dictionary<string,FletcherPriceRow>();foreach(var row in await FletcherPrices.ByKeys(rows.Select(r=>r.key).ToList(),post))known[row.key]=row;
  var covered=new HashSet<string>(known.Keys.Select(k=>k.Substring(0,k.LastIndexOf(':'))));
  await FillAll(rows.Where(r=>r.Market&&!covered.Contains(Model(r))),fetch);
  return rows.Select(r=>{FletcherPriceRow found;if(!known.TryGetValue(r.key,out found))return r;found.Origin=r.Origin;return found;}).ToList();
 }
 public static async Task FillAll(IEnumerable<FletcherPriceRow> rows,Func<string,Task<string>> fetch){
  var gate=new SemaphoreSlim(4);await Task.WhenAll(rows.Select(async row=>{await gate.WaitAsync();try{await Fill(row,fetch);}finally{gate.Release();}}).ToList());
 }
 public static async Task Fill(FletcherPriceRow row,Func<string,Task<string>> fetch){
  row.Failed=false;FletcherHistory data;try{data=await FletcherTrends.Load(row,fetch);}catch(Exception){row.Failed=true;return;}
  if(data==null||data.summary==null)return;
  row.soldCount=data.summary.soldCount;row.totalCount=data.summary.totalCount;row.averagePrice=data.summary.averagePrice;row.minPrice=data.summary.minPrice;row.maxPrice=data.summary.maxPrice;row.servers=data.servers.Cast<FletcherPriceServer>().ToList();
 }
 // Избранное хранит только ключ. Вещь, которой нет в таблице, восстанавливаем по её странице.
 public static FletcherPriceRow FromKey(string key){
  var part=(key??"").Split(':');if(part.Length!=6||part[0]!="c")return null;var slot=slots.FirstOrDefault(s=>s.Value[0]==part[1]&&s.Value[1]==part[3]);if(slot.Key==null)return null;string gender=part[2]=="1"?"female":"male";
  return new FletcherPriceRow{key=key,category="clothes",name="",gender=gender,clothesType=slot.Key,@ref=new FletcherPriceRef{kind="clothes",id=gender+":"+slot.Key+":"+part[4]},servers=new List<FletcherPriceServer>(),Catalog=true,Market=true};
 }
}

public partial class Companion {
 // Все вещи с тем же названием: версия для другого пола и «тёзки» - другие модели со своей ценой.
 readonly Dictionary<string,List<FletcherPriceRow>> priceNamesakes=new Dictionary<string,List<FletcherPriceRow>>();
 static bool SameName(FletcherPriceRow a,FletcherPriceRow b){return FletcherPrices.Normalize(a.name)==FletcherPrices.Normalize(b.name);}
 async Task<List<FletcherPriceRow>> FindNamesakes(FletcherPriceRow row){
  List<FletcherPriceRow> ready;if(priceNamesakes.TryGetValue(row.key,out ready))return ready;
  var lookup=await FletcherPrices.Find(row.name,null,PriceFetch,PriceFetch,s=>PriceEval(s,false));var list=lookup.Same.Where(x=>x.key!=row.key&&x.category==row.category&&x.clothesType==row.clothesType).ToList();
  if(lookup.Partial)return list;if(priceNamesakes.Count>300)priceNamesakes.Clear();priceNamesakes[row.key]=list;return list;
 }
 async void LoadNamesakes(FletcherPriceRow row,StackPanel holder,StackPanel warning){
  List<FletcherPriceRow> all;try{all=await FindNamesakes(row);}catch(Exception){return;}if(priceRow!=row)return;
  holder.Children.Clear();warning.Children.Clear();var twins=all.Where(x=>!String.IsNullOrEmpty(x.gender)&&x.gender!=row.gender).ToList();if(!String.IsNullOrEmpty(row.gender))holder.Children.Add(GenderChoice(row,twins));
  var others=all.Where(x=>x.gender==row.gender).ToList();if(others.Count==0)return;
  var note=Text("Есть ещё вещи с точно таким же названием: "+others.Count+". Цена у них другая, сверь картинку и происхождение.",12,"Accent");note.Margin=new Thickness(0,0,0,4);warning.Children.Add(note);
  var list=new List<FletcherPriceRow>{row};list.AddRange(others);var show=Btn("Сравнить",()=>ShowPriceChoices(list,"С этим названием разных вещей: "+list.Count+". Выбери свою по картинке и происхождению.",null));show.MinHeight=28;show.Padding=new Thickness(10,3,10,3);show.HorizontalAlignment=HorizontalAlignment.Left;show.Margin=new Thickness(0,0,0,10);warning.Children.Add(show);
 }
 string NoSale(FletcherPriceRow row){return row.Failed?"нет данных":"нет продаж";}
 // Список на выбор вместо цены. asked задан, когда точного названия нет: это другие вещи, и цены здесь не показываем.
 void ShowPriceChoices(List<FletcherPriceRow> rows,string title,string asked){
  if(priceBody==null)return;var panel=new[]{pricePageParts,priceWindowParts}.FirstOrDefault(p=>p!=null&&p.Body==priceBody);priceRow=null;priceStatus.Text="";priceBody.Children.Clear();
  if(panel!=null){panel.Row=null;panel.Matches=priceMatches;panel.Again=()=>ShowPriceChoices(rows,title,asked);}
  var head=Text(title,13,"Accent");head.FontWeight=FontWeights.SemiBold;head.Margin=new Thickness(0,0,0,8);priceBody.Children.Add(head);
  foreach(var row in rows){
   var item=row;var line=new DockPanel{Margin=new Thickness(0,6,0,6)};var picture=new Border{Width=60,Height=60,CornerRadius=new CornerRadius(7),Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Top};Resource(picture,Border.BackgroundProperty,"Field");FillPicture(picture,item,120,3);DockPanel.SetDock(picture,Dock.Left);line.Children.Add(picture);
   var n=MarketNumbers(item,data.PriceServer);string price=n.soldCount>0?Cash(n.averagePrice):NoSale(item);
   if(asked==null){var right=Stack();right.Margin=new Thickness(8,0,0,0);right.VerticalAlignment=VerticalAlignment.Center;var big=Digits(price,13);big.TextAlignment=TextAlignment.Right;right.Children.Add(big);var small=Digits((PickedServer?ServerTitle:"все серверы")+(n.soldCount>0?" · "+Count(n.soldCount):""),11,"Muted");small.FontWeight=FontWeights.Normal;small.TextAlignment=TextAlignment.Right;right.Children.Add(small);DockPanel.SetDock(right,Dock.Right);line.Children.Add(right);}
   var names=Stack();names.VerticalAlignment=VerticalAlignment.Center;var name=Text(item.name,12);name.Margin=new Thickness(0);names.Children.Add(name);names.Children.Add(OneLine(KindText(item),11,"Muted"));var origin=Text("",11,"Muted");origin.FontWeight=FontWeights.Normal;origin.Margin=new Thickness(0);names.Children.Add(origin);line.Children.Add(names);LoadOrigin(item,origin);
   var button=LinkBtn(line,()=>{
    ShowPriceRow(item);var back=IconTextBtn("back","К выбору",()=>ShowPriceChoices(rows,title,asked));back.MinHeight=28;back.Padding=new Thickness(9,3,12,3);back.HorizontalAlignment=HorizontalAlignment.Left;back.Margin=new Thickness(0,0,0,10);priceBody.Children.Insert(0,back);
    priceStatus.Text=asked==null?"":"Искали «"+asked+"». Это другая вещь.";
   },(asked==null?"Вещь: ":"Похожая: ")+item.name+(asked==null?", "+price:""));priceBody.Children.Add(ListRow(button,64));
  }
 }
 async void LoadOrigin(FletcherPriceRow row,TextBlock target){
  string text=row.Origin;if(String.IsNullOrEmpty(text)&&row.category=="clothes"){try{var item=await FletcherItems.Load(row,s=>PriceEval(s,false),PriceFetch,PriceFetch);if(item!=null)text=row.Origin=String.Join(", ",item.sources);}catch(Exception){}}
  target.Text=String.IsNullOrEmpty(text)?"":"Происхождение: "+text;target.Visibility=target.Text==""?Visibility.Collapsed:Visibility.Visible;
 }
 // Что показать после поиска: цену - только если вещь с таким названием ровно одна.
 void ShowPriceFound(FletcherLookup lookup,string query){
  string partial=lookup.Partial?" Каталог одежды сейчас не ответил, новых вещей в списке может не быть.":"",wanted=data.PriceGender;
  if(lookup.Same.Count==0){ShowPriceChoices(lookup.Matches,"«"+query+"» не найдено. Ниже другие вещи, похожие по названию. Цена у них может быть совсем другой."+partial,query);return;}
  var mine=lookup.Same.Where(r=>String.IsNullOrEmpty(wanted)||String.IsNullOrEmpty(r.gender)||r.gender==wanted).ToList();
  if(mine.Count==0){ShowPriceChoices(lookup.Same,(wanted=="male"?"Мужской":"Женской")+" версии с таким названием нет. Есть "+(wanted=="male"?"женская.":"мужская.")+partial,null);return;}
  if(mine.GroupBy(r=>r.gender+"|"+r.category+"|"+r.clothesType).Any(g=>g.Count()>1)||mine.Select(r=>r.category+"|"+r.clothesType).Distinct().Count()>1){ShowPriceChoices(mine,"С этим названием разных вещей: "+mine.Count+". Выбери свою по картинке и происхождению."+partial,null);return;}
  ShowPriceRow(mine[0]);priceStatus.Text=partial.Trim();
 }
}