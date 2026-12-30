using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Media;
using D=System.Drawing;
using P=System.IntPtr;

[ComImport,Guid("fee7c112-e776-42b5-9bbf-0048524e2bd5"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IEngineNotify{[PreserveSig]int EventNotify(int what,P first,int second);}

// Plays a video with Media Foundation and hardware decoding. Every view of a file shares one decoder,
// which copies each frame into the swap chain of each display. One worker thread owns the engine.
sealed unsafe class Reel{
 [DllImport("mfplat.dll")]static extern int MFStartup(int version,int flags);
 [DllImport("mfplat.dll")]static extern int MFCreateAttributes(out P attributes,int size);
 [DllImport("mfplat.dll")]static extern int MFCreateDXGIDeviceManager(out int token,out P manager);
 [DllImport("ole32.dll")]static extern int CoCreateInstance(ref Guid cls,P outer,int context,ref Guid iid,out P result);
 [DllImport("dwmapi.dll")]static extern int DwmFlush();
 delegate int Reset(P o,P device,int token);delegate int SetInt(P o,ref Guid key,int value);delegate int SetObject(P o,ref Guid key,P value);
 delegate int Create(P o,int flags,P attributes,out P engine);delegate int SetText(P o,[MarshalAs(UnmanagedType.BStr)]string text);
 delegate int SetFlag(P o,[MarshalAs(UnmanagedType.Bool)]bool on);delegate int Call(P o);delegate int NativeSize(P o,out int w,out int h);
 delegate int Transfer(P o,P texture,float* source,int* target,int* border);delegate int Tick(P o,out long time);
 static readonly P Z=P.Zero;
 public sealed class View:IDisposable{
  internal volatile int hz=60;
 internal volatile string stats="starting";
 internal int frames;
 internal double start;internal int phase;
 internal Reel reel;internal readonly Flat flat;internal volatile bool active,quiet=true,stale=true;internal volatile Stretch fit=Stretch.UniformToFill;internal readonly Action fail;
 internal View(Flat f,Action failed){flat=f;fail=failed;}
 public bool Lost{get{return flat.Lost;}}
 public void Resize(D.Size size){lock(flat.Gate)flat.Screen=size;stale=true;reel.wake.Set();}
 public void Update(bool on,bool mute,Stretch mode){if(fit!=mode){fit=mode;stale=true;}active=on;quiet=mute;reel.wake.Set();}
 public void Dispose(){reel.Remove(this);flat.Dispose();}
 }
 sealed class Events:IEngineNotify{public volatile bool ready,error;public AutoResetEvent wake;public int EventNotify(int what,P first,int second){if(what==5)error=true;if(what==10||what==11)ready=true;if(what==5||what==10||what==11)wake.Set();return 0;}}
 static readonly Dictionary<string,Reel> open=new Dictionary<string,Reel>(StringComparer.OrdinalIgnoreCase);
 // Files Media Foundation could not play. They use the WPF player instead.
 public static readonly HashSet<string> Refused=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly string file;readonly List<View> views=new List<View>();readonly AutoResetEvent wake=new AutoResetEvent(false);
 volatile bool stop;Thread worker;Flat.Link link;readonly System.Windows.Threading.Dispatcher ui=System.Windows.Threading.Dispatcher.CurrentDispatcher;
 public static bool Cat(string path){return String.Equals(System.IO.Path.GetFileName(path),"Lonely Cat 120.mp4",StringComparison.OrdinalIgnoreCase);}
 readonly bool cat;
 Reel(string path){file=path;cat=Cat(path);}
 public static View Open(string path,P window,D.Size size,Action failed){
 var view=new View(new Flat(window,size,3),failed);Reel reel;
 if(!open.TryGetValue(path,out reel)||reel.link.Lost){reel=open[path]=new Reel(path){link=Flat.Link.Open()};}
 view.reel=reel;lock(reel.views)reel.views.Add(view);
 if(reel.worker==null){reel.worker=new Thread(reel.Run){IsBackground=true,Name="Drift video"};reel.worker.SetApartmentState(ApartmentState.MTA);reel.worker.Start();}
 reel.wake.Set();return view;
 }
 void Remove(View view){
 bool last;lock(views){views.Remove(view);last=views.Count==0;}
 if(!last){wake.Set();return;}
 Reel now;if(open.TryGetValue(file,out now)&&now==this)open.Remove(file);
 stop=true;wake.Set();worker.Join();lock(link.gate)link.Close();wake.Dispose();
 }
 static T Fn<T>(P o,int slot) where T:class{return Stage.Fn<T>(o,slot);}
 void Run(){
 P manager=Z,attributes=Z,factory=Z,engine=Z,notify=Z;var events=new Events{wake=wake};
 try{
 Stage.Check(MFStartup(0x20070,1));
 int token;Stage.Check(MFCreateDXGIDeviceManager(out token,out manager));Stage.Check(Fn<Reset>(manager,7)(manager,link.dev,token));
 Stage.Check(MFCreateAttributes(out attributes,3));
 notify=Marshal.GetComInterfaceForObject(events,typeof(IEngineNotify));
 Guid key=new Guid("c60381b8-83a4-41f8-a3d0-de05076849a9");Stage.Check(Fn<SetObject>(attributes,27)(attributes,ref key,notify));
 key=new Guid("065702da-1094-486d-8617-ee7cc4ee4648");Stage.Check(Fn<SetObject>(attributes,27)(attributes,ref key,manager));
 key=new Guid("5066893c-8cf9-42bc-8b8a-472212e52726");Stage.Check(Fn<SetInt>(attributes,21)(attributes,ref key,87));
 Guid cls=new Guid("b44392da-499b-446b-a4cb-005fead0e6d5"),iid=new Guid("4d645ace-26aa-4688-9be1-df3516990b93");
 Stage.Check(CoCreateInstance(ref cls,Z,1,ref iid,out factory));Stage.Check(Fn<Create>(factory,3)(factory,0,attributes,out engine));
 Fn<SetFlag>(engine,31)(engine,true);Fn<SetFlag>(engine,35)(engine,true);Stage.Check(Fn<SetText>(engine,6)(engine,file));
 Play(engine,events);
 }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);events.error=true;}
 finally{
 if(engine!=Z){Fn<Call>(engine,42)(engine);Marshal.Release(engine);}
 foreach(var o in new[]{factory,attributes,notify,manager})if(o!=Z)Marshal.Release(o);
 }
 if(events.error&&!stop&&!link.Lost)ui.BeginInvoke(new Action(delegate{
 if(stop)return;Refused.Add(file);View[] all;lock(views)all=views.ToArray();foreach(var v in all)v.fail();
 }));
 }
  [DllImport("kernel32.dll")]static extern P CreateWaitableTimerEx(P attrs,string name,int flags,int access);
 [DllImport("kernel32.dll")]static extern bool SetWaitableTimer(P h,ref long when,int period,P cb,P arg,bool wakePC);
 [DllImport("kernel32.dll")]static extern int WaitForSingleObject(P h,int timeout);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(P h);
 void Play(P engine,Events events){
 P timer=cat?CreateWaitableTimerEx(Z,null,2,0x100002):Z;
 try{Pump(engine,events,timer);}finally{if(timer!=Z)CloseHandle(timer);}
 }
 void Pump(P engine,Events events,P timer){
 var tick=Fn<Tick>(engine,44);var transfer=Fn<Transfer>(engine,43);bool playing=false,muted=true,drawn=false;int w=0,h=0;
 var clock=System.Diagnostics.Stopwatch.StartNew();
 while(!stop&&!events.error){
 View[] all;lock(views)all=views.ToArray();
 bool on=all.Any(v=>v.active),quiet=!all.Any(v=>v.active&&!v.quiet);
 if(quiet!=muted){muted=quiet;Fn<SetFlag>(engine,35)(engine,muted);}
 if(on!=playing){playing=on;Stage.Check(Fn<Call>(engine,on?32:33)(engine));}
 if(!events.ready){wake.WaitOne(200);continue;}
 if(w==0){if(Fn<NativeSize>(engine,40)(engine,out w,out h)<0||w<1||h<1){w=0;events.ready=false;continue;}}
 long time;bool fresh=tick(engine,out time)==0,stale=all.Any(v=>v.stale);
 if(fresh||stale&&drawn){
  drawn=true;double now=clock.Elapsed.TotalSeconds;
 lock(link.gate)foreach(var v in all)if(v.active&&fresh||v.stale){
 int rate=Math.Max(1,Math.Min(Vista.Rate,v.hz));
  // Use a frame divider for this 120 fps source, independent of polling jitter.
 if(cat&&fresh){
 v.phase+=rate;
 if(v.phase<120&&!v.stale)continue;
 v.phase=v.stale?0:v.phase-120;
 }
 
 Draw(engine,transfer,v,w,h);
 if(!v.stale)v.frames++;
 if(now-v.start>=1){v.stats=(v.frames/(now-v.start)).ToString("0.0")+"/"+rate;v.start=now;v.frames=0;}
 }
 }
 // Follow the compositor while playing. Paused video costs nothing.
 if(!playing&&drawn&&!all.Any(v=>v.stale))wake.WaitOne();else if(!playing&&!drawn)wake.WaitOne(50); else if(timer!=Z){
 // DwmFlush can block the shared decoder until the slower display refreshes.
 long delay=fresh?-32000L:-13000L;
 if(SetWaitableTimer(timer,ref delay,0,Z,Z,false))WaitForSingleObject(timer,12);else wake.WaitOne(2);
 }else if(DwmFlush()!=0)wake.WaitOne(8);
 }}
 void Draw(P engine,Transfer transfer,View v,int w,int h){
 D.Rectangle at;var canvas=Flat.Place(v.flat.Screen,w,h,v.fit,out at);v.flat.Resize(canvas);
 // Crop in the source, because the target must stay inside the canvas.
 var seen=D.Rectangle.Intersect(at,new D.Rectangle(D.Point.Empty,canvas));
 float* src=stackalloc float[4];src[0]=(seen.Left-at.Left)/(float)at.Width;src[1]=(seen.Top-at.Top)/(float)at.Height;src[2]=(seen.Right-at.Left)/(float)at.Width;src[3]=(seen.Bottom-at.Top)/(float)at.Height;
 int* dst=stackalloc int[4];dst[0]=seen.Left;dst[1]=seen.Top;dst[2]=seen.Right;dst[3]=seen.Bottom;int black=unchecked((int)0xff000000);
 Stage.Check(transfer(engine,v.flat.Back,src,dst,&black));
 if(cat)v.flat.Clock();
 int hr=v.flat.Show();// A busy display gets the current frame on the next pass.
 if(hr==0)v.stale=false;else if(hr==unchecked((int)0x887a000a))v.stale=true;else if(hr<0)Stage.Check(hr);
 }
}
// A child window inside the control window for the video preview.
sealed class VideoPane:HwndHost{
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern P CreateWindowEx(int ex,string cls,string name,int style,int x,int y,int w,int h,P parent,P menu,P instance,P data);
 [DllImport("user32.dll")]static extern bool DestroyWindow(P h);
 readonly Func<P,D.Size,Reel.View> open;Reel.View view;bool on,mute=true;Stretch fit=Stretch.UniformToFill;P window;D.Size size;
 public VideoPane(Func<P,D.Size,Reel.View> start){open=start;}
 protected override HandleRef BuildWindowCore(HandleRef parent){window=CreateWindowEx(0x20,"static","",0x46000000,0,0,1,1,parent.Handle,P.Zero,P.Zero,P.Zero);return new HandleRef(this,window);}
 protected override void OnWindowPositionChanged(System.Windows.Rect r){
 base.OnWindowPositionChanged(r);
 // The rectangle is in device pixels already.
 var now=new D.Size((int)Math.Round(r.Width),(int)Math.Round(r.Height));if(now==size||now.Width<2||now.Height<2)return;
 size=now;if(view!=null){view.Resize(size);return;}
 view=open(window,size);view.Update(on,mute,fit);
 }
 public void Update(bool play,bool quiet,Stretch mode){on=play;mute=quiet;fit=mode;if(view!=null)view.Update(on,mute,fit);}
 protected override void DestroyWindowCore(HandleRef h){if(view!=null)view.Dispose();view=null;DestroyWindow(h.Handle);}
}
