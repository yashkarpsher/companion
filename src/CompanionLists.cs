using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

// Разделы «Таймеры» и «Дела»: строка для добавления и список строк.
public partial class Companion {
 readonly Dictionary<string,Button> timerToggles=new Dictionary<string,Button>();
 readonly Dictionary<string,TextBlock> timerStates=new Dictionary<string,TextBlock>();
 readonly Dictionary<string,ProgressBar> timerBars=new Dictionary<string,ProgressBar>();
 string renamingTaskId;TextBlock taskCount;
 // Esc в этих полях очищает или отменяет ввод, а не закрывает раздел.
 bool EscapeBelongsToField(){var focused=Keyboard.FocusedElement;Func<TextBox,bool> busy=box=>focused!=null&&focused==box&&box.Text.Length>0;return renamingTaskId!=null||busy(calculatorInput)||busy(noteSearch)||busy(todaySearch);}
 static ControlTemplate plainButton;
 static ControlTemplate PlainButton(){if(plainButton==null)plainButton=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='Transparent'><ContentPresenter HorizontalAlignment='Stretch' VerticalAlignment='Center'/></Border></ControlTemplate>");return plainButton;}

 // ---- Таймеры ----
 void ToggleTimer(Countdown timer){if(Left(timer)<=0){timer.Remaining=timer.Duration;timer.End=Now+(long)timer.Duration;timer.Alerted=false;}else if(timer.End>0){timer.Remaining=Left(timer);timer.End=0;}else{timer.End=Now+(long)timer.Remaining;timer.Alerted=false;}Save();Tick();}
 void RestartTimer(Countdown timer){timer.Remaining=timer.Duration;timer.End=Now+(long)timer.Duration;timer.Alerted=false;Save();Tick();}
 void TimerTab(){
  var page=Stack();var first=new DockPanel{Margin=new Thickness(0,0,0,8)};var create=IconTextBtn("plus","Создать",()=>Safe(AddTimer),true);create.Margin=new Thickness(9,0,0,0);DockPanel.SetDock(create,Dock.Right);first.Children.Add(create);
  timerInput=Input("О чём напомнить?");timerInput.Margin=new Thickness(0);first.Children.Add(timerInput);page.Children.Add(first);
  var second=new WrapPanel{Margin=new Thickness(0,0,0,8)};
  foreach(var preset in new[]{new[]{"5 мин","0","5"},new[]{"30 мин","0","30"},new[]{"1 час","1","0"}}){var item=preset;second.Children.Add(Btn(item[0],()=>{timerHours.Text=item[1];minutes.Text=item[2];timerDate.Text="";}));}
  timerHours=TimerField("Часы","0",44);minutes=TimerField("Минуты","30",44);timerDate=TimerField("Дата напоминания · необязательно","",112);timerDate.Tag="ДД.ММ.ГГГГ";timerDate.MaxLength=10;timerDate.TextAlignment=TextAlignment.Left;timerDate.ToolTip="Без даты - отсчёт на указанное время. С датой - напоминание в этот день, а часы и минуты становятся временем по часам компьютера.";
  PrepareTimerNumberInput(timerHours);PrepareTimerNumberInput(minutes);
  second.Children.Add(TimerPart(timerHours,"ч",10));second.Children.Add(TimerPart(minutes,"мин",0));second.Children.Add(TimerPart(timerDate,"дата, если нужна",6));page.Children.Add(second);
  foreach(var box in new[]{timerInput,timerHours,minutes,timerDate})box.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Safe(AddTimer);}};
  timers=Stack();page.Children.Add(timers);Tab("Таймеры",page);
 }
 TextBox TimerField(string name,string value,double width){var box=Input(name,value);box.Width=width;box.Margin=new Thickness(0);box.TextAlignment=TextAlignment.Center;box.Padding=new Thickness(6,7,6,7);return box;}
 UIElement TimerPart(TextBox box,string label,double gap){var text=Text(label,12,"Muted");text.VerticalAlignment=VerticalAlignment.Center;text.Margin=new Thickness(6,0,10,0);var row=Row(box,text);row.Margin=new Thickness(gap,0,0,6);return row;}
 void RenderTimers(){
  if(timers==null)return;timers.Children.Clear();clocks.Clear();timerToggles.Clear();timerStates.Clear();timerBars.Clear();
  if(data.Timers.Count==0)timers.Children.Add(Note("Таймеров пока нет. Впиши, о чём напомнить, выбери время и нажми «Создать»."));
  foreach(var timer in TimersInOrder())timers.Children.Add(TimerRow(timer));Tick();
 }
 UIElement TimerRow(Countdown timer){
  var row=new DockPanel();var toggle=IconBtn(TimerIcon(timer),()=>ToggleTimer(timer),TimerHint(timer),true);toggle.Margin=new Thickness(0,0,8,0);timerToggles[timer.Id]=toggle;row.Children.Add(toggle);
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
  buttons.Children.Add(IconBtn("restart",()=>RestartTimer(timer),"Запустить заново"));buttons.Children.Add(IconBtn("mini",()=>Pin("timer",timer.Id),"Показать в мини-режиме"));buttons.Children.Add(IconBtn("widget",()=>AddWidget("timer",timer.Id),"Открыть виджет поверх игры"));buttons.Children.Add(IconBtn("trash",()=>DeleteTimer(timer),"Удалить таймер"));DockPanel.SetDock(buttons,Dock.Right);row.Children.Add(buttons);
  var clock=Digits("",15);clock.MinWidth=52;clock.TextAlignment=TextAlignment.Right;clocks[timer.Id]=clock;DockPanel.SetDock(clock,Dock.Right);row.Children.Add(clock);
  var info=new Grid();info.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});info.ColumnDefinitions.Add(new ColumnDefinition());var names=Stack();names.VerticalAlignment=VerticalAlignment.Center;var title=OneLine(timer.Title);title.ToolTip=timer.Title;names.Children.Add(title);var state=OneLine("",11,"Muted");timerStates[timer.Id]=state;names.Children.Add(state);info.Children.Add(names);
  var bar=Bar();bar.Margin=new Thickness(14,0,12,0);Grid.SetColumn(bar,1);timerBars[timer.Id]=bar;info.Children.Add(bar);row.Children.Add(info);
  // В узкой панели полосе не хватает места: название важнее.
  info.SizeChanged+=(s,e)=>{bool narrow=info.ActualWidth<200;names.MaxWidth=narrow?Math.Max(40,info.ActualWidth-8):Math.Max(120,info.ActualWidth*.6);bar.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;};
  return ListRow(row,46);
 }
 // Вызывается каждый тик.
 void UpdateTimerVisuals(){
  foreach(var timer in data.Timers){
   Button toggle;if(!timerToggles.TryGetValue(timer.Id,out toggle))continue;double left=Left(timer);bool done=left<=0,paused=timer.End==0&&!done;SetIcon(toggle,TimerIcon(timer),TimerHint(timer));
   DateTime end=done||paused?DateTime.Now:DateTimeOffset.FromUnixTimeMilliseconds(timer.End).LocalDateTime;timerStates[timer.Id].Text=done?"Время вышло":paused?"На паузе":"до "+end.ToString(end.Date==DateTime.Today?"HH:mm":"dd.MM · HH:mm")+" · из "+DurationText(timer.Duration);timerBars[timer.Id].Value=Math.Max(0,Math.Min(1,left/timer.Duration));
  }
 }

 // ---- Дела ----
 void TasksTab(){
  var page=Stack();var first=new DockPanel{Margin=new Thickness(0,0,0,8)};var add=IconTextBtn("plus","Добавить",AddTask,true);add.Margin=new Thickness(9,0,0,0);DockPanel.SetDock(add,Dock.Right);first.Children.Add(add);taskInput=Input("Новое дело");taskInput.Margin=new Thickness(0);first.Children.Add(taskInput);page.Children.Add(first);
  taskInput.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;AddTask();}};
  var second=new DockPanel{Margin=new Thickness(0,0,0,2)};var clear=Btn("Убрать готовые",RemoveDoneTasks);clear.Margin=new Thickness(9,0,0,0);clear.MinHeight=28;clear.Padding=new Thickness(10,4,10,4);DockPanel.SetDock(clear,Dock.Right);second.Children.Add(clear);taskCount=OneLine("",12,"Muted");second.Children.Add(taskCount);page.Children.Add(second);
  tasks=Stack();page.Children.Add(tasks);Tab("Дела",page);
 }
 void RenderTasks(){
  tasks.Children.Clear();int open=data.Tasks.Count(t=>!t.Done);taskCount.Text=data.Tasks.Count==0?"Пока пусто":open==0?"Все дела выполнены: "+data.Tasks.Count:"Осталось "+open+" из "+data.Tasks.Count;
  foreach(var t in data.Tasks.OrderBy(x=>x.Done).ToList())tasks.Children.Add(TaskRow(t));Summary();
 }
 UIElement TaskRow(Todo task){
  var row=new DockPanel();var buttons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
  if(renamingTaskId!=task.Id)buttons.Children.Add(IconBtn("edit",()=>BeginRenameTask(task.Id),"Переименовать"));
  buttons.Children.Add(IconBtn("mini",()=>Pin("task",task.Id),"Показать в мини-режиме"));buttons.Children.Add(IconBtn("widget",()=>AddWidget("task",task.Id),"Открыть виджет поверх игры"));buttons.Children.Add(IconBtn("trash",()=>DeleteTask(task),"Удалить дело"));DockPanel.SetDock(buttons,Dock.Right);row.Children.Add(buttons);
  var check=new CheckBox{IsChecked=task.Done,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0),ToolTip=task.Done?"Вернуть в дела":"Отметить выполненным"};AutomationProperties.SetName(check,task.Title);OnCheck(check,on=>{task.Done=on;Save();RenderTasks();});DockPanel.SetDock(check,Dock.Left);row.Children.Add(check);
  if(renamingTaskId==task.Id){row.Children.Add(RenameBox(task));return ListRow(row,38);}
  var label=Text(task.Title,13,task.Done?"Muted":"Text");label.Margin=new Thickness(0,8,0,8);label.VerticalAlignment=VerticalAlignment.Center;label.ToolTip="Двойной щелчок - переименовать";if(task.Done)label.TextDecorations=TextDecorations.Strikethrough;
  label.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2){e.Handled=true;BeginRenameTask(task.Id);}};row.Children.Add(label);
  return ListRow(row,38);
 }
 void BeginRenameTask(string id){renamingTaskId=id;RenderTasks();}
 TextBox RenameBox(Todo task){
  var box=Input("Новое название дела",task.Title);box.MinHeight=30;box.Padding=new Thickness(8,4,8,4);box.Margin=new Thickness(0);box.VerticalAlignment=VerticalAlignment.Center;bool finished=false;
  Action<bool> finish=commit=>{
   if(finished)return;finished=true;renamingTaskId=null;string title=box.Text.Trim();
   if(commit&&title.Length>0&&title!=task.Title){string old=task.Title;task.Title=title;if(!TrySave())task.Title=old;else Say("Дело переименовано.");}
   else if(commit&&title.Length==0)Say("Название не может быть пустым. Оставлено прежнее.");
   Dispatcher.BeginInvoke((Action)RenderTasks);
  };
  box.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;finish(true);}else if(e.Key==Key.Escape){e.Handled=true;finish(false);}};
  box.LostKeyboardFocus+=(s,e)=>finish(true);
  box.Loaded+=(s,e)=>{box.Focus();box.SelectAll();};
  return box;
 }
}
