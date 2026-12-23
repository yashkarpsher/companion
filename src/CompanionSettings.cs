using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Настройки: четыре группы вместо одной длинной страницы.
public partial class Companion {
 TextBox accentHex;Border accentPreview;Slider accentHue,densitySlider,wallpaperBright;StackPanel wallpaperOptions;CheckBox topCheck,soundCheck;bool syncingPalette;
 void DesignTab(){
  var bodies=new[]{Stack(),Stack(),Stack(),Stack()};string[] names={"Вид","Игра и клавиши","Общее","О программе"};
  PaletteSettings(bodies[0]);BackgroundSettings(bodies[0]);GameSettings(bodies[1]);CommonSettings(bodies[2]);UpdateSettings(bodies[3]);HelpSettings(bodies[3]);
  var page=new Grid{Visibility=Visibility.Collapsed};page.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});page.RowDefinitions.Add(new RowDefinition());
  var chips=new WrapPanel{Margin=new Thickness(0,0,0,8)};page.Children.Add(chips);var scroll=PageScroll(bodies[0]);Grid.SetRow(scroll,1);page.Children.Add(scroll);var buttons=new List<Button>();
  Action<int> choose=null;choose=index=>{scroll.Content=bodies[index];scroll.ScrollToTop();for(int i=0;i<buttons.Count;i++){Resource(buttons[i],Control.BackgroundProperty,i==index?"AccentFill":"Field");Resource(buttons[i],Control.ForegroundProperty,i==index?"AccentText":"Text");}};
  for(int i=0;i<names.Length;i++){int index=i;var chip=Btn(names[i],()=>choose(index));chip.MinHeight=30;chip.Padding=new Thickness(12,4,12,4);buttons.Add(chip);chips.Children.Add(chip);}
  choose(0);settingsPage=page;workspacePages.Children.Add(page);
 }
 TextBlock Section(string title,bool first=false){var t=Heading(title);t.Margin=new Thickness(0,first?0:18,0,8);return t;}
 CheckBox Check(string text,bool value,Action<bool> changed){var box=new CheckBox{Content=text,IsChecked=value,Margin=new Thickness(0,0,0,10)};Resource(box,Control.ForegroundProperty,"Text");OnCheck(box,changed);return box;}
 // Подпись слева, поле или ползунок справа.
 Grid SettingRow(string label,UIElement control){var row=new Grid{Margin=new Thickness(0,0,0,8)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MaxWidth=210});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.4,GridUnitType.Star),MaxWidth=300});var t=Text(label,13);t.Margin=new Thickness(0,7,12,0);t.FontWeight=FontWeights.Normal;row.Children.Add(t);Grid.SetColumn(control,1);row.Children.Add(control);return row;}
 Slider SettingSlider(StackPanel body,string title,double min,double max,double value){var slider=new Slider{Minimum=min,Maximum=max,Value=value,LargeChange=(max-min)/10,SmallChange=(max-min)/50};AutomationProperties.SetName(slider,title);var part=new DockPanel();var amount=Digits("",12,"Muted");amount.Width=42;amount.TextAlignment=TextAlignment.Right;DockPanel.SetDock(amount,Dock.Right);part.Children.Add(amount);part.Children.Add(slider);Action show=()=>amount.Text=Math.Round((slider.Value-(min<0?0:0))/max*100)+" %";slider.ValueChanged+=(s,e)=>show();show();body.Children.Add(SettingRow(title,part));return slider;}

 // ---- Вид ----
 void PaletteSettings(StackPanel body){
  body.Children.Add(Section("Цвет",true));var presets=new WrapPanel{Margin=new Thickness(0,0,0,4)};
  foreach(string preset in new[]{"#BB70FF","#9D8BFF","#9EC7FF","#58D6AF","#FFC85C","#FF8B5E","#EE657A","#F99CDE","#C7CDD4"}){string selected=preset;Color color;TryAccent(preset,out color);var swatch=Btn("",()=>SetAccent(selected));swatch.Width=28;swatch.Height=28;swatch.MinHeight=28;swatch.Padding=new Thickness(0);swatch.Background=new SolidColorBrush(color);swatch.ToolTip=preset;AutomationProperties.SetName(swatch,"Цвет "+preset);presets.Children.Add(swatch);}body.Children.Add(presets);
  var hue=Stack();var rainbow=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};string[] stops={"#FF3737","#FFFF37","#37FF37","#37FFFF","#3737FF","#FF37FF","#FF3737"};for(int i=0;i<stops.Length;i++)rainbow.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(stops[i]),i/6.0));
  accentHue=new Slider{Minimum=0,Maximum=360};AutomationProperties.SetName(accentHue,"Оттенок");hue.Children.Add(accentHue);hue.Children.Add(new Border{Height=4,CornerRadius=new CornerRadius(2),Background=rainbow});body.Children.Add(SettingRow("Оттенок",hue));
  accentHue.ValueChanged+=(s,e)=>{if(syncingPalette)return;Color color=HueColor(e.NewValue);data.AccentColor=Hex(color);Theme();accentHex.Text=data.AccentColor;accentPreview.Background=new SolidColorBrush(color);if(ready)SaveSoon();};
  var code=new DockPanel();accentPreview=new Border{Width=34,Height=34,CornerRadius=new CornerRadius(7),Margin=new Thickness(0,0,8,0)};code.Children.Add(accentPreview);var apply=Btn("ОК",()=>Safe(()=>SetAccent(accentHex.Text)));apply.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(apply,Dock.Right);code.Children.Add(apply);
  accentHex=Input("HEX-код цвета");accentHex.Margin=new Thickness(0);accentHex.MaxLength=7;accentHex.ToolTip="Например #7C8CFF или #7CF";accentHex.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){Safe(()=>SetAccent(accentHex.Text));e.Handled=true;}};code.Children.Add(accentHex);body.Children.Add(SettingRow("Свой цвет",code));
  body.Children.Add(Btn("Вернуть обычный цвет",()=>{data.Theme="strict";data.AccentColor=null;Theme();Save();SyncPaletteEditor();}));((Button)body.Children[body.Children.Count-1]).HorizontalAlignment=HorizontalAlignment.Left;SyncPaletteEditor();
 }
 void SetAccent(string value){Color color;if(!TryAccent(value,out color))throw new ArgumentException("Введите HEX-код: #RRGGBB, например #7C8CFF.");data.AccentColor=Hex(color);Theme();Save();SyncPaletteEditor();}
 void SyncPaletteEditor(){if(accentHex==null)return;Color chosen;if(!TryAccent(data.AccentColor,out chosen))TryAccent("#BB70FF",out chosen);syncingPalette=true;accentHex.Text=Hex(chosen);accentPreview.Background=new SolidColorBrush(chosen);accentHue.Value=Hue(chosen);syncingPalette=false;}
 void BackgroundSettings(StackPanel body){
  body.Children.Add(Section("Окно"));densitySlider=SettingSlider(body,"Непрозрачность",.2,1,data.Density);densitySlider.ToolTip="Вправо до конца - окно полностью непрозрачное";densitySlider.ValueChanged+=(s,e)=>{data.Density=densitySlider.Value;Theme();if(ready)SaveSoon();};
  var size=Btn("Обычный размер окна",()=>{if(compact)return;Width=DefaultWidth;Height=DefaultHeight;});size.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(size);
  body.Children.Add(Section("Картинка на фоне"));var buttons=new WrapPanel();buttons.Children.Add(Btn("Выбрать свою",()=>Safe(ChooseWallpaper)));buttons.Children.Add(Btn("Город с котиком",()=>{data.Wallpaper="";data.ScenicWallpaper=true;ApplyWallpaper();Save();}));buttons.Children.Add(Btn("Без картинки",()=>{data.Wallpaper="";data.ScenicWallpaper=false;ApplyWallpaper();Save();}));body.Children.Add(buttons);
  wallpaperOptions=Stack();wallpaperBright=SettingSlider(wallpaperOptions,"Яркость картинки",0,.5,data.WallpaperOpacity);wallpaperBright.ValueChanged+=(s,e)=>{data.WallpaperOpacity=wallpaperBright.Value;wallpaper.Opacity=data.WallpaperOpacity;if(ready)SaveSoon();};WallpaperPlacementSettings(wallpaperOptions);body.Children.Add(wallpaperOptions);
 }

 // ---- Игра и клавиши ----
 void GameSettings(StackPanel body){
  body.Children.Add(Section("Горячие клавиши",true));body.Children.Add(Note("Щёлкни по полю и нажми новое сочетание. Оно применится сразу."));
  showKeyEditor=HotkeyRow(body,"Показать или скрыть окно","Клавиши показа окна",17);inputKeyEditor=HotkeyRow(body,"Мышь: игра или окна","Клавиши управления мышью",18);priceKeyEditor=HotkeyRow(body,"Цена с экрана","Клавиши проверки цены",20);quickKeyEditor=HotkeyRow(body,"Быстрая заметка","Клавиши быстрой заметки",19);
  body.Children.Add(new WrapPanel{Children={Btn("Вернуть стандартные",()=>Safe(()=>{if(ShowBinding.ToString()=="Ctrl+Shift+G")ChangeHotkey(17,"Ctrl+Alt+Shift+F12");ChangeHotkey(18,"Ctrl+Shift+G");ChangeHotkey(17,"Ctrl+Shift+M");showKeyEditor.Text=ShowBinding.ToString();inputKeyEditor.Text=InputBinding.ToString();})),Btn("Открыть быструю заметку",OpenQuickNote)}});
  body.Children.Add(Section("Поверх игры"));topCheck=Check("Держать окно поверх остальных",data.Top,on=>{data.Top=on;Topmost=on;Save();});body.Children.Add(topCheck);
  body.Children.Add(Check("Прятать курсор над окнами Companion в режиме игры",data.HideCursorInGame??true,on=>{data.HideCursorInGame=on;Save();}));
  body.Children.Add(Note("В режиме игры мышь проходит сквозь окна помощника и браузера в игру. В самой игре включи «Оконный» режим или «Окно без рамки»."));
  body.Children.Add(new WrapPanel{Children={Btn("Включить режим игры",()=>Safe(()=>SetGameInput(true)),true),Btn("Выровнять виджеты",ArrangeWidgets)}});
 }
 TextBox HotkeyRow(StackPanel body,string label,string name,int id){var editor=HotkeyEditor(name,id);editor.Margin=new Thickness(0);var holder=Stack();holder.Children.Add(editor);body.Children.Add(SettingRow(label,holder));return editor;}

 // ---- Общее ----
 void CommonSettings(StackPanel body){
  body.Children.Add(Section("Таймеры",true));soundCheck=Check("Звук, когда таймер закончился",data.Sound,on=>{data.Sound=on;Save();});body.Children.Add(soundCheck);
  var test=Btn("Проверить уведомление",()=>Notify("Таймер завершён. Всё работает!"));test.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(test);
  body.Children.Add(Note("Кнопка «−» прячет окно к часам, и таймеры идут дальше. После полного выхода уведомлений не будет."));
  body.Children.Add(Section("Резервная копия"));body.Children.Add(new WrapPanel{Children={Btn("Сохранить копию",()=>Safe(Export)),Btn("Восстановить из копии",()=>Safe(Import))}});
  body.Children.Add(Section("Разделы"));var reset=Btn("Вернуть обычный порядок",()=>{data.SectionOrder=null;ApplySectionOrder();Save();});reset.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(Note("Значки слева можно перетаскивать мышью."));body.Children.Add(reset);
 }
 // ---- О программе ----
 void HelpSettings(StackPanel body){body.Children.Add(Section("Справка"));body.Children.Add(new WrapPanel{Children={Btn("Пройти обучение",OpenTutorial),Btn("О программе",OpenAbout),Btn("О создателе",OpenCreator)}});}
 // После восстановления копии показываем её значения.
 void SyncSettings(){SyncPaletteEditor();densitySlider.Value=data.Density;wallpaperBright.Value=data.WallpaperOpacity;topCheck.IsChecked=data.Top;soundCheck.IsChecked=data.Sound;SyncWallpaperPlacement();}
}
