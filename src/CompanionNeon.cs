using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Цвета окна и картинка на фоне. Всё выводится из одного выбранного цвета: ровные тёмные
// поверхности, без градиентов и свечения.
public partial class Companion {
 BitmapImage scenicBitmap;
 void Build(){BuildDashboard();}
 void Theme(){ApplyPalette();ApplyMiniTransparency();}
 void Summary(){TickToday();}
 // Новый вид - ровный фон. Встроенная картинка один раз выключается, своя остаётся.
 void MigrateNeonPreferences(){if(data.FlatLook==true)return;data.FlatLook=true;data.ScenicWallpaper=false;}
 void UpdateNeonClip(){UpdateWallpaperTransform();double radius=compact?7:9;if(root.ActualWidth>0&&root.ActualHeight>0)root.Clip=new RectangleGeometry(new Rect(0,0,root.ActualWidth,root.ActualHeight),radius,radius);}
 void ApplyPalette(){
  Color seed;if(!TryAccent(data.AccentColor,out seed))seed=Color.FromRgb(187,112,255);
  Color bg=Mix(seed,Color.FromRgb(16,16,20),.96),field=Mix(Mix(bg,seed,.06),Colors.White,.045),accent=ReadableAccent(seed,bg);
  byte alpha=(byte)Math.Round(data.Density*255),over=(byte)Math.Min(255,alpha+20),popup=data.Density>=1?(byte)255:(byte)245;
  Resources["Bg"]=WithAlpha(bg,alpha);Resources["NavBg"]=WithAlpha(Mix(bg,Colors.Black,.22),alpha);Resources["Panel"]=WithAlpha(Mix(bg,field,.5),over);Resources["Field"]=WithAlpha(field,over);
  Resources["DockBg"]=WithAlpha(Mix(bg,field,.35),popup);Resources["Line"]=WithAlpha(Mix(field,Colors.White,.06),255);Resources["FrameLine"]=WithAlpha(Mix(field,Colors.White,.1),255);Resources["SelectedTab"]=Resources["Field"];
  Resources["Text"]=Brush("#F4F1F8");Resources["Muted"]=WithAlpha(Mix(Mix(bg,Colors.White,.62),seed,.1),255);
  Resources["Accent"]=Resources["AccentFill"]=WithAlpha(accent,255);Resources["AccentLine"]=WithAlpha(accent,150);Resources["AccentText"]=Brush("#160F22");Resources["Selection"]=WithAlpha(seed,110);
  Resources["Positive"]=Brush("#6FD3A0");Resources["Negative"]=Brush("#F08C8C");
  Resources["ScrollThumb"]=WithAlpha(Mix(field,Colors.White,.16),255);Resources["ScrollTrack"]=WithAlpha(Mix(field,Colors.White,.06),255);
 }
 void ApplyScenicWallpaper(){
  if(data.ScenicWallpaper!=true)return;
  if(scenicBitmap==null){using(var stream=GetType().Assembly.GetManifestResourceStream("CompanionNeonWallpaper")){if(stream==null)return;var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=1600;image.StreamSource=stream;image.EndInit();image.Freeze();scenicBitmap=image;}}
  wallpaper.Source=scenicBitmap;
 }
}
