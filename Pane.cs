using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

// The scene preview: a child window drawn by the same renderer as the desktop. Text and clocks can be dragged in it.
sealed class Pane:HwndHost{
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(int ex,string cls,string name,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr data);
 [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr SetCapture(IntPtr h);
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 readonly Package package;readonly Action<string> fail;Gpu gpu;IntPtr window;bool on;Stretch fit=Stretch.UniformToFill;int rate=30,wide,high;Node held;double grabX,grabY,startX,startY;bool broken;
 public event Action Moved;
 public Pane(Package scene,Action<string> failed){package=scene;fail=failed;}
 public string Status{get{return gpu==null?"":gpu.status;}} public bool Failed{get{return gpu!=null&&gpu.failed;}} public bool Running{get{return gpu!=null?gpu.rate>0:on;}}
 protected override HandleRef BuildWindowCore(HandleRef parent){window=CreateWindowEx(0,"static","",0x46000000,0,0,1,1,parent.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);return new HandleRef(this,window);}
 protected override void OnWindowPositionChanged(Rect r){
 base.OnWindowPositionChanged(r);int w=(int)Math.Round(r.Width),h=(int)Math.Round(r.Height);if(broken||w<2||h<2||w==wide&&h==high)return;wide=w;high=h;
 try{
 if(gpu!=null){gpu.Resize(w,h);return;}
 gpu=new Gpu(window,package,new System.Drawing.Rectangle(0,0,w,h));gpu.hz=60;gpu.Set(on,fit,rate);
 }catch(Exception e){broken=true;string text=e.Message;Dispatcher.BeginInvoke(new Action(delegate{fail(text);}));}
 }
 public void Update(bool play,Stretch mode,int fps){on=play;fit=mode;rate=fps;if(gpu!=null)gpu.Set(on,fit,rate);}
 public void Touch(){if(gpu!=null)gpu.Touch();}
 void Scene(IntPtr l,out double x,out double y){
 int v=unchecked((int)l.ToInt64());double sx=wide/package.width,sy=high/package.height;if(fit!=Stretch.Fill)sx=sy=fit==Stretch.Uniform?Math.Min(sx,sy):Math.Max(sx,sy);
 x=((short)v-wide*.5)/sx+package.width*.5;y=(high*.5-(short)(v>>16))/sy+package.height*.5;
 }
 protected override IntPtr WndProc(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
 double x,y;
 if(msg==0x84){handled=true;return (IntPtr)1;}
 if(msg==0x201&&wide>1){
 Scene(l,out x,out y);held=global::Scene.Pick(package,x,y);
 if(held!=null){var at=package.look.Numbers(held.MoveKey);startX=at.Length==2?at[0]:0;startY=at.Length==2?at[1]:0;grabX=x;grabY=y;SetCapture(window);handled=true;}
 }else if(msg==0x200&&held!=null){
 Scene(l,out x,out y);package.look.Set(held.MoveKey,Look.Text(Math.Round(startX+x-grabX))+" "+Look.Text(Math.Round(startY+y-grabY)));Touch();if(Moved!=null)Moved();handled=true;
 }else if(msg==0x202&&held!=null){held=null;ReleaseCapture();handled=true;}
 else if(msg==0x215)held=null;
 return IntPtr.Zero;
 }
 protected override void DestroyWindowCore(HandleRef h){Stop();DestroyWindow(h.Handle);}
 void Stop(){var g=gpu;gpu=null;if(g!=null)g.Dispose();}
 protected override void Dispose(bool disposing){if(disposing){broken=true;Stop();}base.Dispose(disposing);}
}
