using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

// Компактные списки: один крупный таймер с кольцом, остальные строками;
// дела строками с переименованием.
public partial class Companion {
 string featuredTimerId;
 readonly Dictionary<string,Button> compactToggles=new Dictionary<string,Button>();
 readonly Dictionary<string,TextBlock> compactStates=new Dictionary<string,TextBlock>();
 readonly Dictionary<string,ProgressBar> compactBars=new Dictionary<string,ProgressBar>();
 string renamingTaskId;
 // Esc в этих полях очищает или отменяет ввод, а не закрывает раздел.
 bool EscapeBelongsToField(){var focused=Keyboard.FocusedElement;return renamingTaskId!=null||(focused!=null&&focused==calculatorInput&&calculatorInput.Text.Length>0)||(focused!=null&&focused==noteSearch&&noteSearch.Text.Length>0);}

 // ---- Общие действия таймера ----
 void ToggleTimer(Countdown timer){if(Left(timer)<=0){timer.Remaining=timer.Duration;timer.End=Now+(long)timer.Duration;timer.Alerted=false;}else if(timer.End>0){timer.Remaining=Left(timer);timer.End=0;}else{timer.End=Now+(long)timer.Remaining;timer.Alerted=false;}Save();Tick();}
 void RestartTimer(Countdown timer){timer.Remaining=timer.Duration;timer.End=Now+(long)timer.Duration;timer.Alerted=false;Save();Tick();}

 Border CompactRow(UIElement child){var b=new Border{Child=child,Padding=new Thickness(12,8,8,8),Margin=new Thickness(0,0,0,8),CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1)};Resource(b,Border.BackgroundProperty,"Panel");Resource(b,Border.BorderBrushProperty,"Line");MotionCard(b);return b;}
 Button IconBtn(string text,Action action,string hint,bool accent=false){var b=Btn(text,action,accent);b.Width=32;b.Height=32;b.MinHeight=32;b.Padding=new Thickness(0);b.Margin=new Thickness(4,0,0,0);b.FontSize=13;b.ToolTip=hint;b.VerticalAlignment=VerticalAlignment.Center;System.Windows.Automation.AutomationProperties.SetName(b,hint);return b;}
 static ControlTemplate plainButton;
 static ControlTemplate PlainButton(){if(plainButton==null)plainButton=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='Transparent'><ContentPresenter HorizontalAlignment='Stretch' VerticalAlignment='Center'/></Border></ControlTemplate>");return plainButton;}

 Countdown FeaturedTimer(){
  var chosen=data.Timers.FirstOrDefault(t=>t.Id==featuredTimerId);if(chosen!=null)return chosen;
  // По умолчанию - тот, что сработает раньше всех; если все на паузе или готовы - первый.
  return data.Timers.Where(t=>t.End>0&&Left(t)>0).OrderBy(t=>Left(t)).FirstOrDefault()??data.Timers.FirstOrDefault();
 }
 void FeatureTimer(string id){featuredTimerId=id;RenderTimers();if(timers!=null&&timers.Children.Count>0)((FrameworkElement)timers.Children[0]).BringIntoView();}

 void RenderWorkspaceTimers(){
  if(timers==null)return;timers.Children.Clear();clocks.Clear();toggles.Clear();timerRings.Clear();timerStates.Clear();compactToggles.Clear();compactStates.Clear();compactBars.Clear();
  if(data.Timers.Count==0){var empty=Stack();empty.Children.Add(Text("Таймер",14));var circle=new Grid{Width=212,Height=212,Margin=new Thickness(0,25,0,20)};var ring=new CompanionRing{Width=212,Height=212,Progress=.78};Resource(ring,CompanionRing.RingBrushProperty,"RingGradient");Resource(ring,CompanionRing.TrackBrushProperty,"RingTrack");Resource(ring,UIElement.EffectProperty,"NeonRingGlow");circle.Children.Add(ring);var zero=Text("00:00",35,"Muted");zero.TextAlignment=TextAlignment.Center;zero.VerticalAlignment=VerticalAlignment.Center;zero.Margin=new Thickness(0);circle.Children.Add(zero);empty.Children.Add(circle);var label=Text("Пока нет таймеров",15);label.TextAlignment=TextAlignment.Center;empty.Children.Add(label);var hint=Text("Создай напоминание, и оно появится здесь.",12,"Muted");hint.TextAlignment=TextAlignment.Center;empty.Children.Add(hint);timers.Children.Add(Card(empty));Tick();UpdateWorkspaceTimerLayout();return;}
  var featured=FeaturedTimer();timers.Children.Add(FeaturedTimerCard(featured,featured.Id==featuredTimerId));
  var others=data.Timers.Where(t=>t!=featured).ToList();
  if(others.Count>0){var heading=Text("ДРУГИЕ ТАЙМЕРЫ · "+others.Count,10,"Muted");heading.Margin=new Thickness(2,2,0,8);timers.Children.Add(heading);foreach(var timer in others)timers.Children.Add(CompactTimerRow(timer));}
  Tick();UpdateWorkspaceTimerLayout();
 }
 UIElement FeaturedTimerCard(Countdown timer,bool picked){
  var content=Stack();var heading=new DockPanel();var state=Text("",10,"Accent");timerStates[timer.Id]=state;DockPanel.SetDock(state,Dock.Right);heading.Children.Add(state);heading.Children.Add(Text(picked?"Выбранный таймер":"Ближайший таймер",13));content.Children.Add(heading);
  var title=Text(timer.Title,19);title.TextAlignment=TextAlignment.Center;title.Margin=new Thickness(0,12,0,8);content.Children.Add(title);var dial=new Grid{Width=212,Height=212,Margin=new Thickness(0,7,0,16)};var ring=new CompanionRing{Width=212,Height=212,Progress=.78};Resource(ring,CompanionRing.RingBrushProperty,"RingGradient");Resource(ring,CompanionRing.TrackBrushProperty,"RingTrack");Resource(ring,UIElement.EffectProperty,"NeonRingGlow");timerRings[timer.Id]=ring;dial.Children.Add(ring);
  var readout=Stack();readout.VerticalAlignment=VerticalAlignment.Center;var clock=Text("",42);clock.Margin=new Thickness(0,0,0,4);clock.TextAlignment=TextAlignment.Center;clocks[timer.Id]=clock;readout.Children.Add(clock);var total=Text("из "+DurationText(timer.Duration),11,"Muted");total.TextAlignment=TextAlignment.Center;readout.Children.Add(total);dial.Children.Add(readout);content.Children.Add(dial);
  var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};var toggle=Btn("Пауза",()=>ToggleTimer(timer),true);toggle.MinWidth=102;toggles[timer.Id]=toggle;actions.Children.Add(toggle);actions.Children.Add(Btn("↶ Заново",()=>RestartTimer(timer)));var remove=Btn("×",()=>DeleteTimer(timer));remove.ToolTip="Удалить таймер";actions.Children.Add(remove);content.Children.Add(actions);
  var windows=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,5,0,0)};windows.Children.Add(PinButton("timer",timer.Id));windows.Children.Add(WidgetButton("timer",timer.Id));content.Children.Add(windows);return Card(content);
 }
 UIElement CompactTimerRow(Countdown timer){
  var row=new DockPanel();
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};var toggle=IconBtn("Ⅱ",()=>ToggleTimer(timer),"Пауза",true);compactToggles[timer.Id]=toggle;buttons.Children.Add(toggle);buttons.Children.Add(IconBtn("↶",()=>RestartTimer(timer),"Запустить заново"));buttons.Children.Add(IconBtn("▣",()=>AddWidget("timer",timer.Id),"Открыть виджет поверх игры"));buttons.Children.Add(IconBtn("×",()=>DeleteTimer(timer),"Удалить таймер"));DockPanel.SetDock(buttons,Dock.Right);row.Children.Add(buttons);
  var clock=Text("",18,"Accent");clock.FontFamily=new FontFamily("Consolas");clock.Margin=new Thickness(10,0,6,0);clock.VerticalAlignment=VerticalAlignment.Center;clocks[timer.Id]=clock;DockPanel.SetDock(clock,Dock.Right);row.Children.Add(clock);
  var info=Stack();var title=Text(timer.Title,13);title.Margin=new Thickness(0,0,0,2);title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;info.Children.Add(title);var state=Text("",10,"Muted");state.Margin=new Thickness(0,0,0,5);compactStates[timer.Id]=state;info.Children.Add(state);var bar=new ProgressBar{Minimum=0,Maximum=1,Height=4,BorderThickness=new Thickness(0)};Resource(bar,Control.ForegroundProperty,"Accent");Resource(bar,Control.BackgroundProperty,"Field");compactBars[timer.Id]=bar;info.Children.Add(bar);
  var open=new Button{Content=info,Template=PlainButton(),Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Stretch,ToolTip="Показать крупно: «"+timer.Title+"»"};open.Click+=(s,e)=>FeatureTimer(timer.Id);System.Windows.Automation.AutomationProperties.SetName(open,timer.Title);row.Children.Add(open);
  return CompactRow(row);
 }
 // Вызывается из UpdateTimerVisuals каждый тик.
 void UpdateCompactTimers(){
  foreach(var timer in data.Timers){
   double left=Left(timer);bool done=left<=0,paused=timer.End==0&&!done;
   Button toggle;if(compactToggles.TryGetValue(timer.Id,out toggle)){string icon=done?"↻":paused?"▶":"Ⅱ";if(!icon.Equals(toggle.Content)){toggle.Content=icon;toggle.ToolTip=done?"Запустить ещё раз":paused?"Продолжить":"Пауза";}}
   TextBlock state;if(compactStates.TryGetValue(timer.Id,out state))state.Text=done?"Готово":paused?"На паузе":"до "+DateTimeOffset.FromUnixTimeMilliseconds(timer.End).LocalDateTime.ToString(DateTimeOffset.FromUnixTimeMilliseconds(timer.End).LocalDateTime.Date==DateTime.Today?"HH:mm":"dd.MM · HH:mm")+" · из "+DurationText(timer.Duration);
   ProgressBar bar;if(compactBars.TryGetValue(timer.Id,out bar))bar.Value=Math.Max(0,Math.Min(1,left/timer.Duration));
  }
 }

 // ---- Дела ----
 void RenderTasks(){
  tasks.Children.Clear();
  if(data.Tasks.Count==0)tasks.Children.Add(Text("Пока пусто. Добавь первое дело.",12,"Muted"));
  else{int open=data.Tasks.Count(t=>!t.Done);var count=Text(open==0?"Все дела выполнены · "+data.Tasks.Count:"Осталось "+open+" из "+data.Tasks.Count+" · двойной щелчок по названию - переименовать",10,"Muted");count.Margin=new Thickness(2,4,0,8);tasks.Children.Add(count);}
  foreach(var t in data.Tasks.OrderBy(x=>x.Done).ToList())tasks.Children.Add(TaskRow(t));
  Summary();
 }
 UIElement TaskRow(Todo task){
  var row=new DockPanel();
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  if(renamingTaskId!=task.Id)buttons.Children.Add(IconBtn("✎",()=>BeginRenameTask(task.Id),"Переименовать"));
  buttons.Children.Add(IconBtn("↗",()=>Pin("task",task.Id),"Показать в мини-режиме"));buttons.Children.Add(IconBtn("▣",()=>AddWidget("task",task.Id),"Открыть виджет поверх игры"));buttons.Children.Add(IconBtn("×",()=>DeleteTask(task),"Удалить дело"));DockPanel.SetDock(buttons,Dock.Right);row.Children.Add(buttons);
  var check=new CheckBox{IsChecked=task.Done,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0),ToolTip=task.Done?"Вернуть в дела":"Отметить выполненным"};check.Click+=(s,e)=>{task.Done=check.IsChecked==true;Save();RenderTasks();};DockPanel.SetDock(check,Dock.Left);row.Children.Add(check);
  if(renamingTaskId==task.Id){row.Children.Add(RenameBox(task));return CompactRow(row);}
  var label=Text(task.Title,13,task.Done?"Muted":"Text");label.Margin=new Thickness(0);label.VerticalAlignment=VerticalAlignment.Center;label.TextTrimming=TextTrimming.CharacterEllipsis;label.ToolTip=task.Title;if(task.Done)label.TextDecorations=TextDecorations.Strikethrough;
  label.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2){e.Handled=true;BeginRenameTask(task.Id);}};row.Children.Add(label);
  return CompactRow(row);
 }
 void BeginRenameTask(string id){renamingTaskId=id;RenderTasks();}
 TextBox RenameBox(Todo task){
  var box=Input("Новое название дела",task.Title);box.MinHeight=32;box.Padding=new Thickness(8,4,8,4);box.Margin=new Thickness(0);box.FontSize=13;bool finished=false;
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
