using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

// Расцветки вещи и сведения о ней. Сайт показывает их на странице самого предмета, цены
// расцветок берутся из той же таблицы маркетплейса: у каждой расцветки свой ключ и своя цена.

public class FletcherTexture {public int id{get;set;}public string image{get;set;}public string name{get;set;}}
public class FletcherShopPrice {public double amount{get;set;}public string type{get;set;}}
public class FletcherSimilar {public string key{get;set;}public string name{get;set;}public FletcherTexture texture{get;set;}}
public class FletcherItem {
 public string slot{get;set;}public string gender{get;set;}public string number{get;set;}public string description{get;set;}public double weight{get;set;}public bool? tradable{get;set;}public FletcherShopPrice price{get;set;}
 public List<string> sources{get;set;}public List<FletcherTexture> textures{get;set;}public List<FletcherSimilar> similar{get;set;}
 [ScriptIgnore] public List<FletcherPriceRow> Colors=new List<FletcherPriceRow>(),Near=new List<FletcherPriceRow>();
}

public static class FletcherItems {
 const string Files="https://files.fletcher-wiki.com/";
 static readonly Dictionary<string,KeyValuePair<DateTime,FletcherItem>> cache=new Dictionary<string,KeyValuePair<DateTime,FletcherItem>>();
 // Номер модели без расцветки. У машин и домов таких страниц нет.
 public static string Id(FletcherPriceRow row){return row==null||row.@ref==null||row.@ref.id==null||!(row.@ref.kind=="clothes"||row.@ref.kind=="item")?null:row.@ref.kind+"/"+Convert.ToString(row.@ref.id,CultureInfo.InvariantCulture);}
 public static FletcherItem Cached(FletcherPriceRow row){string id=Id(row);KeyValuePair<DateTime,FletcherItem> hit;return id!=null&&cache.TryGetValue(id,out hit)&&hit.Key>DateTime.UtcNow?hit.Value:null;}
 // Страница предмета несёт в себе его описание. Берём из него только нужное.
 static string Script(string path){
  return "fetch("+new JavaScriptSerializer().Serialize(path)+",{credentials:'include'}).then(async r=>{if(r.status!==200)return '__HTTP '+r.status;const h=await r.text();"
   +@"const t=[...h.matchAll(/self\.__next_f\.push\(\[1,(""(?:[^""\\]|\\.)*"")\]\)/g)].map(m=>JSON.parse(m[1])).join('');"
   +@"const cut=k=>{const i=t.indexOf('""'+k+'"":');if(i<0)return null;const b=i+k.length+3;if(t[b]!=='{'&&t[b]!=='[')return null;let d=0,s=false;for(let j=b;j<t.length;j++){const c=t[j];if(s){if(c==='\\')j++;else if(c==='""')s=false;}else if(c==='""')s=true;else if(c==='{'||c==='[')d++;else if((c==='}'||c===']')&&--d===0)return JSON.parse(t.slice(b,j+1));}return null;};"
   +"const list=v=>Array.isArray(v)?v:[],text=v=>typeof v==='string'&&v[0]!=='$'?v:null,num=v=>typeof v==='number'?v:0,tex=x=>({id:num(x.id),image:text(x.image),name:text(x.name)});const o=cut('item');if(!o)return '';"
   +"return JSON.stringify({slot:text(o.slot),gender:text(o.gender),number:String(o.drawable!==undefined?o.drawable:o.id),description:text(o.description),weight:num(o.weight),tradable:typeof o.tradable==='boolean'?o.tradable:typeof o.canTrade==='boolean'?o.canTrade:null,price:o.price&&typeof o.price==='object'?{amount:num(o.price.amount),type:text(o.price.type)}:null,"
   +"sources:list(o.sources).filter(x=>x&&x.active!==false).map(x=>text(x.label)).filter(x=>x),textures:list(o.textures).filter(x=>x).map(tex),similar:list(cut('similar')).filter(x=>x&&text(x.key)&&list(x.textures).length).map(x=>({key:x.key,name:text(x.name),texture:tex(x.textures[0])}))});})";
 }
 public static async Task<FletcherItem> Load(FletcherPriceRow row,Func<string,Task<string>> run,Func<string,string,Task<string>> post){
  var ready=Cached(row);if(ready!=null)return ready;string id=Id(row);if(id==null)return null;string number=id.Substring(id.IndexOf('/')+1);bool clothes=row.@ref.kind=="clothes";
  string text=await run(Script("/majestic/"+(clothes?"clothes/":"items/")+Uri.EscapeDataString(number)));if(String.IsNullOrEmpty(text)||text.StartsWith("__HTTP"))return null;
  FletcherItem item;try{item=new JavaScriptSerializer{MaxJsonLength=4000000}.Deserialize<FletcherItem>(text);}catch(Exception){throw new InvalidDataException("Сайт изменил страницу предмета.");}
  if(item==null)return null;if(item.sources==null)item.sources=new List<string>();
  // Ключ одежды: пол, вид, номер модели и последним числом расцветка.
  var part=(row.key??"").Split(':');
  if(clothes&&part.Length==6){
   var known=new Dictionary<string,FletcherPriceRow>();Action<List<FletcherPriceRow>,string,string,FletcherTexture> add=(list,model,reference,texture)=>{
    string key=String.Join(":",part.Take(4))+":"+model+":"+texture.id;if(texture.image==null||String.IsNullOrEmpty(texture.name)||list.Any(r=>r.key==key))return;
    list.Add(new FletcherPriceRow{key=key,category="clothes",name=texture.name,image=texture.image.StartsWith("https://")?texture.image:Files+texture.image,@ref=new FletcherPriceRef{kind="clothes",id=reference},gender=row.gender,clothesType=row.clothesType,servers=new List<FletcherPriceServer>()});};
   foreach(var texture in item.textures??new List<FletcherTexture>())add(item.Colors,part[4],number,texture);
   foreach(var near in item.similar??new List<FletcherSimilar>())if(near.texture!=null&&near.key!=number){if(!String.IsNullOrEmpty(near.name))near.texture.name=near.name;add(item.Near,near.key.Substring(near.key.LastIndexOf(':')+1),near.key,near.texture);}
   // Непроданных вещей в таблице цен нет: для них остаётся строка без продаж.
   var keys=item.Colors.Concat(item.Near).Select(r=>r.key).ToList();if(keys.Count>0)foreach(var found in await FletcherPrices.ByKeys(keys,post))known[found.key]=found;
   foreach(var list in new[]{item.Colors,item.Near})for(int i=0;i<list.Count;i++){FletcherPriceRow found;if(known.TryGetValue(list[i].key,out found))list[i]=found;}
  }
  if(cache.Count>200)cache.Clear();cache[id]=new KeyValuePair<DateTime,FletcherItem>(DateTime.UtcNow.AddMinutes(10),item);return item;
 }
}

public partial class Companion {
 // Та же вещь для другого пола; null в словаре - искали, но в таблице цен её нет.
 readonly Dictionary<string,FletcherPriceRow> priceTwins=new Dictionary<string,FletcherPriceRow>();
 async Task<FletcherPriceRow> FindTwin(FletcherPriceRow row){
  var twin=GenderTwin(row);if(twin!=null||priceTwins.ContainsKey(row.key))return twin;
  var found=await FletcherPrices.Search(FletcherPrices.WithoutNote(row.name),100,PriceFetch);if(priceTwins.Count>300)priceTwins.Clear();twin=TwinIn(found.rows,row);priceTwins[row.key]=twin;return twin;
 }
 async void LoadGenderChoice(FletcherPriceRow row,StackPanel holder){
  if(String.IsNullOrEmpty(row.gender))return;FletcherPriceRow twin;try{twin=await FindTwin(row);}catch(Exception){return;}
  holder.Children.Clear();holder.Children.Add(GenderChoice(row,twin));
 }

 async void LoadPriceDetails(FletcherPriceRow row,StackPanel colors,StackPanel about,StackPanel similar,FletcherPriceRow twin){
  var others=priceMatches.Where(x=>x!=row&&x!=twin&&x.key!=row.key&&(FletcherItems.Id(x)==null||FletcherItems.Id(x)!=FletcherItems.Id(row)&&FletcherItems.Id(x)!=FletcherItems.Id(twin))).ToList();
  ShowSimilar(similar,others);if(FletcherItems.Id(row)==null)return;var item=FletcherItems.Cached(row);
  if(item==null){
   if(row.category=="clothes")colors.Children.Add(Note("Загружаем расцветки…"));
   try{item=await FletcherItems.Load(row,s=>PriceEval(s,false),PriceFetch);}catch(Exception){}
   colors.Children.Clear();if(item==null){if(row.category=="clothes")colors.Children.Add(Note("Расцветки сейчас не загрузились. Остальные данные верные."));return;}
  }
  if(item.Colors.Count>1)ShowColors(colors,item,row);ShowAbout(about,item,row);
  foreach(var near in item.Near)if(others.All(x=>x.key!=near.key&&FletcherItems.Id(x)!=FletcherItems.Id(near)))others.Add(near);ShowSimilar(similar,others.Take(12).ToList());
 }
 // Все расцветки сразу с ценой: нажал на цвет - карточка показывает его цену, график и продажи.
 void ShowColors(StackPanel holder,FletcherItem item,FletcherPriceRow row){
  var heading=Heading("Расцветки · "+item.Colors.Count);heading.Margin=new Thickness(0,2,0,6);holder.Children.Add(heading);bool borrowed=false;var tiles=new WrapPanel{Margin=new Thickness(0,0,-5,8)};holder.Children.Add(tiles);
  foreach(var color in item.Colors){
   var choice=color;bool on=color.key==row.key;var n=MarketNumbers(color,data.PriceServer);bool everywhere=n.soldCount<=0&&!String.IsNullOrEmpty(data.PriceServer);if(everywhere)n=MarketNumbers(color,null);bool sold=n.soldCount>0;if(everywhere&&sold)borrowed=true;
   var picture=new Border{Height=36,Width=54,CornerRadius=new CornerRadius(5)};FillPicture(picture,color,96,2);
   var cell=Stack();cell.Children.Add(picture);cell.Children.Add(new TextBlock{Text=sold?PriceChart.Short(n.averagePrice):"—",FontSize=12,FontWeight=everywhere?FontWeights.Normal:FontWeights.SemiBold,Opacity=everywhere?.7:1,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,2,0,0)});
   cell.Children.Add(new TextBlock{Text=sold?PriceChart.Short(n.soldCount)+" шт":"не продан",FontSize=10,Opacity=.75,HorizontalAlignment=HorizontalAlignment.Center});
   var b=Btn("",()=>{if(choice.key==priceRow.key)return;priceStatus.Text="";ShowPriceRow(choice);});b.Content=cell;b.Width=64;b.Padding=new Thickness(3,3,3,4);b.Margin=new Thickness(0,0,5,5);if(!sold&&!on)b.Opacity=.6;PaintChip(b,on);
   string price=sold?Cash(n.averagePrice)+", продано "+Count(n.soldCount)+(everywhere?" (все серверы)":""):"за 30 дней не продавался";b.ToolTip=color.name+"\n"+price;AutomationProperties.SetName(b,"Расцветка: "+color.name+", "+price);tiles.Children.Add(b);
  }
  if(borrowed){var hint=Note("Бледная цена - по всем серверам: на "+(data.PriceServerName??"твоём сервере")+" этот цвет не продавался.");hint.FontSize=11;holder.Children.Add(hint);}
 }
 void ShowAbout(StackPanel holder,FletcherItem item,FletcherPriceRow row){
  bool clothes=row.category=="clothes";var lines=new List<KeyValuePair<string,string>>();Action<string,string> add=(name,value)=>{if(!String.IsNullOrEmpty(value))lines.Add(new KeyValuePair<string,string>(name,value));};
  add("Откуда",String.Join("\n",item.sources));if(item.price!=null&&item.price.amount>0)add("В магазине",item.price.type=="donate"?item.price.amount.ToString("N0",CultureInfo.GetCultureInfo("ru-RU"))+" (донат)":Cash(item.price.amount));
  if(clothes&&item.weight>0)add("Вес",item.weight.ToString("0.##",CultureInfo.GetCultureInfo("ru-RU"))+" кг");if(item.tradable.HasValue)add("Передача другим",item.tradable.Value?"доступна":"недоступна");add("ID предмета",item.number);
  if(lines.Count==0)return;holder.Children.Add(Heading("О предмете"));if(!clothes&&!String.IsNullOrEmpty(item.description))holder.Children.Add(Note(item.description));
  foreach(var line in lines){
   var grid=new DockPanel{Margin=new Thickness(0,5,0,5)};var label=OneLine(line.Key,12,"Muted");label.VerticalAlignment=VerticalAlignment.Top;label.Margin=new Thickness(0,0,12,0);DockPanel.SetDock(label,Dock.Left);grid.Children.Add(label);
   var value=Text(line.Value,12);value.FontWeight=FontWeights.Normal;value.Margin=new Thickness(0);value.TextAlignment=TextAlignment.Right;grid.Children.Add(value);
   if(line.Key=="ID предмета"){string number=line.Value;var copy=LinkBtn(grid,()=>{try{Clipboard.SetText(number);value.Text=number+" · скопирован";}catch(Exception){value.Text=number;}},"Скопировать ID "+number);copy.ToolTip="Нажми, чтобы скопировать";holder.Children.Add(ListRow(copy,27));}else holder.Children.Add(ListRow(grid,27));
  }
  holder.Margin=new Thickness(0,0,0,14);
 }
 void ShowSimilar(StackPanel holder,List<FletcherPriceRow> rows){
  holder.Children.Clear();if(rows.Count==0)return;var heading=Heading("Похожие");heading.Margin=new Thickness(0,14,0,6);holder.Children.Add(heading);
  foreach(var other in rows){
   var item=other;var line=new DockPanel{Margin=new Thickness(0,4,0,4)};var local=ChosenServer(item);if(local!=null&&local.soldCount<=0)local=null;var price=Digits(local!=null?Cash(local.averagePrice):item.soldCount>0?Cash(item.averagePrice):"—",12,"Muted");price.Margin=new Thickness(8,0,0,0);if(local==null&&item.soldCount>0&&!String.IsNullOrEmpty(data.PriceServer))price.ToolTip="По всем серверам";DockPanel.SetDock(price,Dock.Right);line.Children.Add(price);
   var title=Text(item.name+(item.gender=="female"?" · жен.":item.gender=="male"?" · муж.":""),12);title.FontWeight=FontWeights.Normal;title.Margin=new Thickness(0);line.Children.Add(title);var link=ListRow(LinkBtn(line,()=>{priceStatus.Text="";ShowPriceRow(item);},item.name),29);link.ToolTip=item.name;holder.Children.Add(link);
  }
 }
}