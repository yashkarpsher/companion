using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public partial class Companion {
 void InstallGameCovers(){
  string[] keys={"flight","runner","durak","blackjack","svin"};
  for(int i=0;i<gameButtons.Count;i++){
   var button=gameButtons[i];var text=button.Content as StackPanel;if(text==null)continue;
   button.Content=null;var card=new StackPanel();string coverKey=keys[i];var image=new Image{Stretch=Stretch.UniformToFill,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch};System.Windows.Automation.AutomationProperties.SetName(image,"Иллюстрация мини-игры: "+coverKey);
   image.IsVisibleChanged+=(sender,args)=>{if(image.IsVisible&&image.Source==null){using(var stream=GetType().Assembly.GetManifestResourceStream("GameCover."+coverKey)){if(stream==null)throw new InvalidDataException("Нет обложки: "+coverKey);var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=720;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();image.Source=bitmap;}}else if(!image.IsVisible)image.Source=null;};
   var cover=new Border{Height=92,Margin=new Thickness(0),Child=image,ClipToBounds=true};cover.SizeChanged+=(s,e)=>{var b=(Border)s;b.Clip=new RectangleGeometry(new Rect(0,0,Math.Max(0,b.ActualWidth),Math.Max(0,b.ActualHeight)),8,8);};card.Children.Add(cover);
   text.Margin=new Thickness(10,8,10,2);foreach(var child in text.Children){var label=child as TextBlock;if(label!=null)label.TextWrapping=TextWrapping.Wrap;}card.Children.Add(text);button.Content=card;button.Padding=new Thickness(0);button.MinHeight=0;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   button.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='card' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8'><ContentPresenter HorizontalAlignment='Stretch' VerticalAlignment='Stretch'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='card' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='card' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='card' Property='Opacity' Value='.8'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
  }
 }
}
