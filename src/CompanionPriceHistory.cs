using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// История цены предмета с Fletcher Wiki: раз в сутки сайт записывает среднюю цену и число
// продаж за последние 30 дней, по всем серверам и по каждому отдельно. Отдельных сделок
// (кто и почём купил) сайт не отдаёт.

public class FletcherPriceRef {public string kind{get;set;}public object id{get;set;}}
public class FletcherHistoryPoint {
 public string date{get;set;}public double avg{get;set;}public double sold{get;set;}public double total{get;set;}
 DateTime? day;
 public DateTime Day(){if(day==null){DateTime value;day=DateTime.TryParse(date,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out value)?value.ToLocalTime():DateTime.MinValue;}return day.Value;}
}
public class FletcherHistoryServer {public string serverId{get;set;}public string serverName{get;set;}public List<FletcherHistoryPoint> history{get;set;}}
public class FletcherHistory {public string status{get;set;}public string updatedAt{get;set;}public List<FletcherHistoryPoint> history{get;set;}public List<FletcherHistoryServer> servers{get;set;}}

public static class FletcherTrends {
 static readonly Dictionary<string,KeyValuePair<DateTime,FletcherHistory>> cache=new Dictionary<string,KeyValuePair<DateTime,FletcherHistory>>();
 // Адрес тот же, что у вкладки «Статистика стоимости» на странице предмета.
 // У одежды к номеру модели добавляется номер расцветки - последнее число ключа.
 public static string Path(FletcherPriceRow row){
  if(row==null||row.@ref==null||row.@ref.id==null||String.IsNullOrEmpty(row.@ref.kind))return null;
  string id=Convert.ToString(row.@ref.id,CultureInfo.InvariantCulture);
  if(row.@ref.kind=="clothes"){int at=(row.key??"").LastIndexOf(':');if(at<0)return null;id+=row.key.Substring(at);}
  return "/api/marketplace/stats?project=majestic&kind="+Uri.EscapeDataString(row.@ref.kind)+"&ref="+Uri.EscapeDataString(id);
 }
 public static async Task<FletcherHistory> Load(FletcherPriceRow row,Func<string,Task<string>> fetchJson){
  string path=Path(row);if(path==null)return null;KeyValuePair<DateTime,FletcherHistory> hit;
  if(cache.TryGetValue(path,out hit)&&hit.Key>DateTime.UtcNow)return hit.Value;
  string text=await fetchJson(path);if(text==null||text.Length>4000000)throw new InvalidDataException("Сайт прислал неожиданный ответ.");
  FletcherHistory result;try{result=new JavaScriptSerializer{MaxJsonLength=4000000}.Deserialize<FletcherHistory>(text);}catch(Exception){throw new InvalidDataException("Сайт изменил формат истории цен.");}
  if(result!=null&&result.status!="ok")result=null;
  if(result!=null){result.history=Clean(result.history);result.servers=(result.servers??new List<FletcherHistoryServer>()).Where(s=>s!=null).ToList();foreach(var server in result.servers)server.history=Clean(server.history);}
  if(cache.Count>200)cache.Clear();cache[path]=new KeyValuePair<DateTime,FletcherHistory>(DateTime.UtcNow.AddMinutes(10),result);return result;
 }
 static List<FletcherHistoryPoint> Clean(List<FletcherHistoryPoint> list){return (list??new List<FletcherHistoryPoint>()).Where(p=>p!=null&&p.Day()!=DateTime.MinValue).OrderBy(p=>p.Day()).ToList();}
 public static bool Traded(FletcherHistoryPoint p){return p.avg>0&&p.sold>0;}
 // Последняя запись и запись за нужное число дней до неё; null, если сравнивать не с чем.
 public static FletcherHistoryPoint Before(List<FletcherHistoryPoint> list,int days){
  if(list==null||list.Count<2||!Traded(list[list.Count-1]))return null;var target=list[list.Count-1].Day().AddDays(-days);
  var near=list.Take(list.Count-1).Where(Traded).OrderBy(p=>Math.Abs((p.Day()-target).TotalHours)).FirstOrDefault();
  return near!=null&&Math.Abs((near.Day()-target).TotalDays)<=1.6?near:null;
 }
 public static string Change(double now,double before){
  if(before<=0)return "—";double percent=(now/before-1)*100;if(Math.Abs(percent)<.5)return "ровно";
  if(percent>=1000)return "▲ больше 1000 %";return (percent>0?"▲ ":"▼ ")+Math.Abs(percent).ToString(Math.Abs(percent)<10?"0.#":"0",CultureInfo.GetCultureInfo("ru-RU"))+" %";
 }
}

// Линия средней цены по дням. Наводишь мышь - дата, цена и продажи.
public sealed class PriceChart : FrameworkElement {
 public static readonly DependencyProperty LineBrushProperty=Paint("LineBrush"),TextBrushProperty=Paint("TextBrush"),MutedBrushProperty=Paint("MutedBrush"),GridBrushProperty=Paint("GridBrush"),TipBrushProperty=Paint("TipBrush");
 static DependencyProperty Paint(string name){return DependencyProperty.Register(name,typeof(Brush),typeof(PriceChart),new FrameworkPropertyMetadata(Brushes.Gray,FrameworkPropertyMetadataOptions.AffectsRender));}
 Brush Get(DependencyProperty p){return (Brush)GetValue(p);}
 readonly List<FletcherHistoryPoint> points;readonly Func<double,string> cash;int hover=-1;
 const double Left=52,Right=10,Top=10,Bottom=22;
 static readonly CultureInfo Ru=CultureInfo.GetCultureInfo("ru-RU");
 public PriceChart(List<FletcherHistoryPoint> data,Func<double,string> money){
  points=data;cash=money;Height=130;SnapsToDevicePixels=true;
  SetResourceReference(LineBrushProperty,"Accent");SetResourceReference(TextBrushProperty,"Text");SetResourceReference(MutedBrushProperty,"Muted");SetResourceReference(GridBrushProperty,"Line");SetResourceReference(TipBrushProperty,"DockBg");
 }
 protected override Size MeasureOverride(Size available){return new Size(Double.IsInfinity(available.Width)?320:available.Width,130);}
 double X(FletcherHistoryPoint p){double all=(points[points.Count-1].Day()-points[0].Day()).TotalHours,width=ActualWidth-Left-Right;return all<=0?Left+width/2:Left+width*(p.Day()-points[0].Day()).TotalHours/all;}
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);double x=e.GetPosition(this).X;int best=-1;double near=Double.MaxValue;for(int i=0;i<points.Count;i++){if(!FletcherTrends.Traded(points[i]))continue;double d=Math.Abs(X(points[i])-x);if(d<near){near=d;best=i;}}SetHover(best);}
 protected override void OnMouseLeave(MouseEventArgs e){base.OnMouseLeave(e);SetHover(-1);}
 public void SetHover(int index){if(index!=hover){hover=index;InvalidateVisual();}}
 static FormattedText Label(string text,double size,Brush brush,bool bold){return new FormattedText(text,Ru,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,brush);}
 public static string Short(double n){if(n>=999.5e6)return (n/1e9).ToString("0.##",Ru)+" млрд";if(n>=999500)return (n/1e6).ToString("0.##",Ru)+" млн";if(n>=10000)return (n/1000).ToString("0.#",Ru)+" тыс";return n.ToString(n<10?"0.##":"N0",Ru);}
 static double Nice(double raw){double power=Math.Pow(10,Math.Floor(Math.Log10(raw))),part=raw/power;return (part<=1?1:part<=2?2:part<=2.5?2.5:part<=5?5:10)*power;}
 protected override void OnRender(DrawingContext g){
  if(ActualWidth<Left+Right+20)return;g.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,ActualWidth,ActualHeight));
  var good=points.Where(FletcherTrends.Traded).ToList();if(good.Count==0)return;
  // Шкала показывает не меньше пятой части цены: колебание на 1 % не должно выглядеть обвалом.
  double low=good.Min(p=>p.avg),high=good.Max(p=>p.avg),middle=(low+high)/2,span=Math.Max(high-low,middle*.2),from=Math.Max(0,middle-span*.6),to=middle+span*.6;
  double step=Nice((to-from)/3);from=Math.Floor(from/step)*step;to=Math.Ceiling(to/step)*step;
  double bottom=ActualHeight-Bottom,height=bottom-Top;Func<double,double> y=v=>bottom-height*(v-from)/(to-from);
  var grid=new Pen(Get(GridBrushProperty),1);var muted=Get(MutedBrushProperty);
  for(double v=from;v<=to+step*.01;v+=step){double at=Math.Round(y(v))+.5;g.PushOpacity(.45);g.DrawLine(grid,new Point(Left,at),new Point(ActualWidth-Right,at));g.Pop();var label=Label(Short(v),10,muted,false);g.DrawText(label,new Point(Left-6-label.Width,at-label.Height/2));}
  int ticks=points.Count<2?1:Math.Min(4,points.Count);
  for(int i=0;i<ticks;i++){var p=points[ticks==1?0:(int)Math.Round((points.Count-1)*(double)i/(ticks-1))];var label=Label(p.Day().ToString("dd.MM"),10,muted,false);double at=Math.Max(Left-10,Math.Min(ActualWidth-label.Width,X(p)-label.Width/2));g.DrawText(label,new Point(at,bottom+5));}
  var stroke=Get(LineBrushProperty);var pen=new Pen(stroke,2){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
  var line=new StreamGeometry();using(var draw=line.Open()){bool open=false;foreach(var p in points){if(!FletcherTrends.Traded(p)){open=false;continue;}var at=new Point(X(p),y(p.avg));if(open)draw.LineTo(at,true,true);else{draw.BeginFigure(at,false,false);open=true;}}}line.Freeze();g.DrawGeometry(null,pen,line);
  var last=good[good.Count-1];g.DrawEllipse(stroke,null,new Point(X(last),y(last.avg)),4,4);
  if(hover<0||hover>=points.Count)return;
  var chosen=points[hover];var spot=new Point(X(chosen),y(chosen.avg));g.DrawLine(new Pen(muted,1),new Point(spot.X,Top),new Point(spot.X,bottom));g.DrawEllipse(stroke,new Pen(Get(TipBrushProperty),2),spot,5,5);
  var first=Label(cash(chosen.avg),13,Get(TextBrushProperty),true);var second=Label(chosen.Day().ToString("d MMMM",Ru)+" · продано "+chosen.sold.ToString("N0",Ru),10.5,muted,false);
  double w=Math.Max(first.Width,second.Width)+18,h=first.Height+second.Height+12,left=spot.X+12;if(left+w>ActualWidth)left=spot.X-12-w;left=Math.Max(0,Math.Min(ActualWidth-w,left));double top=spot.Y>Top+height/2?Top:bottom-h-2;
  g.DrawRoundedRectangle(Get(TipBrushProperty),grid,new Rect(left,top,w,h),7,7);g.DrawText(first,new Point(left+9,top+5));g.DrawText(second,new Point(left+9,top+6+first.Height));
 }
}

public partial class Companion {
 // Простой вывод: где сегодняшняя цена между самой низкой и самой высокой за месяц.
 string PriceAdvice(List<FletcherHistoryPoint> traded,FletcherHistoryPoint last){
  double low=traded.Min(p=>p.avg),high=traded.Max(p=>p.avg);
  if(last.sold<10)return "Продаж мало, поэтому график может прыгать из-за одной сделки.";
  if(traded.Count<7)return "Предмет появился в продаже недавно, истории пока мало.";
  if(high-low<last.avg*.1)return "Цена держится ровно: за месяц почти не менялась.";
  string range=" За месяц средняя была от "+Cash(low)+" до "+Cash(high)+".";double place=(last.avg-low)/(high-low);
  return (place<=.25?"Сейчас дешевле обычного - лучше покупать, чем продавать.":place>=.75?"Сейчас дороже обычного - лучше продавать, чем покупать.":"Сейчас цена обычная для этого месяца.")+range;
 }
 Grid PriceDays(List<FletcherHistoryPoint> points){
  var grid=new Grid{Margin=new Thickness(0,10,0,0)};grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
  Action<string,string,string,string,int> add=(a,b,c,color,size)=>{grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});int column=0;foreach(var value in new[]{a,b,c}){var cell=Text(value,size,color);cell.Margin=new Thickness(0,0,0,4);if(column>0)cell.TextAlignment=TextAlignment.Right;Grid.SetRow(cell,grid.RowDefinitions.Count-1);Grid.SetColumn(cell,column++);grid.Children.Add(cell);}};
  add("День","Средняя","Продано за 30 дней","Muted",11);
  foreach(var p in Enumerable.Reverse(points)){bool sold=FletcherTrends.Traded(p);add(p.Day().ToString("dd.MM"),sold?Cash(p.avg):"—",sold?Count(p.sold):"нет продаж","Text",12);}
  return grid;
 }
}
