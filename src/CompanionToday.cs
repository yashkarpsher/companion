using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Главная страница «Сегодня»: одна строка для всего, ближайшие таймеры, дела, деньги и заметки.
public partial class Companion {
 ScrollViewer todayPage;Grid todayColumns;StackPanel todayLeft,todayRight,todayResults;TextBox todaySearch;TextBlock todayHint,todayMoney;string todaySignature;
 readonly Dictionary<string,TextBlock> todayClocks=new Dictionary<string,TextBlock>();readonly Dictionary<string,ProgressBar> todayBars=new Dictionary<string,ProgressBar>();readonly Dictionary<string,Button> todayToggles=new Dictionary<string,Button>();

 void BuildTodayPage(){
  var page=Stack();var top=new DockPanel{Margin=new Thickness(0,0,0,14)};
  var snap=IconTextBtn("snip","Цена с экрана",()=>Safe(StartPriceCheckFromMain),true);snap.Margin=new Thickness(9,0,0,0);snap.ToolTip="Обвести название предмета на экране";DockPanel.SetDock(snap,Dock.Right);top.Children.Add(snap);
  top.Children.Add(SearchField("Цена предмета, таймер, заметка…",out todaySearch));page.Children.Add(top);
  todaySearch.TextChanged+=(s,e)=>RenderTodaySearch();todaySearch.KeyDown+=(s,e)=>{if(e.Key==Key.Enter&&todaySearch.Text.Trim().Length>0){e.Handled=true;SearchPriceFor(todaySearch.Text.Trim());}else if(e.Key==Key.Escape&&todaySearch.Text.Length>0){e.Handled=true;todaySearch.Text="";}};
  todayResults=Stack();todayResults.Visibility=Visibility.Collapsed;page.Children.Add(todayResults);
  todayLeft=Stack();todayRight=Stack();todayColumns=TwoColumns(todayLeft,todayRight,500,new GridLength(1,GridUnitType.Star),new GridLength(1,GridUnitType.Star),26);page.Children.Add(todayColumns);
  todayHint=Text("",11,"Muted");todayHint.Margin=new Thickness(0,18,0,0);page.Children.Add(todayHint);
  todayPage=PageScroll(page);workspacePages.Children.Add(todayPage);
 }

 // ---- Строка «всё в одном» ----
 void SearchPriceFor(string text){todaySearch.Text="";ShowWorkspacePrices();pricePageParts.Query.Text=text;RunPriceSearch(text);}
 void RenderTodaySearch(){
  string text=todaySearch.Text.Trim();bool active=text.Length>0;todayResults.Visibility=active?Visibility.Visible:Visibility.Collapsed;todayColumns.Visibility=active?Visibility.Collapsed:Visibility.Visible;todayResults.Children.Clear();if(!active)return;
  todayResults.Children.Add(TodayResult("price","Цена «"+text+"»","Enter",()=>SearchPriceFor(text)));
  Func<string,bool> has=s=>(s??"").IndexOf(text,StringComparison.CurrentCultureIgnoreCase)>=0;
  foreach(var timer in data.Timers.Where(t=>has(t.Title)).Take(4))todayResults.Children.Add(TodayResult("clock",timer.Title,Left(timer)<=0?"готово":Clock(Left(timer)),()=>{todaySearch.Text="";OpenSectionDialog(0);}));
  foreach(var task in data.Tasks.Where(t=>has(t.Title)).Take(4))todayResults.Children.Add(TodayResult("check",task.Title,task.Done?"выполнено":"дело",()=>{todaySearch.Text="";OpenSectionDialog(1);}));
  foreach(var note in data.Notes.Where(n=>has(n.Title)||has(n.Body)).OrderByDescending(n=>n.Updated).Take(4)){var item=note;todayResults.Children.Add(TodayResult("notes",note.Title,"заметка",()=>{todaySearch.Text="";EditNote(item);}));}
  todayResults.Children.Add(TodayResult("plus","Новый таймер «"+text+"»","",()=>{todaySearch.Text="";OpenSectionDialog(0);timerInput.Text=text.Length>120?text.Substring(0,120):text;minutes.Focus();}));
  todayResults.Children.Add(TodayResult("plus","Новое дело «"+text+"»","",()=>{todaySearch.Text="";taskInput.Text=text.Length>120?text.Substring(0,120):text;AddTask();Say("Дело добавлено.");}));
  todayResults.Children.Add(TodayResult("plus","Новая заметка «"+text+"»","",()=>{todaySearch.Text="";OpenSectionDialog(2);NewNote();noteTitle.Text=text.Length>120?text.Substring(0,120):text;noteBody.Focus();}));
 }
 UIElement TodayResult(string icon,string title,string side,Action action){
  var line=new DockPanel{Background=Brushes.Transparent};var glyph=Glyph(icon,17,"Muted");glyph.Margin=new Thickness(2,0,10,0);line.Children.Add(glyph);var extra=Text(side,12,"Muted");extra.Margin=new Thickness(10,0,0,0);extra.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(extra,Dock.Right);line.Children.Add(extra);line.Children.Add(OneLine(title));
  return ListRow(LinkBtn(line,action,title));
 }

 // ---- Сводка. Перестраивается, только когда что-то изменилось; часы идут отдельно ----
 string TodayState(){
  return String.Join("|",data.Timers.Select(t=>t.Id+t.Title+(t.End==0)+(Left(t)<=0)))+"/"+String.Join("|",data.Tasks.Select(t=>t.Id+t.Title+t.Done))+"/"+String.Join("|",data.Notes.OrderByDescending(n=>n.Updated).Take(3).Select(n=>n.Id+n.Title))+data.Notes.Count+"/"+TodayNet()+"/"+String.Join("|",(data.Goals??new List<SavingsGoal>()).Take(3).Select(g=>g.Id+g.Title+g.Current+":"+g.Target))+DateTime.Today;
 }
 double TodayNet(){return data.Entries.Where(t=>t.Date.Date==DateTime.Today).Sum(t=>t.Income?t.Amount:-t.Amount);}
 void TickToday(){
  if(todayPage==null)return;pageClock.Text=DateTime.Now.ToString("HH:mm");if(!IsVisible&&todaySignature!=null||todayPage.Visibility!=Visibility.Visible||compact)return;
  string state=TodayState();if(state!=todaySignature){todaySignature=state;RenderToday();}
  foreach(var timer in data.Timers){TextBlock clock;if(!todayClocks.TryGetValue(timer.Id,out clock))continue;double left=Left(timer);clock.Text=left<=0?"Готово":Clock(left);todayBars[timer.Id].Value=Math.Max(0,Math.Min(1,left/timer.Duration));SetIcon(todayToggles[timer.Id],TimerIcon(timer),TimerHint(timer));}
 }
 IEnumerable<Countdown> TimersInOrder(){return data.Timers.OrderBy(t=>Left(t)<=0?0:t.End>0?1:2).ThenBy(t=>Left(t));}
 string TimerIcon(Countdown t){return Left(t)<=0?"restart":t.End==0?"play":"pause";}
 string TimerHint(Countdown t){return Left(t)<=0?"Запустить ещё раз":t.End==0?"Продолжить":"Пауза";}
 void RenderToday(){
  todayLeft.Children.Clear();todayRight.Children.Clear();todayClocks.Clear();todayBars.Clear();todayToggles.Clear();
  // Таймеры
  todayLeft.Children.Add(HeadLine("Таймеры",null,()=>{OpenSectionDialog(0);timerInput.Focus();},"Новый таймер"));
  foreach(var timer in TimersInOrder().Take(4)){
   var item=timer;var line=new Grid();foreach(var width in new[]{new GridLength(30),GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto})line.ColumnDefinitions.Add(new ColumnDefinition{Width=width});
   var toggle=IconBtn(TimerIcon(timer),()=>ToggleTimer(item),TimerHint(timer));toggle.HorizontalAlignment=HorizontalAlignment.Left;todayToggles[timer.Id]=toggle;line.Children.Add(toggle);
   var name=OneLine(timer.Title);name.MaxWidth=130;name.ToolTip=timer.Title;var open=LinkBtn(name,()=>OpenSectionDialog(0),timer.Title);Grid.SetColumn(open,1);line.Children.Add(open);
   var bar=Bar();bar.Margin=new Thickness(10,0,10,0);Grid.SetColumn(bar,2);line.Children.Add(bar);todayBars[timer.Id]=bar;var clock=Digits("");Grid.SetColumn(clock,3);line.Children.Add(clock);todayClocks[timer.Id]=clock;todayLeft.Children.Add(ListRow(line));
  }
  if(data.Timers.Count==0)todayLeft.Children.Add(TodayEmpty("Таймеров нет"));else if(data.Timers.Count>4)todayLeft.Children.Add(TodayMore(data.Timers.Count-4,0));
  // Деньги
  var money=HeadLine("Деньги",null,()=>{OpenSectionDialog(3);amount.Focus();},"Записать доход или расход");money.Margin=new Thickness(0,14,0,2);todayLeft.Children.Add(money);
  double net=TodayNet();var today=new DockPanel();todayMoney=Digits(net==0?"$ 0":Signed(net),13,net>0?"Positive":net<0?"Negative":"Text");DockPanel.SetDock(todayMoney,Dock.Right);today.Children.Add(todayMoney);today.Children.Add(OneLine("Сегодня",13,"Muted"));todayLeft.Children.Add(ListRow(LinkBtn(today,()=>OpenSectionDialog(3),"Деньги за сегодня")));
  foreach(var goal in (data.Goals??new List<SavingsGoal>()).Take(3)){
   var line=new Grid();foreach(var width in new[]{GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto})line.ColumnDefinitions.Add(new ColumnDefinition{Width=width});
   var name=OneLine(goal.Title);name.MaxWidth=160;line.Children.Add(name);var bar=Bar();bar.Value=Math.Min(1,goal.Current/goal.Target);bar.Margin=new Thickness(10,0,10,0);Grid.SetColumn(bar,1);line.Children.Add(bar);var percent=Digits(Math.Floor(Math.Min(100,goal.Current/goal.Target*100))+" %");Grid.SetColumn(percent,2);line.Children.Add(percent);
   var row=ListRow(LinkBtn(line,()=>OpenSectionDialog(3),"Цель: "+goal.Title));row.ToolTip=Cash(goal.Current)+" из "+Cash(goal.Target);todayLeft.Children.Add(row);
  }
  // Дела
  int done=data.Tasks.Count(t=>t.Done);var count=data.Tasks.Count==0?null:Text(done+" из "+data.Tasks.Count,12,"Muted");if(count!=null)count.VerticalAlignment=VerticalAlignment.Center;
  todayRight.Children.Add(HeadLine("Дела",count,()=>{OpenSectionDialog(1);taskInput.Focus();},"Новое дело"));
  foreach(var task in data.Tasks.OrderBy(t=>t.Done).Take(5)){
   var item=task;var line=new DockPanel();var box=new CheckBox{IsChecked=task.Done,Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};AutomationProperties.SetName(box,task.Title);OnCheck(box,on=>{item.Done=on;Save();RenderTasks();});line.Children.Add(box);
   var name=OneLine(task.Title,13,task.Done?"Muted":"Text");name.ToolTip=task.Title;if(task.Done)name.TextDecorations=TextDecorations.Strikethrough;line.Children.Add(LinkBtn(name,()=>OpenSectionDialog(1),task.Title));todayRight.Children.Add(ListRow(line));
  }
  if(data.Tasks.Count==0)todayRight.Children.Add(TodayEmpty("Дел нет"));else if(data.Tasks.Count>5)todayRight.Children.Add(TodayMore(data.Tasks.Count-5,1));
  // Заметки
  var notes=HeadLine("Заметки",null,()=>{OpenSectionDialog(2);NewNote();noteTitle.Focus();},"Новая заметка");notes.Margin=new Thickness(0,14,0,2);todayRight.Children.Add(notes);
  foreach(var note in data.Notes.OrderByDescending(n=>n.Updated).Take(3)){
   var item=note;var line=new DockPanel();var date=Text(note.Updated.ToString("dd.MM"),12,"Muted");date.Margin=new Thickness(10,0,0,0);date.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(date,Dock.Right);line.Children.Add(date);line.Children.Add(OneLine(note.Title));todayRight.Children.Add(ListRow(LinkBtn(line,()=>EditNote(item),note.Title)));
  }
  if(data.Notes.Count==0)todayRight.Children.Add(TodayEmpty("Заметок нет"));
 }
 UIElement TodayEmpty(string text){return ListRow(OneLine(text,13,"Muted"));}
 UIElement TodayMore(int count,int section){var line=OneLine("Ещё "+count,12,"Accent");line.Margin=new Thickness(0,8,0,0);return LinkBtn(line,()=>OpenSectionDialog(section),"Показать ещё "+count);}
}
