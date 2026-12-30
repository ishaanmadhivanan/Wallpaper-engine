using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using D=System.Drawing;
using P=System.IntPtr;

// Puts a photo, GIF or video straight on a display through one swap chain. WPF would keep several full-screen copies.
// The canvas is never larger than the display or finer than the source. The compositor scales it to fit.
sealed unsafe partial class Flat:IDisposable{
 [DllImport("d3d11.dll")]static extern int D3D11CreateDevice(P adapter,int driver,P sw,uint flags,P levels,int count,int sdk,out P dev,out int feature,out P ctx);
 [DllImport("dxgi.dll")]static extern int CreateDXGIFactory1(ref Guid id,out P factory);
 [DllImport("dcomp.dll")]static extern int DCompositionCreateDevice(P dxgi,ref Guid iid,out P device);
 delegate void Protect(P o,bool on);delegate int Call(P o);
 // Raw calls, because the video thread also uses the compositor. Slot numbers follow dcomp.h.
 delegate int NewTarget(P o,P window,bool top,out P target);delegate int NewVisual(P o,out P visual);delegate int SetPointer(P o,P value);delegate int SetMode(P o,int mode);delegate int SetMatrix(P o,float* matrix);
 delegate void Upload(P o,P resource,int sub,int* box,P src,int row,int slice);
 static readonly P Z=P.Zero;
 // All flat displays share one device. The gate covers its context and every Present.
 public sealed class Link{
 public readonly object gate=new object();public P dev,ctx;int users;static Link current;
 public static Link Open(){
 if(current==null||current.Lost){
 var n=new Link();int level;
 // BGRA and video support. Fall back to a plain device when the driver has no video support.
 if(D3D11CreateDevice(Z,1,Z,0x820,Z,0,7,out n.dev,out level,out n.ctx)<0)Stage.Check(D3D11CreateDevice(Z,1,Z,32,Z,0,7,out n.dev,out level,out n.ctx));
 Guid id=new Guid("9b7e4e00-342c-4106-a19f-4f2704f689f0");P safe;
 if(Marshal.QueryInterface(n.ctx,ref id,out safe)>=0){Stage.Fn<Protect>(safe,5)(safe,true);Marshal.Release(safe);}
 current=n;
 }
 current.users++;return current;
 }
 public bool Lost{get{return Stage.Fn<Call>(dev,39)(dev)<0;}}
 public void Close(){if(--users>0)return;if(current==this)current=null;Marshal.Release(ctx);Marshal.Release(dev);}
 }
 readonly Link link;readonly int buffers;D.Size screen,canvas;P chain,back,compositor,target,visual;Stage.Swap present;
 // Video needs a third buffer to reach full speed. Two are enough for photos and GIFs.
 public Flat(P window,D.Size size,int count=2){
 buffers=count;
 screen=size;link=Link.Open();
 try{
 var id=typeof(IDevice).GUID;Stage.Check(DCompositionCreateDevice(Z,ref id,out compositor));
 Stage.Check(Stage.Fn<NewTarget>(compositor,6)(compositor,window,true,out target));Stage.Check(Stage.Fn<NewVisual>(compositor,7)(compositor,out visual));
 Stage.Check(Stage.Fn<SetMode>(visual,11)(visual,1));Stage.Check(Stage.Fn<SetPointer>(target,3)(target,visual));
 }catch{Dispose();throw;}
 }
 public D.Size Screen{get{return screen;}set{screen=value;canvas=D.Size.Empty;}}
 public object Gate{get{return link.gate;}} public P Back{get{return back;}} public bool Lost{get{return link.Lost;}}
 // Where a source lands on the canvas. Returns the canvas size to use.
 public static D.Size Place(D.Size screen,int w,int h,Stretch fit,out D.Rectangle at){
 double sx=screen.Width/(double)w,sy=screen.Height/(double)h;
 if(fit!=Stretch.Fill)sx=sy=fit==Stretch.Uniform?Math.Min(sx,sy):Math.Max(sx,sy);
 double k=Math.Max(1,Math.Min(sx,sy));
 var size=new D.Size(Math.Max(1,(int)Math.Round(screen.Width/k)),Math.Max(1,(int)Math.Round(screen.Height/k)));
 int wide=Math.Max(1,(int)Math.Round(w*sx/k)),high=Math.Max(1,(int)Math.Round(h*sy/k));
 // Absorb rounding so a filled display never shows a one-pixel border.
 if(Math.Abs(wide-size.Width)<=1)wide=size.Width;if(Math.Abs(high-size.Height)<=1)high=size.Height;
 at=new D.Rectangle((size.Width-wide)/2,(size.Height-high)/2,wide,high);return size;
 }
 // The caller holds the gate for Resize, Write and Show.
 public void Resize(D.Size size){
 if(size==canvas&&chain!=Z)return;
 P next,buffer;Guid fid=new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"),tex=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");P factory;
 Stage.Check(CreateDXGIFactory1(ref fid,out factory));
 try{int* desc=stackalloc int[12];desc[0]=size.Width;desc[1]=size.Height;desc[2]=87;desc[3]=0;desc[4]=1;desc[5]=0;desc[6]=32;desc[7]=buffers;desc[8]=0;desc[9]=3;desc[10]=3;desc[11]=0;
 Stage.Check(Stage.Fn<Stage.Chain>(factory,24)(factory,link.dev,desc,Z,out next));
 }finally{Marshal.Release(factory);}
 int hr=Stage.Fn<Stage.GetBuffer>(next,9)(next,0,ref tex,out buffer);if(hr<0){Marshal.Release(next);Stage.Check(hr);}
 positioned=D.Size.Empty;Drop();chain=next;back=buffer;canvas=size;present=Stage.Fn<Stage.Swap>(chain,8);
 float* m=stackalloc float[6];m[0]=screen.Width/(float)size.Width;m[1]=m[2]=m[4]=m[5]=0;m[3]=screen.Height/(float)size.Height;
 Stage.Check(Stage.Fn<SetMatrix>(visual,8)(visual,m));Stage.Check(Stage.Fn<SetPointer>(visual,15)(visual,chain));Stage.Check(Stage.Fn<Call>(compositor,3)(compositor));
 }
 public void Write(P pixels,int stride){Stage.Fn<Upload>(link.ctx,48)(link.ctx,back,0,null,pixels,stride,0);}
 public int Show(){return present(chain,0,8);}
 void Drop(){if(back!=Z)Marshal.Release(back);if(chain!=Z)Marshal.Release(chain);back=chain=Z;}
 public void Dispose(){
 lock(link.gate){
 EndClock();if(visual!=Z)Marshal.Release(visual);if(target!=Z)Marshal.Release(target);if(compositor!=Z)Marshal.Release(compositor);visual=target=compositor=Z;Drop();Stage.Fn<Stage.Empty>(link.ctx,111)(link.ctx);link.Close();}
 }
}
