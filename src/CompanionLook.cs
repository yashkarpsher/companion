using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

// Значок из тонких линий на сетке 24×24. Толщина линии одинакова при любом размере.
public sealed class CompanionGlyph : FrameworkElement {
 public static readonly DependencyProperty InkProperty=DependencyProperty.Register("Ink",typeof(Brush),typeof(CompanionGlyph),new FrameworkPropertyMetadata(Brushes.Gray,FrameworkPropertyMetadataOptions.AffectsRender));
 public static readonly DependencyProperty KindProperty=DependencyProperty.Register("Kind",typeof(string),typeof(CompanionGlyph),new FrameworkPropertyMetadata("",FrameworkPropertyMetadataOptions.AffectsRender));
 public string Kind{get{return (string)GetValue(KindProperty);}set{SetValue(KindProperty,value);}}
 static readonly Dictionary<string,string> shapes=new Dictionary<string,string>{
  {"home","M4 11 L12 4 L20 11 V20 H4 Z"},
  {"price","M4 12 V4 H12 L20 12 L12 20 Z M8.5 7.5 A1 1 0 1 1 8.49 7.5"},
  {"clock","M12 4 A8 8 0 1 1 11.99 4 M12 7.5 V12 L15 14"},
  {"check","M7 4 H17 A3 3 0 0 1 20 7 V17 A3 3 0 0 1 17 20 H7 A3 3 0 0 1 4 17 V7 A3 3 0 0 1 7 4 Z M8 12 L11 15 L16 9"},
  {"notes","M6 4 H18 V20 H6 Z M9 9 H15 M9 13 H15"},
  {"finance","M5 19 V13 M12 19 V5 M19 19 V10"},
  {"calculator","M7 3 H17 A2 2 0 0 1 19 5 V19 A2 2 0 0 1 17 21 H7 A2 2 0 0 1 5 19 V5 A2 2 0 0 1 7 3 Z M8 7.5 H16 M8 12 H9 M12 12 H13 M16 12 H16.1 M8 16 H9 M12 16 H13 M16 16 H16.1"},
  {"globe","M12 4 A8 8 0 1 1 11.99 4 M4 12 H20 M12 4 C17 9 17 15 12 20 M12 4 C7 9 7 15 12 20"},
  {"game","M8 8 H16 A5 5 0 0 1 16 18 H8 A5 5 0 0 1 8 8 Z M8 11 V15 M6 13 H10 M15.5 12 H15.6 M17.5 14.5 H17.6"},
  {"settings","M4 8 H13 M17 8 H20 M4 16 H7 M11 16 H20 M15 6 A2 2 0 1 1 14.99 6 M9 14 A2 2 0 1 1 8.99 14"},
  {"snip","M4 8 V4 H8 M16 4 H20 V8 M20 16 V20 H16 M8 20 H4 V16"},
  {"search","M11 5 A6 6 0 1 1 10.99 5 M15.5 15.5 L20 20"},
  {"plus","M12 5 V19 M5 12 H19"},
  {"close","M7 7 L17 17 M17 7 L7 17"},
  {"minus","M6 12 H18"},
  {"mini","M6 5 H18 A2 2 0 0 1 20 7 V17 A2 2 0 0 1 18 19 H6 A2 2 0 0 1 4 17 V7 A2 2 0 0 1 6 5 Z M12 13 H17 V16 H12 Z"},
  {"expand","M13 5 H19 V11 M19 5 L13 11 M11 19 H5 V13 M5 19 L11 13"},
  {"more","M6 12 H6.1 M12 12 H12.1 M18 12 H18.1"},
  {"pause","M9 6 V18 M15 6 V18"},
  {"play","M8 5.5 L18 12 L8 18.5 Z"},
  {"restart","M5 5 V9.5 H9.5 M5.3 9.3 A8 8 0 1 1 4 13"},
  {"widget","M5 6 H15 V14 H5 Z M9 18 H19 V10"},
  {"edit","M5 19 V15.5 L15.5 5 L19 8.5 L8.5 19 Z M13 7.5 L16.5 11"},
  {"trash","M5 7 H19 M9.5 7 V4.5 H14.5 V7 M7 7 L8 20 H16 L17 7"},
  {"coins","M12 4 A8 8 0 1 1 11.99 4 M14.5 9 C13 7.5 9.5 8 9.5 10 C9.5 12.5 14.5 11.5 14.5 14 C14.5 16 11 16.5 9.5 15 M12 6.5 V17.5"},
  {"bell","M6 16 V11 A6 6 0 0 1 18 11 V16 L19.5 18 H4.5 Z M10 20.5 H14"},
  {"exit","M13 4 H5 V20 H13 M10 12 H20 M16.5 8.5 L20 12 L16.5 15.5"},
  {"back","M19 12 H5 M11 6 L5 12 L11 18"},
  {"star","M12 4 L14.4 9.2 L20 9.9 L15.9 13.7 L17 19.3 L12 16.6 L7 19.3 L8.1 13.7 L4 9.9 L9.6 9.2 Z"},
  {"starred","M12 4 L14.4 9.2 L20 9.9 L15.9 13.7 L17 19.3 L12 16.6 L7 19.3 L8.1 13.7 L4 9.9 L9.6 9.2 Z"},
  {"chevron","M7 10 L12 15 L17 10"}
 };
 static readonly Dictionary<string,Geometry> ready=new Dictionary<string,Geometry>();
 static Geometry Shape(string kind){Geometry g;if(ready.TryGetValue(kind,out g))return g;string text;g=Geometry.Parse(shapes.TryGetValue(kind,out text)?text:shapes["more"]);g.Freeze();return ready[kind]=g;}
 public CompanionGlyph(string kind,double size){Kind=kind;Width=Height=size;VerticalAlignment=VerticalAlignment.Center;HorizontalAlignment=HorizontalAlignment.Center;IsHitTestVisible=false;SetResourceReference(InkProperty,"Text");}
 protected override void OnRender(DrawingContext d){
  double scale=Math.Min(ActualWidth,ActualHeight)/24;if(scale<=0)return;var pen=new Pen((Brush)GetValue(InkProperty),1.5/scale){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
  d.PushTransform(new ScaleTransform(scale,scale));d.DrawGeometry(Kind=="play"||Kind=="starred"?pen.Brush:null,pen,Shape(Kind));d.Pop();
 }
}

// Общие детали компактного вида: строки, заголовки, кнопки-значки, поле поиска, две колонки.
public partial class Companion {
 CompanionGlyph DashboardIcon(string kind,double size=18){return new CompanionGlyph(kind,size);}
 CompanionGlyph Glyph(string kind,double size,string color){var g=new CompanionGlyph(kind,size);Resource(g,CompanionGlyph.InkProperty,color);return g;}
 TextBlock Bold(string text,double size=13,string color="Text"){var t=Text(text,size,color);t.FontWeight=FontWeights.SemiBold;t.Margin=new Thickness(0);t.VerticalAlignment=VerticalAlignment.Center;return t;}
 TextBlock OneLine(string text,double size=13,string color="Text"){var t=Text(text,size,color);t.FontWeight=FontWeights.Normal;t.Margin=new Thickness(0);t.VerticalAlignment=VerticalAlignment.Center;t.TextWrapping=TextWrapping.NoWrap;t.TextTrimming=TextTrimming.CharacterEllipsis;return t;}
 TextBlock Digits(string text,double size=13,string color="Text"){var t=Bold(text,size,color);t.TextWrapping=TextWrapping.NoWrap;Typography.SetNumeralAlignment(t,FontNumeralAlignment.Tabular);return t;}
 TextBlock Heading(string text){var t=Bold(text,14);t.Margin=new Thickness(0,0,0,6);t.HorizontalAlignment=HorizontalAlignment.Left;return t;}
 TextBlock Note(string text){var t=Text(text,12,"Muted");t.LineHeight=17;return t;}

 // Строка списка: тонкая линия снизу вместо карточки.
 Border ListRow(UIElement child,double height=34){var b=new Border{Child=child,MinHeight=height,BorderThickness=new Thickness(0,0,0,1)};Resource(b,Border.BorderBrushProperty,"Line");return b;}
 Button IconBtn(string kind,Action action,string hint,bool accent=false){
  var b=Btn("",action);b.Content=Glyph(kind,16,accent?"Accent":"Muted");b.Width=28;b.Height=28;b.MinHeight=28;b.Padding=new Thickness(0);b.Margin=new Thickness(0);b.Background=Brushes.Transparent;Resource(b,Control.TemplateProperty,"QuietButton");b.ToolTip=hint;b.VerticalAlignment=VerticalAlignment.Center;AutomationProperties.SetName(b,hint);return b;
 }
 void SetIcon(Button b,string kind,string hint){var g=b.Content as CompanionGlyph;if(g==null||g.Kind==kind)return;g.Kind=kind;b.ToolTip=hint;AutomationProperties.SetName(b,hint);}
 Button IconTextBtn(string kind,string text,Action action,bool accent=false){
  var b=Btn("",action,accent);var line=Row(Glyph(kind,16,accent?"AccentText":"Text"));var label=new TextBlock{Text=text,Margin=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center};line.Children.Add(label);b.Content=line;AutomationProperties.SetName(b,text);return b;
 }
 // Надпись, по которой можно щёлкнуть.
 Button LinkBtn(UIElement content,Action action,string name){var b=new Button{Content=content,Template=PlainButton(),Cursor=Cursors.Hand,BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch};b.Click+=(s,e)=>action();AutomationProperties.SetName(b,name);return b;}
 DockPanel HeadLine(string title,TextBlock extra,Action add,string hint){
  var line=new DockPanel{Margin=new Thickness(0,0,0,2),MinHeight=28};if(add!=null){var plus=IconBtn("plus",add,hint,true);DockPanel.SetDock(plus,Dock.Right);line.Children.Add(plus);}
  line.Children.Add(Bold(title,14));if(extra!=null){extra.Margin=new Thickness(8,0,0,0);line.Children.Add(extra);}return line;
 }
 // Срабатывает и от мыши, и от клавиатуры, и от экранного диктора.
 void OnCheck(CheckBox box,Action<bool> changed){box.Checked+=(s,e)=>changed(true);box.Unchecked+=(s,e)=>changed(false);}
 ProgressBar Bar(){return new ProgressBar{Minimum=0,Maximum=1,VerticalAlignment=VerticalAlignment.Center};}
 // Поле с лупой слева.
 Grid SearchField(string hint,out TextBox box){
  var grid=new Grid();box=Input(hint);box.Padding=new Thickness(34,7,10,7);box.Margin=new Thickness(0);grid.Children.Add(box);var lens=Glyph("search",17,"Muted");lens.HorizontalAlignment=HorizontalAlignment.Left;lens.Margin=new Thickness(11,0,0,0);grid.Children.Add(lens);return grid;
 }
 // Две колонки, которые в узком окне встают друг под другом.
 Grid TwoColumns(FrameworkElement first,FrameworkElement second,double breakAt,GridLength left,GridLength right,double gap,Action<bool> changed=null){
  var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  grid.Children.Add(first);grid.Children.Add(second);bool? last=null;
  Action<double> fit=width=>{bool wide=width>=breakAt;if(last==wide)return;last=wide;
   grid.ColumnDefinitions[0].Width=wide?left:new GridLength(1,GridUnitType.Star);grid.ColumnDefinitions[1].Width=wide?right:new GridLength(0);
   Grid.SetColumn(second,wide?1:0);Grid.SetRow(second,wide?0:1);second.Margin=wide?new Thickness(gap,0,0,0):new Thickness(0,16,0,0);if(changed!=null)changed(wide);};
  fit(0);grid.SizeChanged+=(s,e)=>{if(e.WidthChanged)fit(e.NewSize.Width);};return grid;
 }
}
