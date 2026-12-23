using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

public sealed class SavingsGoal {
 public string Id {get;set;}public string Title {get;set;}public double Current {get;set;}public double Target {get;set;}
}
public partial class Companion {
 StackPanel savingsList,savingsEditor,ledgerTotals;Button savingsSave;string depositGoalId;string editingSavingsId;
 public static bool ValidSavingsGoals(Profile p){return p!=null&&(p.Goals==null||p.Goals.Count<=500&&p.Goals.All(g=>g!=null&&!String.IsNullOrWhiteSpace(g.Id)&&g.Id.Length<=100&&!String.IsNullOrWhiteSpace(g.Title)&&g.Title.Length<=120&&g.Current>=0&&g.Current<=1e12&&g.Target>0&&g.Target<=1e12&&!Double.IsNaN(g.Current)&&!Double.IsNaN(g.Target))&&p.Goals.Select(g=>g.Id).Distinct().Count()==p.Goals.Count);}
 public static void MigrateSavings(Profile p){
  if(p.Goals==null)p.Goals=new List<SavingsGoal>();
  if(p.GoalsMigrated)return;
  if(p.Goals.Count==0&&!String.IsNullOrWhiteSpace(p.GoalName)&&p.Target>0&&p.Target<=1e12&&p.Current>=0&&p.Current<=1e12)p.Goals.Add(new SavingsGoal{Id=Guid.NewGuid().ToString("N"),Title=p.GoalName.Trim(),Current=p.Current,Target=p.Target});
  p.GoalsMigrated=true;p.GoalName="";p.Current=0;p.Target=0;
 }
 void FinanceTab(){
  MigrateSavings(data);var left=Stack();left.Children.Add(HeadLine("Цели",null,()=>{bool open=savingsEditor.Visibility==Visibility.Visible&&editingSavingsId==null;ClearSavingsEditor();if(open)return;savingsEditor.Visibility=Visibility.Visible;goalName.Focus();},"Новая цель"));
  savingsEditor=Stack();savingsEditor.Margin=new Thickness(0,4,0,6);savingsEditor.Visibility=Visibility.Collapsed;goalName=Input("На что копим?");savingsEditor.Children.Add(goalName);
  var sums=new Grid();sums.ColumnDefinitions.Add(new ColumnDefinition());sums.ColumnDefinitions.Add(new ColumnDefinition());current=Input("Уже накоплено, $","0");current.Margin=new Thickness(0,0,4,8);target=Input("Нужно всего, $");target.Margin=new Thickness(4,0,0,8);Grid.SetColumn(target,1);sums.Children.Add(current);sums.Children.Add(target);savingsEditor.Children.Add(sums);PrepareTimerNumberInput(current);
  savingsSave=Btn("Добавить цель",()=>Safe(SaveSavingsGoal),true);savingsEditor.Children.Add(new WrapPanel{Children={savingsSave,Btn("Отмена",ClearSavingsEditor)}});left.Children.Add(savingsEditor);
  foreach(var box in new[]{goalName,current,target})box.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;Safe(SaveSavingsGoal);}};savingsList=Stack();left.Children.Add(savingsList);
  var right=Stack();right.Children.Add(HeadLine("Доходы и расходы",null,null,null));var line=new Grid{Margin=new Thickness(0,4,0,0)};line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.4,GridUnitType.Star)});
  amount=Input("Сумма, $");amount.Margin=new Thickness(0,0,4,8);comment=Input("За что");comment.Margin=new Thickness(4,0,0,8);Grid.SetColumn(comment,1);line.Children.Add(amount);line.Children.Add(comment);right.Children.Add(line);
  right.Children.Add(new WrapPanel{Children={IconTextBtn("plus","Доход",()=>Safe(()=>AddEntry(true)),true),IconTextBtn("minus","Расход",()=>Safe(()=>AddEntry(false)))}});ledgerTotals=Stack();right.Children.Add(ledgerTotals);ledger=Stack();ledger.Margin=new Thickness(0,10,0,0);right.Children.Add(ledger);
  Tab("Финансы",TwoColumns(left,right,500,new GridLength(1,GridUnitType.Star),new GridLength(1,GridUnitType.Star),26));
 }
 void RenderSavingsGoals(){
  if(savingsList==null)return;MigrateSavings(data);savingsList.Children.Clear();if(data.Goals.Count==0)savingsList.Children.Add(Note("Целей пока нет. Нажми «+», чтобы начать копить."));
  foreach(var goal in data.Goals){
   var item=goal;var body=Stack();body.Margin=new Thickness(0,6,0,8);double part=Math.Min(1,item.Current/item.Target);var top=new DockPanel();var buttons=new StackPanel{Orientation=Orientation.Horizontal};
   buttons.Children.Add(IconBtn("plus",()=>{depositGoalId=depositGoalId==item.Id?null:item.Id;RenderSavingsGoals();},"Пополнить",true));buttons.Children.Add(IconBtn("edit",()=>{editingSavingsId=item.Id;goalName.Text=item.Title;current.Text=item.Current.ToString(CultureInfo.InvariantCulture);target.Text=item.Target.ToString(CultureInfo.InvariantCulture);savingsSave.Content="Сохранить";savingsEditor.Visibility=Visibility.Visible;goalName.BringIntoView();goalName.Focus();},"Изменить"));buttons.Children.Add(IconBtn("trash",()=>DeleteGoal(item),"Удалить цель"));DockPanel.SetDock(buttons,Dock.Right);top.Children.Add(buttons);
   var name=OneLine(item.Title);name.ToolTip=item.Title;top.Children.Add(name);body.Children.Add(top);var bar=Bar();bar.Value=part;bar.Margin=new Thickness(0,3,0,5);body.Children.Add(bar);
   var numbers=new DockPanel();var percent=Digits(Math.Floor(part*100)+" %",12,part>=1?"Positive":"Text");DockPanel.SetDock(percent,Dock.Right);numbers.Children.Add(percent);numbers.Children.Add(OneLine(Cash(item.Current)+" из "+Cash(item.Target)+(part>=1?" · накоплено":""),12,"Muted"));body.Children.Add(numbers);
   if(depositGoalId==item.Id){var line=new DockPanel{Margin=new Thickness(0,8,0,0)};var deposit=Input("Сумма пополнения");deposit.Margin=new Thickness(0);Action put=()=>Safe(()=>{double value=Number(deposit,true);depositGoalId=null;AddSavings(item.Id,value);});var ok=Btn("Пополнить",put,true);ok.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(ok,Dock.Right);line.Children.Add(ok);deposit.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;put();}};deposit.Loaded+=(s,e)=>deposit.Focus();line.Children.Add(deposit);body.Children.Add(line);}
   savingsList.Children.Add(ListRow(body));
  }
  Summary();
 }
 void RenderLedger(){
  ledger.Children.Clear();ledgerTotals.Children.Clear();
  if(data.Entries.Count==0)ledger.Children.Add(Note("Операций пока нет."));
  else{DateTime today=DateTime.Today;LedgerTotal("За 7 дней",data.Entries.Where(t=>t.Date>=today.AddDays(-6)));LedgerTotal("С начала месяца",data.Entries.Where(t=>t.Date>=new DateTime(today.Year,today.Month,1)));}
  foreach(var entry in data.Entries.AsEnumerable().Reverse().Take(100)){
   var item=entry;var row=new DockPanel();var remove=IconBtn("trash",()=>DeleteEntry(item),"Удалить операцию");DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);var money=Digits((entry.Income?"+ ":"− ")+Cash(entry.Amount),13,entry.Income?"Positive":"Text");money.Margin=new Thickness(8,0,4,0);DockPanel.SetDock(money,Dock.Right);row.Children.Add(money);
   var date=Text(entry.Date.ToString(entry.Date.Date==DateTime.Today?"HH:mm":"dd.MM"),11,"Muted");date.Width=36;date.Margin=new Thickness(0);date.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(date);var title=OneLine(entry.Title);title.ToolTip=entry.Title+" · "+entry.Date.ToString("dd.MM.yyyy HH:mm");row.Children.Add(title);ledger.Children.Add(ListRow(row));
  }
  if(data.Entries.Count>100)ledger.Children.Add(Note("Показаны последние 100 из "+data.Entries.Count+"."));Summary();
 }
 void LedgerTotal(string label,IEnumerable<Entry> items){
  double income=0,spent=0;foreach(var t in items){if(t.Income)income+=t.Amount;else spent+=t.Amount;}double net=income-spent;var row=new DockPanel();var total=Digits(net==0?Cash(0):Signed(net),13,net>0?"Positive":net<0?"Negative":"Text");DockPanel.SetDock(total,Dock.Right);row.Children.Add(total);row.Children.Add(OneLine(label,13,"Muted"));var line=ListRow(row,30);line.Background=System.Windows.Media.Brushes.Transparent;line.ToolTip="Доход "+Cash(income)+", расход "+Cash(spent);ledgerTotals.Children.Add(line);
 }
 void ClearSavingsEditor(){editingSavingsId=null;if(goalName==null)return;goalName.Text="";current.Text="0";target.Text="";savingsSave.Content="Добавить цель";savingsEditor.Visibility=Visibility.Collapsed;}
 void SaveSavingsGoal(){
  MigrateSavings(data);string title=goalName.Text.Trim();if(title.Length==0||title.Length>120)throw new Exception("Добавь название цели до 120 символов.");double saved=Number(current,false),total=Number(target,true);
  var goal=data.Goals.FirstOrDefault(g=>g.Id==editingSavingsId);bool added=goal==null;if(added){if(data.Goals.Count>=500)throw new Exception("Можно добавить до 500 целей.");goal=new SavingsGoal{Id=Guid.NewGuid().ToString("N")};data.Goals.Add(goal);}
  string oldTitle=goal.Title;double oldCurrent=goal.Current,oldTarget=goal.Target;goal.Title=title;goal.Current=saved;goal.Target=total;if(!TrySave()){if(added)data.Goals.Remove(goal);else{goal.Title=oldTitle;goal.Current=oldCurrent;goal.Target=oldTarget;}return;}ClearSavingsEditor();RenderSavingsGoals();Say(saved>=total?"Цель достигнута!":"Цель сохранена.");
 }
 void AddSavings(string id,double value){
  var goal=data.Goals.FirstOrDefault(g=>g.Id==id);if(goal==null)throw new Exception("Цель больше не существует.");if(Double.IsNaN(value)||Double.IsInfinity(value)||value<=0||goal.Current+value>1e12)throw new Exception("Введи положительную сумму. Максимальный баланс: 1 триллион.");
  double oldCurrent=goal.Current;goal.Current+=value;if(!TrySave()){goal.Current=oldCurrent;return;}if(editingSavingsId==id)current.Text=goal.Current.ToString(CultureInfo.InvariantCulture);RenderSavingsGoals();Say(goal.Current>=goal.Target?"Цель достигнута!":"Накопления пополнены.");
 }
}
