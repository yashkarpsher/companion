using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

// Удобства поверх основы 0.17.20: отмена удаления, поиск по заметкам,
// сводка финансов за неделю и месяц, понятная длительность таймеров,
// локальное время в сохранённых записях и уборка временных файлов.
public partial class Companion {
 Button undoButton;Action undoAction;DispatcherTimer undoTimer;

 // JavaScriptSerializer читает даты как UTC. Без перевода в местное время
 // заметки и операции после перезапуска показывались со сдвигом на часовой пояс,
 // а «За сегодня» ночью считало операции не в тот день.
 static void NormalizeDates(Profile p){
  if(p==null)return;
  if(p.Entries!=null)foreach(var e in p.Entries)if(e!=null)e.Date=ToLocal(e.Date);
  if(p.Notes!=null)foreach(var n in p.Notes)if(n!=null)n.Updated=ToLocal(n.Updated);
  if(p.Casino!=null)foreach(var c in p.Casino)if(c!=null)c.Date=ToLocal(c.Date);
 }
 static DateTime ToLocal(DateTime value){return value.Kind==DateTimeKind.Utc?value.ToLocalTime():value;}

 public static string DurationText(double milliseconds){
  long seconds=(long)Math.Round(Math.Max(0,milliseconds)/1000);
  if(seconds<60)return seconds+" сек";
  long minutes=(seconds+30)/60,days=minutes/1440,hours=minutes%1440/60,rest=minutes%60;
  var parts=new List<string>();if(days>0)parts.Add(days+" дн");if(hours>0)parts.Add(hours+" ч");if(rest>0&&days==0)parts.Add(rest+" мин");
  return parts.Count==0?"1 мин":String.Join(" ",parts);
 }
 static string ShortTitle(string text){text=(text??"").Replace('\r',' ').Replace('\n',' ').Trim();return text.Length>40?text.Substring(0,40)+"…":text;}

 // ---- Отмена удаления ----
 void InstallUndo(){
  undoButton=Btn("Вернуть",RunUndo,true);undoButton.Visibility=Visibility.Collapsed;undoButton.MinHeight=26;undoButton.FontSize=11;undoButton.Padding=new Thickness(10,3,10,3);undoButton.Margin=new Thickness(10,0,0,0);undoButton.VerticalAlignment=VerticalAlignment.Center;undoButton.ToolTip="Отменить последнее удаление (Ctrl+Z)";
  DockPanel.SetDock(undoButton,Dock.Right);toastRow.Children.Insert(0,undoButton);
  undoTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};undoTimer.Tick+=(s,e)=>ClearUndo();
  PreviewKeyDown+=UndoKey;
 }
 void UndoKey(object sender,KeyEventArgs e){if(e.Key==Key.Z&&(Keyboard.Modifiers&ModifierKeys.Control)!=0&&undoAction!=null&&!(Keyboard.FocusedElement is TextBox)){e.Handled=true;RunUndo();}}
 void OfferUndo(string message,Action restore){undoAction=restore;Say(message);if(undoButton!=null)undoButton.Visibility=Visibility.Visible;if(undoTimer!=null){undoTimer.Stop();undoTimer.Start();}}
 void ClearUndo(){undoAction=null;if(undoTimer!=null)undoTimer.Stop();if(undoButton!=null)undoButton.Visibility=Visibility.Collapsed;}
 void RunUndo(){var restore=undoAction;ClearUndo();if(restore==null)return;Safe(restore);}
 static void Reinsert<T>(List<T> list,T item,int index){if(list.Contains(item))return;list.Insert(Math.Max(0,Math.Min(index,list.Count)),item);}

 void DeleteTask(Todo task){int at=data.Tasks.IndexOf(task);if(at<0)return;data.Tasks.RemoveAt(at);if(!TrySave()){Reinsert(data.Tasks,task,at);return;}RenderTasks();OfferUndo("Дело «"+ShortTitle(task.Title)+"» удалено.",()=>{Reinsert(data.Tasks,task,at);Save();RenderTasks();Say("Дело возвращено.");});}
 void RemoveDoneTasks(){
  var removed=data.Tasks.Select((t,i)=>new KeyValuePair<int,Todo>(i,t)).Where(p=>p.Value.Done).ToList();if(removed.Count==0){Say("Готовых дел пока нет.");return;}
  data.Tasks.RemoveAll(t=>t.Done);if(!TrySave()){foreach(var p in removed)Reinsert(data.Tasks,p.Value,p.Key);return;}RenderTasks();
  OfferUndo("Убрано готовых дел: "+removed.Count+".",()=>{foreach(var p in removed)Reinsert(data.Tasks,p.Value,p.Key);Save();RenderTasks();Say("Готовые дела возвращены.");});
 }
 void DeleteTimer(Countdown timer){int at=data.Timers.IndexOf(timer);if(at<0)return;data.Timers.RemoveAt(at);if(!TrySave()){Reinsert(data.Timers,timer,at);return;}RenderTimers();OfferUndo("Таймер «"+ShortTitle(timer.Title)+"» удалён.",()=>{if(timer.End>0&&timer.End<=Now)timer.Alerted=true;Reinsert(data.Timers,timer,at);Save();RenderTimers();Say("Таймер возвращён.");});}
 void DeleteNote(Memo note){int at=data.Notes.IndexOf(note);if(at<0)return;data.Notes.RemoveAt(at);if(editingNoteId==note.Id)ClearNote();if(!TrySave()){Reinsert(data.Notes,note,at);RenderNotes();return;}RenderNotes();OfferUndo("Заметка «"+ShortTitle(note.Title)+"» удалена.",()=>{Reinsert(data.Notes,note,at);Save();RenderNotes();Say("Заметка возвращена.");});}
 void DeleteEntry(Entry entry){int at=data.Entries.IndexOf(entry);if(at<0)return;data.Entries.RemoveAt(at);if(!TrySave()){Reinsert(data.Entries,entry,at);return;}RenderLedger();OfferUndo("Операция «"+ShortTitle(entry.Title)+"» удалена.",()=>{Reinsert(data.Entries,entry,at);Save();RenderLedger();Say("Операция возвращена.");});}
 void DeleteGoal(SavingsGoal goal){int at=data.Goals.IndexOf(goal);if(at<0)return;data.Goals.RemoveAt(at);if(editingSavingsId==goal.Id)ClearSavingsEditor();if(!TrySave()){Reinsert(data.Goals,goal,at);RenderSavingsGoals();return;}RenderSavingsGoals();OfferUndo("Цель «"+ShortTitle(goal.Title)+"» удалена.",()=>{Reinsert(data.Goals,goal,at);Save();RenderSavingsGoals();Say("Цель возвращена.");});}



 // ---- Отложить сработавший таймер ----
 void SnoozeTimers(List<Countdown> list,int minutes){
  int count=0;foreach(var timer in list){if(!data.Timers.Contains(timer))continue;long span=minutes*60000L;timer.End=Now+span;timer.Remaining=span;timer.Duration=Math.Max(timer.Duration,span);timer.Alerted=false;count++;}
  if(count==0)return;Save();RenderTimers();Say(count==1?"Напомним ещё раз через "+minutes+" мин.":"Таймеры отложены на "+minutes+" мин.");
 }

 // ---- Сохранение ----
 // Антивирус или синхронизация могут на мгновение занять файл: повторяем, а не сообщаем об ошибке.
 static void RetryIo(Action action){for(int attempt=0;;attempt++)try{action();return;}catch(IOException){if(attempt>=3)throw;System.Threading.Thread.Sleep(30*(attempt+1));}}
 // Ползунки меняют значение десятки раз в секунду: пишем на диск, когда движение закончилось.
 DispatcherTimer saveSoon;
 void SaveSoon(){if(saveSoon==null){saveSoon=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};saveSoon.Tick+=(s,e)=>{saveSoon.Stop();Save();};}saveSoon.Stop();saveSoon.Start();}

 // ---- Служебная уборка ----
 // Каждая версия распаковывает игры заново (~60 МБ). Прошлые версии больше не нужны;
 // рекорды лежат отдельно, в профиле игры.
 public static void CleanupOldGameAssets(string currentVersionFolder){
  try{
   var current=new DirectoryInfo(currentVersionFolder);if(current.Parent==null||!File.Exists(Path.Combine(current.FullName,".complete")))return;
   foreach(var dir in current.Parent.GetDirectories()){Version version;if(dir.Name.Equals(current.Name,StringComparison.OrdinalIgnoreCase)||!Version.TryParse(dir.Name,out version)||(dir.Attributes&FileAttributes.ReparsePoint)!=0||!File.Exists(Path.Combine(dir.FullName,"index.html")))continue;try{dir.Delete(true);}catch(IOException){}catch(UnauthorizedAccessException){}}
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static void TrimLog(string file){try{var info=new FileInfo(file);if(info.Exists&&info.Length>256*1024){string old=file+".old";if(File.Exists(old))File.Delete(old);File.Move(file,old);}}catch(IOException){}catch(UnauthorizedAccessException){}}
 // Загрузчик обновлений оставлял в TEMP папку с архивом (~90 МБ) после каждой установки.
 static void CleanupUpdateTemp(){
  try{
   foreach(var path in Directory.GetDirectories(Path.GetTempPath(),"CompanionUpdate-*",SearchOption.TopDirectoryOnly)){
    try{var dir=new DirectoryInfo(path);if(!Regex.IsMatch(dir.Name,@"^CompanionUpdate-[0-9a-fA-F]{32}$")||(dir.Attributes&FileAttributes.ReparsePoint)!=0||dir.LastWriteTimeUtc>DateTime.UtcNow.AddDays(-1))continue;dir.Delete(true);}catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
}
