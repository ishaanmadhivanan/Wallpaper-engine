using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Prepares the user's own background: scaled to fill the scene, cropped to its shape, no finer than the display.
static class Picture{
 public static void Check(string file){using(var s=File.OpenRead(file))if(BitmapDecoder.Create(s,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0].PixelWidth<1)throw new InvalidDataException();}
 public static byte[] Load(string file,double sceneWide,double sceneHigh,double scale,bool packed,out int wide,out int high){
 double shrink=Math.Min(1,scale*1.05);wide=Math.Max(4,(int)(sceneWide*shrink)/4*4);high=Math.Max(4,(int)(sceneHigh*shrink)/4*4);
 int w,h;using(var s=File.OpenRead(file)){var f=BitmapDecoder.Create(s,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];w=f.PixelWidth;h=f.PixelHeight;}
 double cover=Math.Max(wide/(double)w,high/(double)h);int dw=Math.Max(wide,(int)Math.Ceiling(w*cover)),dh=Math.Max(high,(int)Math.Ceiling(h*cover));
 var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.CreateOptions=BitmapCreateOptions.IgnoreImageCache;b.DecodePixelWidth=dw;b.DecodePixelHeight=dh;b.UriSource=new Uri(file);b.EndInit();
 var flat=new FormatConvertedBitmap(b,PixelFormats.Bgr32,null,0);flat.Freeze();
 var pixels=new int[wide*high];flat.CopyPixels(new Int32Rect((dw-wide)/2,(dh-high)/2,wide,high),pixels,wide*4,0);
 for(int i=0;i<pixels.Length;i++)pixels[i]|=unchecked((int)0xff000000);
 var data=new byte[packed?wide*high:wide*high*4];
 if(!packed){Buffer.BlockCopy(pixels,0,data,0,data.Length);return data;}
 int across=wide;Parallel.For(0,high/4,y=>{for(int x=0;x<across;x+=4)Bc7.Encode(pixels,y*4*across+x,across,data,y*across*4+x*4);});
 return data;
 }
}
