using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

// Вид раздела «Цены» и маленького окна цены: одни и те же детали, в узком окне колонки встают друг под другом.
public partial class Companion {
 sealed class PricePanelParts{public TextBox Query;public TextBlock Status;public StackPanel Body,Search;public Button Server;public FletcherPriceRow Row;public List<FletcherPriceRow> Matches;public Action Again;}
 PricePanelParts pricePageParts,priceWindowParts;ScrollViewer workspacePrices;bool priceHidMain,priceDaysOpen;
 bool PricePageVisible {get{return workspaceInstalled&&workspaceMode=="prices"&&!designing&&!compact&&IsVisible;}}
 void UsePriceParts(PricePanelParts parts){priceQuery=parts==null?null:parts.Query;priceStatus=parts==null?null:parts.Status;priceBody=parts==null?null:parts.Body;}
 // Поиск в маленьком окне: название, сервер и пол одежды.
 PricePanelParts BuildPriceParts(){
  var parts=new PricePanelParts();parts.Search=Stack();var line=new DockPanel{Margin=new Thickness(0,0,0,8)};parts.Search.Children.Add(line);
  Action search=()=>{UsePriceParts(parts);RunPriceSearch(parts.Query.Text);};var find=Btn("Найти",search,true);find.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(find,Dock.Right);line.Children.Add(find);
  line.Children.Add(SearchField("Название предмета",out parts.Query));parts.Query.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;search();}};
  var second=new WrapPanel{Margin=new Thickness(0,0,0,2)};parts.Server=DropButton(()=>ChoosePriceServer(parts));parts.Server.ToolTip="Выбери свой сервер один раз: Companion запомнит его для всех поисков";ShowServerLabel(parts);second.Children.Add(parts.Server);second.Children.Add(GenderSwitch(parts));parts.Search.Children.Add(second);
  parts.Status=Text("",12,"Muted");parts.Status.Margin=new Thickness(0,0,0,8);parts.Status.Style=HideWhenEmpty();parts.Search.Children.Add(parts.Status);parts.Body=Stack();return parts;
 }
 void ShowServerLabel(PricePanelParts parts){SetDrop(parts.Server,String.IsNullOrEmpty(data.PriceServer)?"Все серверы":data.PriceServerName??data.PriceServer,"Мой сервер");}
 void ChoosePriceServer(PricePanelParts parts,Button from=null){
  var row=parts.Body.Children.Count>0?parts.Row:null;var servers=priceServerNames.Select((name,i)=>new FletcherPriceServer{serverId="RU"+(i+1),serverName=name}).ToDictionary(x=>x.serverId);
  if(row!=null)foreach(var server in row.servers)if(!String.IsNullOrEmpty(server.serverId)&&!String.IsNullOrEmpty(server.serverName))servers[server.serverId]=server;
  var menu=CreateMiniMenu();menu.MaxHeight=420;AddMiniMenu(menu,"Все серверы",()=>SetPriceServer(parts,null,null));
  foreach(var server in servers.Values.OrderBy(x=>ServerOrder(x.serverId))){var item=server;AddMiniMenu(menu,(item.serverId==data.PriceServer?"✓ ":"")+item.serverName+(item.soldCount>0?"  ·  "+Count(item.soldCount):""),()=>SetPriceServer(parts,item.serverId,item.serverName));}
  menu.PlacementTarget=from??parts.Server;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
 }
 void SetPriceServer(PricePanelParts parts,string id,string name){
  data.PriceServer=id;data.PriceServerName=name;Save();foreach(var panel in new[]{pricePageParts,priceWindowParts,parts})if(panel!=null)ShowServerLabel(panel);
  if(parts.Row==null&&parts.Again!=null&&parts.Body.Children.Count>0){UsePriceParts(parts);priceMatches=parts.Matches??priceMatches;parts.Again();}
  if(parts.Row!=null&&parts.Body.Children.Count>0){UsePriceParts(parts);priceMatches=parts.Matches??priceMatches;ShowPriceRow(parts.Row);}
  MarketChanged();
 }
 void ShowPriceWindow(Rect? pixelArea,string initial){
  if(priceWindow==null){
   var window=new Window{Title="Companion · Цена на маркетплейсе",Width=380,Height=620,MinWidth=300,MinHeight=280,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=true,ShowInTaskbar=false,ResizeMode=ResizeMode.CanResize,Resources=Resources,FontFamily=FontFamily,FontSize=13};
   var layout=new Grid{Margin=new Thickness(14,10,10,12)};for(int i=0;i<3;i++)layout.RowDefinitions.Add(new RowDefinition{Height=i==2?new GridLength(1,GridUnitType.Star):GridLength.Auto});
   var header=new DockPanel{Margin=new Thickness(0,0,0,8)};var close=IconBtn("close",()=>{if(priceWindow!=null)priceWindow.Close();},"Закрыть (Esc)");DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);header.Children.Add(Bold("Цена",14));layout.Children.Add(header);
   var parts=BuildPriceParts();parts.Search.Margin=new Thickness(0,0,4,0);Grid.SetRow(parts.Search,1);layout.Children.Add(parts.Search);
   var scroll=PageScroll(parts.Body);Grid.SetRow(scroll,2);layout.Children.Add(scroll);
   var border=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),Child=layout};Resource(border,Border.BackgroundProperty,"DockBg");Resource(border,Border.BorderBrushProperty,"FrameLine");window.Content=border;
   window.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;window.Close();}};window.PreviewMouseWheel+=ScrollMainWheel;
   window.Closed+=(s,e)=>{priceWindow=null;priceInputGate=null;foreach(var b in parts.Search.Children.OfType<WrapPanel>().SelectMany(x=>x.Children.OfType<StackPanel>()).SelectMany(x=>x.Children.OfType<Button>()).ToList())genderButtons.Remove(b);priceWindowParts=null;priceRequest++;UsePriceParts(PricePageVisible?pricePageParts:null);if(priceHidMain){priceHidMain=false;Reveal();}else ReturnToGame();};
   CompanionWindowDrag.Attach(window,()=>false);priceWindow=window;CompanionResize.Attach(window);priceWindowParts=parts;priceInputGate=new CompanionInputGate(window);
  }
  UsePriceParts(priceWindowParts);
  PlacePriceWindow(pixelArea);if(initial!=null){priceQuery.Text=initial;priceStatus.Text="Впиши название и нажми Enter. В игре быстрее: "+PriceBinding+".";priceBody.Children.Clear();}
  priceWindow.Show();priceWindow.Activate();if(initial!=null)priceQuery.Focus();
 }
 // ---- Результат ----
 TextBlock Fact(Grid grid,string label,string value){grid.ColumnDefinitions.Add(new ColumnDefinition());var cell=Stack();var name=OneLine(label,11,"Muted");cell.Children.Add(name);var number=Digits(value,13);number.HorizontalAlignment=HorizontalAlignment.Left;cell.Children.Add(number);Grid.SetColumn(cell,grid.ColumnDefinitions.Count-1);grid.Children.Add(cell);return number;}
 void ShowPriceRow(FletcherPriceRow row){
  if(priceBody==null)return;priceRow=row;priceBody.Children.Clear();foreach(var panel in new[]{pricePageParts,priceWindowParts})if(panel!=null&&panel.Body==priceBody){panel.Row=row;panel.Matches=priceMatches;panel.Again=null;}
  var left=Stack();var right=Stack();
  var head=new DockPanel{Margin=new Thickness(0,0,0,10)};var picture=new Border{Width=84,Height=84,CornerRadius=new CornerRadius(8),Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Top};Resource(picture,Border.BackgroundProperty,"Field");LoadPriceImage(picture,row);head.Children.Add(picture);var star=StarButton(row);star.VerticalAlignment=VerticalAlignment.Top;DockPanel.SetDock(star,Dock.Right);head.Children.Add(star);
  var names=Stack();names.VerticalAlignment=VerticalAlignment.Center;var name=Bold(row.name,15);names.Children.Add(name);var kind=Text(KindText(row),12,"Muted");kind.Margin=new Thickness(0,2,0,0);names.Children.Add(kind);head.Children.Add(names);left.Children.Add(head);var same=Stack();left.Children.Add(same);var choice=Stack();left.Children.Add(choice);LoadNamesakes(row,choice,same);var colors=Stack();var about=Stack();right.Children.Add(about);
  // Выбран сервер - цена только его. Чужую цену на её место не ставим: по ней покупают и теряют деньги.
  bool own=PickedServer;string place=ServerTitle;var n=MarketNumbers(row,data.PriceServer);double sold=n.soldCount,average=n.averagePrice,min=n.minPrice,max=n.maxPrice,listed=n.totalCount;
  var panelParts=new[]{pricePageParts,priceWindowParts}.FirstOrDefault(p=>p!=null&&p.Body==priceBody);Button where=null;where=DropButton(()=>{if(panelParts!=null)ChoosePriceServer(panelParts,where);});SetDrop(where,own?place:"Все серверы вместе","Цена на сервере");where.ToolTip="Чья это цена. Нажми, чтобы сменить сервер";where.HorizontalAlignment=HorizontalAlignment.Left;where.Margin=new Thickness(0,0,0,4);left.Children.Add(where);
  var big=Digits(sold>0?Cash(average):row.Failed?"Цена не загрузилась":"Нет продаж",row.Failed?20:26);big.HorizontalAlignment=HorizontalAlignment.Left;left.Children.Add(big);
  var label=Text(sold>0?(own?"средняя цена на "+place+" за 30 дней":"средняя цена по всем серверам за 30 дней"):row.Failed?"Сайт не ответил. Нажми «Найти» или открой предмет ещё раз.":own?"На "+place+" за 30 дней не продавали, цена там неизвестна.":"За 30 дней не продавали ни на одном сервере.",12,sold>0?"Muted":"Accent");label.Margin=new Thickness(0,0,0,sold>0?10:4);left.Children.Add(label);
  string warning=sold>0&&!own?"На твоём сервере цена может быть совсем другой. Выбери свой сервер кнопкой над ценой.":sold>0&&sold<5?"Продано всего "+Count(sold)+": эта средняя может сильно отличаться от обычной цены.":null;if(warning!=null){var alert=Text(warning,12,"Accent");alert.Margin=new Thickness(0,0,0,10);left.Children.Add(alert);}
  if(own&&sold<=0&&row.soldCount>0){var others=Note("По всем серверам средняя "+Cash(row.averagePrice)+", продано "+Count(row.soldCount)+". Это не цена на "+place+".");others.Margin=new Thickness(0,0,0,10);left.Children.Add(others);}
  var facts=new Grid{Margin=new Thickness(0,0,0,12)};Fact(facts,"Продано",Count(sold));var week=Fact(facts,"За неделю","…");var month=Fact(facts,"За месяц","…");if(own&&sold>0)Fact(facts,"Все серверы",Cash(row.averagePrice)).ToolTip="Средняя по всем серверам вместе, продано "+Count(row.soldCount);left.Children.Add(facts);
  left.Children.Add(colors);var holder=Stack();left.Children.Add(holder);
  string small="Цены сделок: от "+Cash(min)+" до "+Cash(max)+(listed>0?". Всего предметов: "+Count(listed):"")+".";if(sold>=5&&max>average*4)small+=" Крайние цены часто случайны, смотри на среднюю.";if(sold>0){var edge=Note(small);edge.FontSize=11;left.Children.Add(edge);}

  var weekCells=new Dictionary<string,TextBlock>();var list=row.servers.Where(x=>x.soldCount>0).OrderByDescending(x=>x.soldCount).ToList();
  if(list.Count>0){
   var heading=Heading("По серверам");right.Children.Add(heading);var changes=new List<TextBlock>();
   if(own&&sold<=0){var empty=new DockPanel();var none=OneLine("нет продаж",12,"Accent");DockPanel.SetDock(none,Dock.Right);empty.Children.Add(none);empty.Children.Add(OneLine(place,12,"Accent"));right.Children.Add(ListRow(empty,27));}
   foreach(var server in list){
    bool mine=server.serverId==data.PriceServer;var line=new Grid();foreach(var width in new[]{new GridLength(1,GridUnitType.Star),new GridLength(54),new GridLength(86),GridLength.Auto})line.ColumnDefinitions.Add(new ColumnDefinition{Width=width});
    var cells=new[]{OneLine(server.serverName,12,mine?"Accent":"Text"),Digits(server.soldCount>=100000?PriceChart.Short(server.soldCount):server.soldCount.ToString("N0",CultureInfo.GetCultureInfo("ru-RU")),12,"Muted"),Digits(Cash(server.averagePrice),12,mine?"Accent":"Text"),Digits("",11,"Muted")};cells[1].FontWeight=cells[3].FontWeight=FontWeights.Normal;cells[1].ToolTip="Продано за 30 дней: "+Count(server.soldCount);cells[3].Width=62;cells[3].Visibility=Visibility.Collapsed;
    for(int c=0;c<4;c++){if(c>0)cells[c].TextAlignment=TextAlignment.Right;Grid.SetColumn(cells[c],c);line.Children.Add(cells[c]);}cells[3].Tag=line;line.Background=Brushes.Transparent;changes.Add(cells[3]);if(server.serverId!=null)weekCells[server.serverId]=cells[3];right.Children.Add(ListRow(line,27));
   }
   right.SizeChanged+=(s,e)=>{foreach(var cell in changes)cell.Visibility=right.ActualWidth>=340?Visibility.Visible:Visibility.Collapsed;};
  }
  LoadPriceHistory(row,holder,weekCells,week,month);
  var similar=Stack();right.Children.Add(similar);LoadPriceDetails(row,colors,about,similar,GenderTwin(row));
  priceBody.Children.Add(TwoColumns(left,right,520,new GridLength(1.25,GridUnitType.Star),new GridLength(1,GridUnitType.Star),24));
 }

 // График по дням, изменения за неделю и месяц, подсказка. Приходит чуть позже основной цены.
 async void LoadPriceHistory(FletcherPriceRow row,StackPanel holder,Dictionary<string,TextBlock> weekCells,TextBlock weekFact,TextBlock monthFact){
  Action none=()=>weekFact.Text=monthFact.Text="—";if(FletcherTrends.Path(row)==null){none();return;}
  var wait=Note("Загружаем график…");holder.Children.Add(wait);FletcherHistory history;
  try{history=await FletcherTrends.Load(row,PriceFetch);}catch(Exception){none();wait.Text="График сейчас не загрузился. Остальные данные верные; нажми «Найти» ещё раз, чтобы повторить.";return;}
  holder.Children.Clear();if(history==null){none();return;}
  foreach(var server in history.servers){TextBlock cell;if(server.serverId==null||!weekCells.TryGetValue(server.serverId,out cell))continue;var before=FletcherTrends.Before(server.history,7);if(before==null)continue;string change=FletcherTrends.Change(server.history[server.history.Count-1].avg,before.avg);cell.Text=change.Replace("ровно","=");((FrameworkElement)cell.Tag).ToolTip="За неделю: "+change;}
  // Тот же сервер, что и у большой цифры сверху.
  var mine=PickedServer?history.servers.FirstOrDefault(s=>s.serverId==data.PriceServer&&s.history.Any(FletcherTrends.Traded)):null;bool foreign=PickedServer&&mine==null;
  var points=mine!=null?mine.history:history.history;var traded=points.Where(FletcherTrends.Traded).ToList();if(traded.Count==0){none();return;}
  var last=points[points.Count-1];var week=FletcherTrends.Before(points,7);var first=traded[0];double days=(last.Day()-first.Day()).TotalDays;bool sells=FletcherTrends.Traded(last);
  var caption0=OneLine(foreign?"График по всем серверам, не по "+ServerTitle:mine!=null?"График: "+ServerTitle:"График по всем серверам",11,foreign?"Accent":"Muted");caption0.Margin=new Thickness(0,0,0,4);holder.Children.Add(caption0);
  if(foreign){none();holder.Children.Add(new PriceChart(points,Cash){Margin=new Thickness(0,0,0,8)});return;}
  Change(weekFact,sells&&week!=null?FletcherTrends.Change(last.avg,week.avg):"—");Change(monthFact,sells&&days>=1?FletcherTrends.Change(last.avg,first.avg):"—");
  if(days<25&&days>=1)monthFact.ToolTip="История есть только за "+Math.Round(days)+" дн.";if(sells&&week!=null)weekFact.ToolTip="Продажи за неделю: "+FletcherTrends.Change(last.sold,week.sold);
  holder.Children.Add(new PriceChart(points,Cash){Margin=new Thickness(0,0,0,8)});
  string remark=sells?PriceCaution(last):"За последние 30 дней продаж нет. Последняя средняя цена: "+Cash(traded[traded.Count-1].avg)+" ("+traded[traded.Count-1].Day().ToString("dd.MM")+").";if(remark!=null){var advice=Text(remark,12);advice.FontWeight=FontWeights.Normal;holder.Children.Add(advice);}
  // То же самое цифрами.
  var table=PriceDays(points);table.Visibility=priceDaysOpen?Visibility.Visible:Visibility.Collapsed;var caption=OneLine(priceDaysOpen?"Скрыть цифры по дням":"Цифры по дням",12,"Accent");
  var toggle=LinkBtn(caption,()=>{priceDaysOpen=!priceDaysOpen;table.Visibility=priceDaysOpen?Visibility.Visible:Visibility.Collapsed;caption.Text=priceDaysOpen?"Скрыть цифры по дням":"Цифры по дням";},"Цифры по дням");toggle.HorizontalAlignment=HorizontalAlignment.Left;toggle.Margin=new Thickness(0,0,0,8);holder.Children.Add(toggle);holder.Children.Add(table);
 }
 void Change(TextBlock target,string text){target.Text=text;Resource(target,TextBlock.ForegroundProperty,text.StartsWith("▲")?"Positive":text.StartsWith("▼")?"Negative":"Text");}
}
