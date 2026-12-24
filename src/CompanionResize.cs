using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

// Окна без рамки Windows: размер меняется за любой край и угол.
// Правый нижний угол самый большой, остальные узкие, чтобы не закрывать кнопки.
// Окно может сузить угол (cornerHeight): 0 - тянуть только за саму рамку.
public static class CompanionResize {
 public const double Edge=6,Corner=28;
 public static void Attach(Window window,Func<double> cornerHeight=null){
  window.SourceInitialized+=(s,e)=>{var source=HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);if(source==null)return;
   source.AddHook((IntPtr hwnd,int message,IntPtr w,IntPtr l,ref bool handled)=>{
    if(message!=0x84||handled||window.WindowState!=WindowState.Normal||(window.ResizeMode!=ResizeMode.CanResize&&window.ResizeMode!=ResizeMode.CanResizeWithGrip))return IntPtr.Zero;
    long packed=l.ToInt64();Point at;try{at=window.PointFromScreen(new Point((short)(packed&0xFFFF),(short)((packed>>16)&0xFFFF)));}catch(InvalidOperationException){return IntPtr.Zero;}
    int zone=Zone(at,window.ActualWidth,window.ActualHeight,cornerHeight==null?Corner:cornerHeight());if(zone==0)return IntPtr.Zero;handled=true;return new IntPtr(zone);
   });};
 }
 // Коды Windows: 10 лево, 11 право, 12 верх, 13 лево-верх, 14 право-верх, 15 низ, 16 лево-низ, 17 право-низ.
 public static int Zone(Point at,double width,double height,double cornerHeight=Corner){
  if(at.X<0||at.Y<0||at.X>width||at.Y>height)return 0;
  double corner=Math.Min(Corner,Math.Min(width,height)/3),right=width-at.X,bottom=height-at.Y;
  if(right<=corner&&bottom<=corner&&(right<=Edge||bottom<=Math.Max(Edge,cornerHeight)))return 17;
  bool l=at.X<Edge,r=right<=Edge,t=at.Y<Edge,b=bottom<=Edge;if(!l&&!r&&!t&&!b)return 0;
  bool nearLeft=at.X<corner,nearRight=right<=corner,nearTop=at.Y<corner,nearBottom=bottom<=corner;
  if(nearLeft&&nearTop)return 13;if(nearRight&&nearTop)return 14;if(nearLeft&&nearBottom)return 16;
  return l?10:r?11:t?12:15;
 }
}