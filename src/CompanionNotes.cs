using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Раздел «Заметки»: слева список с поиском, справа открытая заметка.
public partial class Companion {
 StackPanel notesList,noteActions;TextBox noteTitle,noteBody,noteSearch;string editingNoteId;
 void NotesTab(){
  var left=Stack();var top=new DockPanel{Margin=new Thickness(0,0,0,6)};var add=IconBtn("plus",()=>{NewNote();noteTitle.Focus();},"Новая заметка",true);add.Margin=new Thickness(4,0,0,0);DockPanel.SetDock(add,Dock.Right);top.Children.Add(add);
  top.Children.Add(SearchField("Поиск по заметкам",out noteSearch));noteSearch.ToolTip="Ищет в заголовке и тексте. Esc - очистить";noteSearch.TextChanged+=(s,e)=>RenderNotes();noteSearch.KeyDown+=(s,e)=>{if(e.Key==Key.Escape&&noteSearch.Text.Length>0){noteSearch.Text="";e.Handled=true;}};left.Children.Add(top);
  notesList=Stack();var listScroll=new ScrollViewer{Content=notesList,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};left.Children.Add(listScroll);
  var right=Stack();noteTitle=Input("Заголовок заметки");right.Children.Add(noteTitle);noteBody=Input("Текст заметки");noteBody.MaxLength=10000;noteBody.AcceptsReturn=true;noteBody.TextWrapping=TextWrapping.Wrap;noteBody.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;noteBody.VerticalContentAlignment=VerticalAlignment.Top;right.Children.Add(noteBody);
  var bottom=new DockPanel();noteActions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(noteActions,Dock.Right);bottom.Children.Add(noteActions);
  var save=Btn("Сохранить",SaveNote,true);save.HorizontalAlignment=HorizontalAlignment.Left;save.ToolTip="Ctrl+S. При переходе к другой заметке она сохранится сама";bottom.Children.Add(save);right.Children.Add(bottom);
  right.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.S&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){e.Handled=true;SaveNote();}};
  bool wideNow=false;Action fit=()=>{double room=workspacePages.ActualHeight;noteBody.Height=wideNow?Math.Max(140,room-150):150;listScroll.MaxHeight=wideNow?Math.Max(150,room-54):130;};workspacePages.SizeChanged+=(s,e)=>fit();
  Tab("Заметки",TwoColumns(left,right,480,new GridLength(200),new GridLength(1,GridUnitType.Star),18,wide=>{wideNow=wide;fit();}));
 }
 void ClearNote(){editingNoteId=null;noteTitle.Text="";noteBody.Text="";}
 void NewNote(){FlushNote();ClearNote();RenderNotes();}
 // Незаконченная заметка сохраняется сама при переходе в другое место.
 void FlushNote(){
  if(noteTitle==null)return;string title=noteTitle.Text.Trim(),body=noteBody.Text.Trim();if(title.Length==0&&body.Length==0)return;
  var note=data.Notes.FirstOrDefault(n=>n.Id==editingNoteId);if(note!=null&&note.Title==(title.Length==0?"Без названия":title)&&note.Body.Trim()==body)return;StoreNote(title,body);
 }
 bool StoreNote(string title,string body){
  if(title.Length==0)title="Без названия";var note=data.Notes.FirstOrDefault(n=>n.Id==editingNoteId);bool added=note==null;
  if(added){if(data.Notes.Count>=10000){Say("Можно сохранить до 10000 заметок. Удали ненужные.");return false;}note=new Memo{Id=Guid.NewGuid().ToString()};data.Notes.Add(note);}
  string oldTitle=note.Title,oldBody=note.Body;DateTime oldUpdated=note.Updated;note.Title=title;note.Body=body;note.Updated=DateTime.Now;
  if(!TrySave()){if(added)data.Notes.Remove(note);else{note.Title=oldTitle;note.Body=oldBody;note.Updated=oldUpdated;}return false;}
  editingNoteId=note.Id;RenderNotes();return true;
 }
 void SaveNote(){string title=noteTitle.Text.Trim(),body=noteBody.Text.Trim();if(title.Length==0&&body.Length==0){Say("Заметка пустая. Добавь заголовок или текст.");return;}if(StoreNote(title,body))Say("Заметка сохранена.");}
 void EditNote(Memo note){
  FlushNote();if(compact)OpenMiniSection(2);else if(designing||workspaceMode!="section"||tabs.SelectedIndex!=2)OpenSectionDialog(2);
  editingNoteId=note.Id;noteTitle.Text=note.Title;noteBody.Text=note.Body;RenderNotes();noteBody.Focus();noteBody.Select(noteBody.Text.Length,0);
 }
 IEnumerable<Memo> VisibleNotes(){
  var all=data.Notes.OrderByDescending(n=>n.Updated);string query=noteSearch==null?"":noteSearch.Text.Trim();if(query.Length==0)return all;
  return all.Where(n=>(n.Title??"").IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0||(n.Body??"").IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0);
 }
 void RenderNotes(){
  if(notesList==null)return;notesList.Children.Clear();var visible=VisibleNotes().ToList();
  if(data.Notes.Count==0)notesList.Children.Add(Note("Заметок пока нет. Впиши заголовок и текст, нажми «Сохранить»."));else if(visible.Count==0)notesList.Children.Add(Note("Ничего не найдено."));
  foreach(var note in visible.Take(300)){
   var item=note;bool open=note.Id==editingNoteId;var line=new DockPanel();var date=Text(note.Updated.ToString("dd.MM"),11,"Muted");date.Margin=new Thickness(8,0,8,0);date.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(date,Dock.Right);line.Children.Add(date);
   var title=OneLine(note.Title,13,open?"Accent":"Text");title.Margin=new Thickness(8,0,0,0);line.Children.Add(title);var row=ListRow(LinkBtn(line,()=>EditNote(item),note.Title));row.ToolTip=note.Updated.ToString("dd.MM.yyyy HH:mm");if(open)Resource(row,Border.BackgroundProperty,"Field");notesList.Children.Add(row);
  }
  if(visible.Count>300)notesList.Children.Add(Note("Показаны последние 300. Остальные найдёт поиск."));
  noteActions.Children.Clear();var current=data.Notes.FirstOrDefault(n=>n.Id==editingNoteId);
  if(current!=null){noteActions.Children.Add(IconBtn("mini",()=>Pin("note",current.Id),"Показать в мини-режиме"));noteActions.Children.Add(IconBtn("widget",()=>{FlushNote();AddWidget("note",current.Id);},"Открыть виджет поверх игры"));noteActions.Children.Add(IconBtn("trash",()=>DeleteNote(current),"Удалить заметку"));}
  miniSignature="";
 }
}
