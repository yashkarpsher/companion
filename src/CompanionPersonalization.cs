using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

public partial class Companion {
 public static bool TryAccent(string text,out Color color){
  color=Colors.Transparent;if(text==null)return false;string value=text.Trim();if(value.StartsWith("#"))value=value.Substring(1);
  if(value.Length==3)value=String.Concat(value.Select(c=>new string(c,2)));
  uint number;if(value.Length!=6||!UInt32.TryParse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out number))return false;
  color=Color.FromRgb((byte)(number>>16),(byte)(number>>8),(byte)number);return true;
 }
 static string Hex(Color color){return "#"+color.R.ToString("X2")+color.G.ToString("X2")+color.B.ToString("X2");}
 static Color Mix(Color a,Color b,double amount){return Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*amount),(byte)Math.Round(a.G+(b.G-a.G)*amount),(byte)Math.Round(a.B+(b.B-a.B)*amount));}
 static double Luminance(Color c){Func<byte,double> linear=v=>{double n=v/255.0;return n<=.04045?n/12.92:Math.Pow((n+.055)/1.055,2.4);};return .2126*linear(c.R)+.7152*linear(c.G)+.0722*linear(c.B);}
 static double Contrast(Color a,Color b){double x=Luminance(a),y=Luminance(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
 public static Color ReadableAccent(Color chosen,Color background){for(int i=0;i<=20;i++){Color candidate=Mix(chosen,Colors.White,i/20.0);if(Contrast(candidate,background)>=4.5)return candidate;}return Colors.White;}
 static SolidColorBrush WithAlpha(Color color,byte alpha){color.A=alpha;return new SolidColorBrush(color);}
 static double Hue(Color color){double r=color.R/255.0,g=color.G/255.0,b=color.B/255.0,max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),delta=max-min;if(delta==0)return 0;double h=max==r?(g-b)/delta+(g<b?6:0):max==g?(b-r)/delta+2:(r-g)/delta+4;return h*60;}
 static Color HueColor(double hue){double h=(hue%360)/60,x=1-Math.Abs(h%2-1);double r=0,g=0,b=0;if(h<1){r=1;g=x;}else if(h<2){r=x;g=1;}else if(h<3){g=1;b=x;}else if(h<4){g=x;b=1;}else if(h<5){r=x;b=1;}else{r=1;b=x;}return Color.FromRgb((byte)(55+200*r),(byte)(55+200*g),(byte)(55+200*b));}
 void ScrollMainWheel(object sender,MouseWheelEventArgs e){
  DependencyObject node=e.OriginalSource as DependencyObject;
  while(node!=null){var scroll=node as ScrollViewer;if(scroll!=null&&scroll.ScrollableHeight>0&&((e.Delta<0&&scroll.VerticalOffset<scroll.ScrollableHeight)||(e.Delta>0&&scroll.VerticalOffset>0))){scroll.ScrollToVerticalOffset(scroll.VerticalOffset-e.Delta/120.0*Math.Max(1,SystemParameters.WheelScrollLines)*20);e.Handled=true;return;}
   node=node is Visual||node is System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node);
  }
 }
 void RequestExit(){SetGameInput(false);Close();}
 void ClosingApplication(object sender,CancelEventArgs e){
  if(!exiting){SetGameInput(false);if(data.Timers.Any(t=>t.End>0&&!t.Alerted)&&MessageBox.Show(this,"После полного выхода таймеры не смогут показывать уведомления. Закрыть помощник?","Активные таймеры",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes){e.Cancel=true;return;}exiting=true;}
  FlushNote();if(!compact&&WindowState==WindowState.Normal){normalWidth=Width;normalHeight=Height;}data.WindowWidth=normalWidth;data.WindowHeight=normalHeight;CommitArcadeScore();Save();
 }
}
