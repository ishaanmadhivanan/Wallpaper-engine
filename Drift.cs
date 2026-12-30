using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using F=System.Windows.Forms;
using D=System.Drawing;
using System.Reflection;
using System.Windows.Markup;
using System.Linq;
using System.Threading;
using Path=System.IO.Path;

class Vista:FrameworkElement {
 public static string[] names={"Moonrise","Apricot dusk","Polar tide","Lonely Cat"};
 public static string[] palettes={"10102E 514691 E5A2BC FFF5DB 674C8C 3F356F 242049 10112F","3B3058 DD6674 FFCA85 FFE7A9 B55663 813E5B 472C4E 201C36","071632 127286 8CFFCB CCFFF3 33828F 215275 163853 081E37","041216 155348 47EDAC B7FFDD 0B584C 215275 163853 081E37"};
 public Brush[] c;
 DispatcherTimer tick=new DispatcherTimer(DispatcherPriority.Background);
 double t;
 CatPond pond; public Vista(int n){if(n==3)pond=new CatPond();
 c=palettes[n].Split(' ').Select(x=>(Brush)new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+x))).ToArray();
 tick.Interval=TimeSpan.FromMilliseconds(100);tick.Tick+=delegate{t+=tick.Interval.TotalSeconds;InvalidateVisual();};
 }
 public bool Animating{get{return running||tick.IsEnabled;}} public static int Rate=10;
 bool running;TimeSpan last=TimeSpan.MinValue;
 void DrawFrame(object sender,EventArgs e){
 var now=((RenderingEventArgs)e).RenderingTime;
 if(last!=TimeSpan.MinValue){
 double elapsed=(now-last).TotalSeconds;
 if(elapsed>=0&&elapsed+.0006<1.0/Rate)return;
 t+=Math.Max(0,Math.Min(.2,elapsed));
 }
 last=now;InvalidateVisual();
 }
 public void Run(bool on){
 if(!on){tick.Stop();if(running)CompositionTarget.Rendering-=DrawFrame;running=false;last=TimeSpan.MinValue;return;}
 if(Rate<=30){
 if(running){CompositionTarget.Rendering-=DrawFrame;running=false;}
 var interval=TimeSpan.FromMilliseconds(1000.0/Rate);
 if(tick.Interval!=interval)tick.Interval=interval;if(!tick.IsEnabled)tick.Start();
 }else if(!running){tick.Stop();last=TimeSpan.MinValue;CompositionTarget.Rendering+=DrawFrame;running=true;}
 }

 protected override void OnRender(DrawingContext d){
 double w=ActualWidth,h=ActualHeight;if(w*h==0)return;if(pond!=null){pond.Draw(d,w,h,t,Animating);return;}
 Func<int,Color> col=i=>((SolidColorBrush)c[i]).Color;
 var sky=new LinearGradientBrush(col(0),col(2),90);sky.GradientStops.Add(new GradientStop(col(1),.43));
 d.DrawRectangle(sky,null,new Rect(0,0,w,h));
 var rand=new Random(71);
 for(int i=0;i<115;i++){
 double x=rand.NextDouble(),y=rand.NextDouble()*.54,r=h*(.00065+.0011*rand.NextDouble());
 d.PushOpacity(.52+.43*Math.Sin(t*1.5+i));d.DrawEllipse(c[3],null,new Point(w*x,h*y),r,r);d.Pop();}
 double s=Math.Min(w,h),mx=w*.66,my=h*(.355+.018*Math.Sin(t*.28));
 var glow=new RadialGradientBrush(col(3),Color.FromArgb(0,col(3).R,col(3).G,col(3).B));
 d.PushOpacity(.43);d.DrawEllipse(glow,null,new Point(mx,my),s*.32,s*.32);d.Pop();
 d.DrawEllipse(c[3],null,new Point(mx,my),s*.093,s*.093);
 for(int j=0;j<4;j++){
 var g=new StreamGeometry();
 using(var a=g.Open()){
 a.BeginFigure(new Point(0,h),true,true);
 for(int i=0;i<=200;i++){
 double x=i/200.0,z=x*10+4*j+t*(.022+.009*j);
 double y=.54+.118*j+.085*Math.Sin(z)+.037*Math.Sin(2.6*z+2)+.015*Math.Sin(z*6)+.006*Math.Sin(z*19);
 a.LineTo(new Point(x*w,y*h),true,false);}
 a.LineTo(new Point(w,h),true,false);}
 d.DrawGeometry(c[4+j],null,g);}
 for(int i=0;i<32;i++){
 double x=(rand.NextDouble()+t*.009)%1,y=.7+.25*rand.NextDouble()+.05*Math.Sin(t*.55+i);
 d.PushOpacity(.45+.44*Math.Sin(t+i));d.DrawEllipse(c[3],null,new Point(x*w,y*h),s*.002,s*.002);d.Pop();}
 }
}
class Player:Grid,IDisposable{
 public Gpu gpu; public Package package; public Pane pane; Vista scene; Movie movie; Image image; D.Image gif; DispatcherTimer timer;int frame,count;byte[] delays;
 // Kind of file. Desktop media goes through Flat and Reel. The WPF controls serve the preview and are the fallback.
 public readonly bool Media,Video;bool picture,animated;
 Flat flat;public Reel.View reel;VideoPane video;D.Bitmap canvas;D.Rectangle place;WriteableBitmap surface;Stretch fit=Stretch.UniformToFill;
 readonly Action<Player,string> error;readonly D.Size area;
 public bool failed,playing; public string key;
 public bool Direct{get{return flat!=null||reel!=null;}}
 public bool Lost{get{return gpu!=null&&gpu.failed||flat!=null&&flat.Lost||reel!=null&&reel.Lost;}}
 // The size is in screen pixels. Media is decoded no larger than it needs to be to fill that size.
 public Player(string id,Action<Player,string> fail,D.Size size,bool preview=false){
 key=id;error=fail;area=size;ClipToBounds=true;Background=Brushes.Black;
 int n=Array.IndexOf(Vista.names,id);
 if(n>=0){scene=new Vista(n);Children.Add(scene);return;}
 if(!File.Exists(id))throw new IOException("File missing. Open it again from its new location.");
 string ext=Path.GetExtension(id).ToLowerInvariant(); if(ext==".mpkg"){package=Package.Load(id);if(preview){pane=new Pane(package,text=>error(this,"Preview failed. "+text));Children.Add(pane);}return;}
 Media=true;animated=ext==".gif";picture=new[]{".png",".jpg",".jpeg",".bmp",".tif",".tiff"}.Contains(ext);Video=!picture&&!animated;
 if(!preview)return;
 if(Video&&!Reel.Refused.Contains(id)){video=new VideoPane((window,wide)=>Reel.Open(key,window,wide,Retry));Children.Add(video);}
 else ShowMedia();
 }
 void Retry(){error(this,null);}
 public void ShowMedia(){
 if(Video){movie=new Movie(key,()=>{failed=true;error(this,"Windows couldn't play this file. Try an H.264 MP4.");});Children.Add(movie);return;}
 image=new Image();Children.Add(image);
 if(animated){
 OpenGif();double scale=Cover(gif.Width,gif.Height);
 var size=new D.Size(Math.Max(1,(int)Math.Ceiling(gif.Width*scale)),Math.Max(1,(int)Math.Ceiling(gif.Height*scale)));
 canvas=new D.Bitmap(size.Width,size.Height,D.Imaging.PixelFormat.Format32bppPArgb);place=new D.Rectangle(D.Point.Empty,size);
 surface=new WriteableBitmap(size.Width,size.Height,96,96,PixelFormats.Pbgra32,null);image.Source=surface;Next();
 }else{var size=Measure();double scale=Cover(size.Width,size.Height);image.Source=Decode(scale<1?Math.Max(1,(int)Math.Ceiling(size.Width*scale)):0,0);}
 }
 // Desktop window: one swap chain and no WPF surfaces.
 public void Attach(IntPtr window){
 if(Video){if(Reel.Refused.Contains(key))throw new NotSupportedException("Using the Windows Media player.");reel=Reel.Open(key,window,area,Retry);return;}
 flat=new Flat(window,area);
 try{if(animated)OpenGif();Fit();}catch{Dispose();throw;}
 }
 void Fit(){
 if(animated){
 var size=Flat.Place(area,gif.Width,gif.Height,fit,out place);
 if(canvas!=null)canvas.Dispose();canvas=new D.Bitmap(size.Width,size.Height,D.Imaging.PixelFormat.Format32bppPArgb);
 lock(flat.Gate)flat.Resize(size);Next();return;
 }
 var full=Measure();D.Rectangle at;var screen=Flat.Place(area,full.Width,full.Height,fit,out at);
 var seen=D.Rectangle.Intersect(at,new D.Rectangle(D.Point.Empty,screen));int stride=screen.Width*4;var pixels=new byte[stride*screen.Height];
 Decode(at.Width,at.Height).CopyPixels(new Int32Rect(seen.X-at.X,seen.Y-at.Y,seen.Width,seen.Height),pixels,stride,seen.Y*stride+seen.X*4);
 var pin=GCHandle.Alloc(pixels,GCHandleType.Pinned);
 try{lock(flat.Gate){flat.Resize(screen);flat.Write(pin.AddrOfPinnedObject(),stride);flat.Show();}}finally{pin.Free();}
 }
 double Cover(int w,int h){return Math.Min(1,Math.Max(area.Width/(double)w,area.Height/(double)h));}
 D.Size Measure(){using(var stream=File.OpenRead(key)){var info=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];return new D.Size(info.PixelWidth,info.PixelHeight);}}
 BitmapSource Decode(int wide,int high){
 var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.CreateOptions=BitmapCreateOptions.IgnoreImageCache;
 if(wide>0)b.DecodePixelWidth=wide;if(high>0)b.DecodePixelHeight=high;b.UriSource=new Uri(key);b.EndInit();
 var c=new FormatConvertedBitmap(b,PixelFormats.Pbgra32,null,0);c.Freeze();return c;
 }
 void OpenGif(){
 gif=D.Image.FromFile(key);count=gif.GetFrameCount(D.Imaging.FrameDimension.Time);
 if(count>1){try{delays=gif.GetPropertyItem(0x5100).Value;}catch{}
 timer=new DispatcherTimer(DispatcherPriority.Background);timer.Tick+=delegate{Next();};}
 }
 void Next(){
 if(timer!=null){gif.SelectActiveFrame(D.Imaging.FrameDimension.Time,frame);int ms=delays==null||delays.Length<frame*4+4?100:BitConverter.ToInt32(delays,frame*4)*10;timer.Interval=TimeSpan.FromMilliseconds(Math.Max(20,ms));frame=(frame+1)%count;}
 using(var g=D.Graphics.FromImage(canvas)){g.Clear(D.Color.Transparent);g.PixelOffsetMode=D.Drawing2D.PixelOffsetMode.Half;g.DrawImage(gif,place);}
 var all=new D.Rectangle(0,0,canvas.Width,canvas.Height);var data=canvas.LockBits(all,D.Imaging.ImageLockMode.ReadOnly,D.Imaging.PixelFormat.Format32bppPArgb);
 try{
 if(flat!=null)lock(flat.Gate){flat.Write(data.Scan0,data.Stride);flat.Show();}
 else surface.WritePixels(new Int32Rect(0,0,all.Width,all.Height),data.Scan0,data.Stride*all.Height,data.Stride);
 }finally{canvas.UnlockBits(data);}
 }
 public void HoldFrames(){if(gpu!=null||pane!=null)return;
 if(scene!=null)scene.Run(false);
 if(timer!=null)timer.Stop();
 // Leave the media pipeline running so video audio stays continuous.
 }
 public bool FrameTimerActive{get{return gpu!=null?gpu.rate>0:pane!=null?pane.Running:scene!=null?scene.Animating:timer!=null&&timer.IsEnabled;}}
 public void Update(bool on,bool mute,Stretch mode){
 if(gpu!=null){gpu.Set(on,mode,Vista.Rate);playing=on;return;}if(pane!=null)pane.Update(on,mode,Math.Min(60,Vista.Rate));if(video!=null)video.Update(on,mute,mode);if(reel!=null)reel.Update(on,mute,mode);
 if(flat!=null&&fit!=mode){fit=mode;try{Fit();}catch(Exception e){error(this,e.Message);return;}}
 if(image!=null)image.Stretch=mode;
 if(movie!=null)movie.Update(on,mute,mode);
 if(scene!=null)scene.Run(on);if(timer!=null)timer.IsEnabled=on;playing=on;
 }
 public void Dispose(){
 if(timer!=null)timer.Stop();if(scene!=null)scene.Run(false);if(gpu!=null)gpu.Set(false,fit,Vista.Rate);
 if(reel!=null)reel.Dispose();if(flat!=null)flat.Dispose();reel=null;flat=null;
 if(pane!=null){Children.Remove(pane);pane.Dispose();pane=null;}if(video!=null){Children.Remove(video);video.Dispose();video=null;}
 if(movie!=null)movie.Dispose();if(gif!=null)gif.Dispose();if(canvas!=null)canvas.Dispose();Children.Clear();
 }
}
class Desktop:IDisposable{
 const string u="user32.dll";
 [DllImport(u)]static extern IntPtr FindWindow(string cls,string title);
 [DllImport(u)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
 [DllImport(u)]static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result);
 [DllImport(u)]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
 [DllImport(u)]static extern bool ScreenToClient(IntPtr h,ref D.Point pt);
 [DllImport(u)]static extern IntPtr GetForegroundWindow();
 [DllImport(u)]static extern bool GetWindowRect(IntPtr h,out RECT rect);
 [DllImport(u)]static extern int GetClassName(IntPtr h,System.Text.StringBuilder s,int n);
 [DllImport(u)]static extern bool IsWindow(IntPtr h);
 [DllImport(u)]static extern bool IsWindowVisible(IntPtr h);
 [DllImport(u)]static extern IntPtr GetWindow(IntPtr h,int cmd);
 static bool Above(IntPtr top,IntPtr bottom){
 for(int i=0;i<128&&top!=Z;i++){top=GetWindow(top,2);if(top==bottom)return true;}
 return false;
 }
 public string Layer{get{return icons==Z?"WorkerW":"Windows 11";}}
 public bool CheckLayer(){
 if(host.IsDisposed||!IsWindowVisible(host.Handle))return false;
 if(icons==Z)return true;
 var bg=FindWindowEx(parent,Z,"WorkerW",null);
 if(bg!=Z&&!Above(host.Handle,bg))SetWindowPos(bg,(IntPtr)1,0,0,0,0,0x13);
 if(!Above(icons,host.Handle)||(bg!=Z&&!Above(host.Handle,bg)))
 SetWindowPos(host.Handle,icons,0,0,0,0,0x13);
 return Above(icons,host.Handle)&&(bg==Z||Above(host.Handle,bg));
 } [DllImport(u)]static extern int GetWindowLong(IntPtr h,int i);
 [DllImport(u)]static extern int SetWindowLong(IntPtr h,int i,int v);
 [DllImport(u)]static extern bool EnumWindows(Callback cb,IntPtr data);
 delegate bool Callback(IntPtr h,IntPtr data);
 struct RECT{public int l,t,r,b;}
 static IntPtr Z=IntPtr.Zero;
 [DllImport(u)]static extern IntPtr WindowFromPoint(D.Point pt);
 [DllImport(u)]static extern IntPtr GetAncestor(IntPtr h,int flag);
 [DllImport(u)]static extern IntPtr GetDC(IntPtr h);
 [DllImport(u)]static extern int ReleaseDC(IntPtr h,IntPtr dc);
 [DllImport("gdi32.dll")]static extern uint GetPixel(IntPtr dc,int x,int y);
 // Only probe exposed shell areas on built-in scenes. Keep counts, never pixel data.
 public int Verify(){
 int n=Array.IndexOf(Vista.names,player.key);if(n<0)return -2;
 var colors=Vista.palettes[n].Split(' ');
 Color a=(Color)ColorConverter.ConvertFromString("#"+colors[0]),b=(Color)ColorConverter.ConvertFromString("#"+colors[1]);
 int count=0,match=0;
 IntPtr dc=GetDC(Z);if(dc==Z)return -1;
 try{
 for(int i=0;i<24&&count<8;i++){
 int x=bounds.Left+bounds.Width*(i%2==0?92-i:8+i)/100;
 int y=bounds.Top+bounds.Height*(4+(i*7)%18)/100;
 var root=GetAncestor(WindowFromPoint(new D.Point(x,y)),2);
 var name=new System.Text.StringBuilder(80);GetClassName(root,name,80);
 if(name.ToString()!="Progman"&&name.ToString()!="WorkerW")continue;
 uint pix=GetPixel(dc,x,y);if(pix==uint.MaxValue)continue;
 double k=(y-bounds.Top)/(.43*bounds.Height);
 if(Math.Abs((pix&255)-(a.R+(b.R-a.R)*k))<18&&Math.Abs(((pix>>8)&255)-(a.G+(b.G-a.G)*k))<18&&Math.Abs(((pix>>16)&255)-(a.B+(b.B-a.B)*k))<18)match++;
 count++;
 }
 }finally{ReleaseDC(Z,dc);}
 return count<3?-1:match*2>count?1:0;
 }

 public string Speed(){
 var name=F.Screen.FromRectangle(bounds).DeviceName.Replace(@"\\.\DISPLAY","D");
 if(player.reel!=null)return name+" "+(player.playing?player.reel.stats:"paused");if(player.gpu==null)return name+" media";
 player.gpu.hz=Gpu.Hertz(bounds);return name+" "+player.gpu.status;
 }
 public bool Full(){
 var h=GetForegroundWindow();var name=new System.Text.StringBuilder(128);GetClassName(h,name,128);
 if(new[]{"WorkerW","Progman","Shell_TrayWnd"}.Contains(name.ToString()))return false;
 RECT r;var s=bounds;foreach(var screen in F.Screen.AllScreens)if(screen.Bounds==bounds)s=screen.WorkingArea;
 return GetWindowRect(h,out r)&&r.l<=s.Left&&r.t<=s.Top&&r.r>=s.Right&&r.b>=s.Bottom;
 }
 Composition composition; public Player player;HwndSource host;IntPtr parent,icons;D.Rectangle bounds;
 public bool Valid{get{return !host.IsDisposed&&IsWindow(parent)&&IsWindow(host.Handle)&&!player.Lost;}}
 public Desktop(Player p,IntPtr test,D.Rectangle area){
 player=p;parent=test;
 if(test==Z){
 var prog=FindWindow("Progman",null);IntPtr result;
 if(prog!=Z){
 SendMessageTimeout(prog,0x052c,(IntPtr)13,Z,2,1000,out result);
 SendMessageTimeout(prog,0x052c,(IntPtr)13,(IntPtr)1,2,1000,out result);
 icons=FindWindowEx(prog,Z,"SHELLDLL_DefView",null);
 if(icons!=Z&&((GetWindowLong(prog,-20)&0x200000)!=0||FindWindowEx(prog,Z,"WorkerW",null)!=Z))parent=prog;
 else{
 icons=Z;
 EnumWindows(delegate(IntPtr h,IntPtr data){
 if(FindWindowEx(h,Z,"SHELLDLL_DefView",null)!=Z)parent=FindWindowEx(Z,h,"WorkerW",null);
 return parent==Z;},Z);
 if(parent==Z){icons=FindWindowEx(prog,Z,"SHELLDLL_DefView",null);if(icons!=Z)parent=prog;}
 }}}
 if(parent==Z)throw new Exception("Desktop unavailable. Show desktop icons and try again.");
 bounds=area;
 var pos=bounds.Location;if(test==Z)ScreenToClient(parent,ref pos);
 var opt=new HwndSourceParameters("Drift wallpaper",bounds.Width,bounds.Height){ParentWindow=parent,WindowStyle=0x46000000,ExtendedWindowStyle=0x08200020,PositionX=pos.X,PositionY=pos.Y};
 host=new HwndSource(opt);
 try{
  if(p.package!=null)p.gpu=new Gpu(host.Handle,p.package,bounds);
 if(p.Media){try{p.Attach(host.Handle);if(p.reel!=null)p.reel.hz=Gpu.Hertz(bounds);}catch(Exception){if(test!=Z)throw;p.ShowMedia();}}
 if(p.gpu==null&&!p.Direct)composition=new Composition(host.Handle,p,bounds);
 if(!SetWindowPos(host.Handle,icons,pos.X,pos.Y,bounds.Width,bounds.Height,0x50))throw new Exception("Could not attach to desktop."); if(!CheckLayer())throw new Exception("Windows hid the wallpaper layer. Try enabling desktop icons.");
 }catch{if(p.gpu!=null){p.gpu.Dispose();p.gpu=null;}if(composition!=null)composition.Dispose();host.Dispose();throw;}
 }
 public void Dispose(){player.Dispose();if(player.gpu!=null)player.gpu.Dispose();if(composition!=null)composition.Dispose();if(!host.IsDisposed)host.Dispose();}
}
class Drift{
 Window win;Grid preview;Player sample;Displays live;F.NotifyIcon tray;bool paused,exit;int mode;
 List<string> recent=new List<string>();
 string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DriftWallpaper","recent.txt");
 T UI<T>(string name){return (T)win.FindName(name);}
 Button B(string name){return UI<Button>(name);}
 bool On(string name){return UI<CheckBox>(name).IsChecked==true;}
 void Say(string text){UI<TextBlock>("status").Text=text;}
 void Fail(Player p,string msg){
 // No message means Media Foundation refused the file. Open it again, this time with the WPF player.
 if(msg==null){if(live!=null&&live.items.Any(d=>d.player==p)){Install(live.plan);Refresh();}else if(p==sample)Select(chosen);return;}
if(live!=null&&live.items.Any(d=>d.player==p))Stop();if(p==sample)B("apply").IsEnabled=false;Say(msg);}
 void Library(){
 var list=UI<StackPanel>("library");list.Children.Clear();
 foreach(string id in (File.Exists(Sakura)?new[]{Sakura}:new string[0]).Concat(workshop.Keys.OrderBy(NameOf)).Concat(Vista.names.OrderByDescending(name=>name=="Lonely Cat")).Concat(recent).Distinct(StringComparer.OrdinalIgnoreCase)){
 string item=id;int n=Array.IndexOf(Vista.names,item);
 var b=new Button{Margin=new Thickness(0,0,0,8),Padding=new Thickness(10),ToolTip=item};
 var row=new StackPanel{Orientation=Orientation.Horizontal,Width=170};
 if(n>=0)row.Children.Add(new Vista(n){Width=58,Height=39,ClipToBounds=true});
 else row.Children.Add(new TextBlock{Text=Path.GetExtension(id).TrimStart('.').ToUpperInvariant(),Width=48,Foreground=Brushes.Aquamarine,FontSize=11,VerticalAlignment=VerticalAlignment.Center});
 row.Children.Add(new TextBlock{Text=NameOf(id),Width=102,Margin=new Thickness(9,0,0,0),TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
 b.Content=row;b.Click+=delegate{Select(item);};list.Children.Add(b);
 if(n==3){
 var link=new Button{Content="Lonely Cat  ·  Steam ↗",ToolTip="Original Lonely Cat on Steam Workshop (external link)",Margin=new Thickness(0,0,0,8)};
 link.Click+=delegate{try{System.Diagnostics.Process.Start("https://steamcommunity.com/sharedfiles/filedetails/?id=3299228616");}catch{Say("Open Steam Workshop item 3299228616 in your browser.");}};
 list.Children.Add(link);
 }
 }}
 void Select(string id){
 try{
 var p=new Player(id,Fail,new D.Size(1280,800),true);preview.Children.Clear();if(sample!=null)sample.Dispose();sample=p;preview.Children.Add(p);chosen=id;if(p.pane!=null)p.pane.Moved+=Changed;Tune();
 UI<TextBlock>("title").Text=NameOf(id);
 UI<TextBlock>("detail").Text=Reel.Cat(id)?"120 fps   /   Local clock   ·   Date   ·   System audio spectrum":id=="Lonely Cat"?"Drift edition   /   Local clock   ·   Reacts to system playback":id==Sakura?"Mobile scene   /   熠烛   ·   Art by 是扶苏吖":Array.IndexOf(Vista.names,id)>=0?"Animated scene   /   Drift originals":id;
 B("apply").IsEnabled=true;
 if(live==null)paused=false;
 Say(live==null?"Preview only. Choose Set wallpaper to start.":live.Label+" active · Choose Set wallpaper to apply this preview.");
 Refresh();Trim();
 }catch(Exception e){if(sample==null)B("apply").IsEnabled=false;Say(e.Message+" (0x"+e.HResult.ToString("X8")+")");}
 }
 // The settings panel takes the library's place while it is open.
 bool tuning;readonly DispatcherTimer saver=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(700)};Look unsaved;
 void Tune(){
 bool scene=sample!=null&&sample.package!=null;if(!scene)tuning=false;
 B("customize").IsEnabled=scene;UI<DockPanel>("shelf").Visibility=tuning?Visibility.Collapsed:Visibility.Visible;UI<DockPanel>("tuner").Visibility=tuning?Visibility.Visible:Visibility.Collapsed;
 if(tuning)Customize.Fill(UI<StackPanel>("options"),sample.package.look,Changed,Say);else UI<StackPanel>("options").Children.Clear();
 }
 void Changed(){
 if(sample==null||sample.package==null)return;if(sample.pane!=null)sample.pane.Touch();
 if(live!=null)foreach(var d in live.items)if(d.player.gpu!=null)d.player.gpu.Touch();
 if(unsaved!=null&&unsaved!=sample.package.look)Keep();unsaved=sample.package.look;saver.Stop();saver.Start();
 }
 void Keep(){saver.Stop();var look=unsaved;unsaved=null;if(look==null)return;try{look.Save();}catch(Exception e){Say("Could not save the settings. "+e.Message);}}
 // Nobody sees the preview while the window is hidden, so give its memory back and rebuild it on open.
 string chosen;
 void DropPreview(){Keep();tuning=false;Tune();preview.Children.Clear();if(sample!=null){sample.Dispose();sample=null;}Trim();}
 // Decoded media sits on the large object heap and behind finalizers. Collect it once the switch is done.
 void Trim(){
 win.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
 System.Runtime.GCSettings.LargeObjectHeapCompactionMode=System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
 GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
 }));
 }
  Dictionary<string,string> workshop=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static string Sakura=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads","红鸾樱落.mpkg"); string NameOf(string id){if(Path.GetFileName(id)=="红鸾樱落.mpkg")return "Red Warbler";return workshop.ContainsKey(id)?workshop[id]:Path.GetFileNameWithoutExtension(id);}
 void Scan(){
 int skipped=0;workshop.Clear();
 try{
 foreach(string root in Workshop.Roots())foreach(string item in Directory.GetDirectories(root)){
 try{var p=Workshop.Read(Path.Combine(item,"project.json"));workshop[p.file]=p.title;}
 catch(Exception){skipped++;}
 }
 Library();
 if(workshop.Count==0)MessageBox.Show(win,"No compatible videos found in your Steam libraries.\n\nA collection saves links. To download a Video wallpaper, install Wallpaper Engine through Steam and subscribe to the item. Wait for Steam to finish, then scan again.\n\nYou can also open a local MP4 or drop a project.json into Drift. Desktop Scene, Web and Application projects are unsupported. Open mobile .mpkg files directly.\n\nSkipped projects: "+skipped,"Steam Workshop");
 else Say("Found "+workshop.Count+" videos in Library. Skipped "+skipped+" other projects. Choose a title to preview.");
 }catch(Exception e){Say("Could not scan Steam. "+e.Message);}
 }
 void Open(string id){
 try{
 if(Directory.Exists(id))id=Path.Combine(id,"project.json");
 if(Path.GetFileName(id).Equals("project.json",StringComparison.OrdinalIgnoreCase)){
 var p=Workshop.Read(id);id=p.file;workshop[id]=p.title;
 }else if(!id.EndsWith(".mpkg",StringComparison.OrdinalIgnoreCase)&&!Workshop.extensions.Contains(Path.GetExtension(id).ToLowerInvariant())){
 Say("Drop a local video, image, or Video project folder. Steam links and scene.pkg files cannot play directly.");return;}
 }catch(Exception e){Say(e.Message);return;}

 Select(id);if(sample==null||sample.key!=id)return;
 recent.Remove(id);recent.Insert(0,id);recent=recent.Take(15).ToList();Library();
 try{Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllLines(file,recent);}catch{Say("Could not save recent files.");}
 }
 // A wildcard applies to every display, including newly connected ones.
 // Specific monitor assignments override the wildcard. Span uses one virtual rectangle.
 sealed class Displays:IDisposable{
 public static F.Screen[] Screens(){return F.Screen.AllScreens.OrderByDescending(s=>s.Primary).ThenBy(s=>s.DeviceName).ToArray();}
 public static string Signature(){return String.Join("|",Screens().Select(s=>s.DeviceName+s.Bounds.ToString()));}
 public readonly Dictionary<string,string> plan;public readonly List<Desktop> items=new List<Desktop>();
 public Displays(Dictionary<string,string> assignments,Action<Player,string> fail){
 plan=assignments;
 try{
 var all=Screens();
 if(plan.ContainsKey("span"))Add(plan["span"],all.Select(s=>s.Bounds).Aggregate(D.Rectangle.Union),fail);
 else foreach(var s in all){
 string key;if(plan.TryGetValue(s.DeviceName,out key)||plan.TryGetValue("*",out key))Add(key,s.Bounds,fail);
 }
 }catch{Dispose();throw;}
 }
 void Add(string key,D.Rectangle bounds,Action<Player,string> fail){
 var p=new Player(key,fail,bounds.Size);
 try{items.Add(new Desktop(p,IntPtr.Zero,bounds));}catch{p.Dispose();throw;}
 }
 public string Label{get{return plan.ContainsKey("span")?"Spanning "+Screens().Length+" displays":items.Count==0?"Waiting for display":items.Count+" display"+(items.Count==1?"":"s");}}
 public void Dispose(){foreach(var d in items)d.Dispose();}
 }
 string signature;string[] ids;int checks;
 void Options(){
 var box=UI<ComboBox>("target");var all=Displays.Screens();
 string previous=box.SelectedIndex<0?"*":ids[box.SelectedIndex];
 ids=new[]{"*","span"}.Concat(all.Select(s=>s.DeviceName)).ToArray();
 box.Items.Clear();box.Items.Add("Duplicate on all ("+all.Length+")");box.Items.Add("Span across all");
 foreach(var s in all)box.Items.Add(s.DeviceName.Replace(@"\\.\DISPLAY","Display ")+"  ·  "+s.Bounds.Width+" × "+s.Bounds.Height+(s.Primary?"  Main":""));
 box.SelectedIndex=Math.Max(0,Array.IndexOf(ids,previous));signature=Displays.Signature();
 }
 void Apply(){
 string target=ids[UI<ComboBox>("target").SelectedIndex];
 var plan=new Dictionary<string,string>();
 if(target!="*"&&target!="span"&&live!=null&&!live.plan.ContainsKey("span"))plan=new Dictionary<string,string>(live.plan);
 plan[target]=sample.key;
 Install(plan);paused=false;Refresh();
 }
 void Install(Dictionary<string,string> plan){
 try{
 var next=new Displays(plan,Fail);var previous=live;live=next;
 if(previous!=null)previous.Dispose();Trim();
 checks=8;Say(live.Label+"  ·  Close to keep playing in the tray.");
 }catch(Exception e){Say(e.Message+" (0x"+e.HResult.ToString("X8")+")");}
 }
 void VerifyScreens(){
 if(live==null||checks<=0||live.items.Count==0)return;
 int verified=0,waiting=0,missing=0;
 foreach(var d in live.items){
 int v=d.Verify();if(v==1)verified++;else if(v==-1)waiting++;else if(v==0)missing++;
 }
 if(verified+waiting+missing==0){checks=0;return;}
 --checks;
 Say(live.Label+"  ·  "+verified+" scene"+(verified==1?"":"s")+" verified"+(waiting>0?"  ·  "+waiting+" covered":"")+(missing>0?"  ·  "+missing+" unverified":""));
 if(missing+waiting==0)checks=0;
 }

 void Stop(){if(live!=null){live.Dispose();live=null;Trim();}paused=false;Say("Desktop restored. Preview only.");Refresh();}
 void Refresh(){if(moving)return;
 Vista.Rate=new[]{10,15,30,60,120}[UI<ComboBox>("rate").SelectedIndex];bool power=On("battery")&&F.SystemInformation.PowerStatus.PowerLineStatus==F.PowerLineStatus.Offline;
 bool play=!paused&&!power,game=false;
 var stretch=new[]{Stretch.UniformToFill,Stretch.Uniform,Stretch.Fill}[mode];
 if(live!=null){
 bool audio=false;game=live.items.Count>0;
 foreach(var d in live.items){
 bool covered=On("games")&&d.Full();game&=covered;
 bool active=play&&!covered;
 d.player.Update(active,On("mute")||audio,stretch);
 if(active&&d.player.Video)audio=true;
 }}
 if(sample!=null)sample.Update(play&&(sample.package!=null||live==null||!live.items.Any(d=>d.player.key==sample.key))&&win.IsVisible&&win.WindowState!=WindowState.Minimized,live!=null||On("mute"),stretch);
 B("pause").Content=paused?"Resume":"Pause";B("stop").IsEnabled=live!=null;
 B("fit").Content=new[]{"Fill","Fit","Stretch"}[mode];
 win.Title="Drift 1.16   /   "+(power?"Paused on battery":game?"Desktop covered":paused?"Paused":live==null?"Preview":"Live wallpaper")+usage;if(live!=null&&live.items.Any(d=>d.player.package!=null||Reel.Cat(d.player.key)))win.Title+="   /   Submitted FPS   "+String.Join("   ·   ",live.items.Select(d=>d.Speed()));
 }
 void Show(){win.Show();win.WindowState=WindowState.Normal;win.Activate();if(sample==null&&chosen!=null)Select(chosen);Refresh();}
 void Quit(){exit=true;win.Close();Application.Current.Shutdown();}
  readonly System.Diagnostics.Process proc=System.Diagnostics.Process.GetCurrentProcess();
 readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
 double lastCPU;string usage="";
 void Measure(){
 if(clock.Elapsed.TotalSeconds<4)return;
 double cpu=proc.TotalProcessorTime.TotalSeconds;
 usage=String.Format("   /   CPU {0:F2}%",100*(cpu-lastCPU)/(clock.Elapsed.TotalSeconds*Environment.ProcessorCount));
 lastCPU=cpu;clock.Restart();
 }
 // During the native move/resize loop, avoid competing with Windows for UI-thread time.
 bool moving;
 void WatchMove(){
 var source=(HwndSource)PresentationSource.FromVisual(win);
 source.AddHook(MoveHook);
 }
 IntPtr MoveHook(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){
 if(msg==0x0231 && !moving){ // WM_ENTERSIZEMOVE
 moving=true;
 if(sample!=null)sample.HoldFrames();
 if(live!=null)foreach(var desktop in live.items)desktop.player.HoldFrames();
 }else if(msg==0x0232 && moving){ // WM_EXITSIZEMOVE
 moving=false;
 win.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
 if(!moving&&win.IsLoaded)Refresh();
 }));
 }
 return IntPtr.Zero;
 }

 DateTime lastRepair;int repairs;
 void Poll(){if(moving)return;
 Measure();if(wake.WaitOne(0))Show();
 bool changed=signature!=Displays.Signature();
 if(changed)Options();
 if(live!=null){
 var broken=live.items.FirstOrDefault(d=>!d.Valid);
 if(broken!=null&&!changed){
 // A lost graphics device or Explorer restart is fixed by installing again. Give up if that keeps failing.
 if((DateTime.Now-lastRepair).TotalSeconds>60)repairs=0;lastRepair=DateTime.Now;
 if(++repairs>3){string why=broken.player.gpu!=null?broken.player.gpu.problem:"";Stop();Say("The wallpaper stopped because it kept failing. "+why);return;}
 }
 if(changed||broken!=null)Install(live.plan);
 else if(live.items.Any(d=>!d.CheckLayer()))Say("Desktop layer hidden. Try Set wallpaper again.");
 else VerifyScreens();
 }
 Refresh();
 }
 void Start(){
 using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("ui"))win=(Window)XamlReader.Load(stream);
 preview=UI<Grid>("preview");Options();
 try{recent=File.ReadAllLines(file).Where(File.Exists).Take(15).ToList();}catch{}
 Library();
  UI<ComboBox>("rate").SelectionChanged+=delegate{
 bool switchAdapter=(Vista.Rate>60)!=(UI<ComboBox>("rate").SelectedIndex==4);
 Refresh();
 if(switchAdapter&&live!=null&&live.items.Any(d=>d.player.package!=null)){Install(live.plan);Refresh();}
 // The preview shares the desktop's device, so it moves to the same adapter.
 if(switchAdapter&&sample!=null&&sample.package!=null){bool was=tuning;Select(chosen);tuning=was;Tune();}
 }; B("scan").Click+=delegate{Scan();}; B("add").Click+=delegate{
 var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Media, mobile scene or Workshop video|project.json;*.mpkg;*.mp4;*.m4v;*.wmv;*.mov;*.avi;*.webm;*.mkv;*.gif;*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|All files|*.*"};
 if(dlg.ShowDialog(win)==true)Open(dlg.FileName);};
 win.Drop+=(o,e)=>{var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null&&files.Length>0)Open(files[0]);};
 B("apply").Click+=delegate{Apply();};B("stop").Click+=delegate{Stop();};
 B("pause").Click+=delegate{paused=!paused;Refresh();};
 B("fit").Click+=delegate{mode=(mode+1)%3;Refresh();};
 B("quit").Click+=delegate{Quit();};saver.Tick+=delegate{Keep();};
 B("customize").Click+=delegate{tuning=!tuning;Tune();};B("back").Click+=delegate{tuning=false;Tune();};
 B("reset").Click+=delegate{if(sample==null||sample.package==null)return;sample.package.look.Reset();Changed();Tune();};
 foreach(string s in new[]{"mute","battery","games"})UI<CheckBox>(s).Click+=delegate{Refresh();};
 tray=new F.NotifyIcon{Icon=D.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),Text="Drift wallpapers",Visible=true};
 var menu=new F.ContextMenuStrip();menu.Items.Add("Open Drift",null,delegate{Show();});
 menu.Items.Add("Pause / resume",null,delegate{paused=!paused;Refresh();});
 menu.Items.Add("Restore desktop",null,delegate{Stop();Show();});
 menu.Items.Add("Quit Drift",null,delegate{Quit();});tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{Show();};
 win.Closing+=(o,e)=>{if(!exit&&live!=null){e.Cancel=true;win.Hide();DropPreview();Refresh();return;}
 Keep();tray.Dispose();if(live!=null)live.Dispose();if(sample!=null)sample.Dispose();};
 win.Show();WatchMove();string cat=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Lonely Cat 120.mp4");if(File.Exists(cat)){UI<ComboBox>("rate").SelectedIndex=4;Open(cat);}else if(File.Exists(Sakura)){UI<ComboBox>("rate").SelectedIndex=F.SystemInformation.PowerStatus.PowerLineStatus==F.PowerLineStatus.Offline?2:4;Select(Sakura);}else Select(Vista.names[0]);
 var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 timer.Tick+=delegate{Poll();};timer.Start(); }
 static EventWaitHandle wake;
 [STAThread]static void Main(string[] args){
 bool test=args.Length>0&&args[0]=="--test";
 try{
 var app=new Application();var d=new Drift();
 if(test){d.Test();return;}
 bool first;wake=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\DriftWallpaper_v116",out first);
 if(!first){wake.Set();return;}
 d.Start();app.Run();
 }catch(Exception e){if(test)File.WriteAllText("work/test.txt",e.ToString());else MessageBox.Show(e.Message,"Drift");}
 }
 void Test(){
 using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("ui"))win=(Window)XamlReader.Load(stream);
 preview=UI<Grid>("preview");Options();Library();win.Show();WatchMove();Select(Vista.names[3]);win.UpdateLayout();if(sample.key!="Lonely Cat")throw new Exception("Cat preview failed");
 bool handled=false;
 foreach(int rate in new[]{0,4}){
 UI<ComboBox>("rate").SelectedIndex=rate;Refresh();
 if(!sample.FrameTimerActive)throw new Exception("Animation did not start");
 MoveHook(IntPtr.Zero,0x231,IntPtr.Zero,IntPtr.Zero,ref handled);
 Poll();Refresh();
 if(sample.FrameTimerActive)throw new Exception("Animation still running during drag");
 MoveHook(IntPtr.Zero,0x232,IntPtr.Zero,IntPtr.Zero,ref handled);
 win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
 if(!sample.FrameTimerActive)throw new Exception("Animation did not resume");
 }
 paused=true;Refresh();MoveHook(IntPtr.Zero,0x231,IntPtr.Zero,IntPtr.Zero,ref handled);
 MoveHook(IntPtr.Zero,0x232,IntPtr.Zero,IntPtr.Zero,ref handled);
 win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
 if(sample.FrameTimerActive)throw new Exception("Manual pause lost");
 paused=false;UI<ComboBox>("rate").SelectedIndex=0;Refresh();
 var bmp=new RenderTargetBitmap((int)win.ActualWidth,(int)win.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(win);
 var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create("work/test.png"))enc.Save(f);
 Select(Path.GetFullPath("work/test.png"));
 using(var host=new Desktop(new Player(Vista.names[3],Fail,new D.Size(480,270)),new WindowInteropHelper(win).Handle,new D.Rectangle(0,0,480,270))){
 host.player.Update(true,true,Stretch.Fill);host.player.Update(false,true,Stretch.Fill);
 File.WriteAllText("work/test.txt",Displays.Signature()+" drag checks passed, loaded "+sample.key+" child "+host.player.ActualWidth+" x "+host.player.ActualHeight);}
  if(File.Exists(Sakura)){
 Select(Sakura);win.UpdateLayout();
 if(sample.key!=Sakura)throw new Exception("Package did not load");
 using(var second=new Desktop(new Player(Sakura,Fail,new D.Size(480,270)),new WindowInteropHelper(win).Handle,new D.Rectangle(0,0,480,270))){
 second.player.Update(true,true,Stretch.UniformToFill);
 second.player.Update(false,true,Stretch.UniformToFill);if(second.player.FrameTimerActive)throw new Exception("Move hold failed");
 second.player.Update(true,true,Stretch.UniformToFill);
 if(!second.player.FrameTimerActive)throw new Exception("Resume failed");
 }
 File.AppendAllText("work/test.txt"," mobile scene ready");
 }
 sample.Dispose();win.Close();
 }
}
