using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Linq;
using System.Windows.Media;
using P=System.IntPtr;

// x64 D3D11 and DXGI. Displays showing the same scene share one device and one copy of its textures.
// Every use of the device context, including Present, holds the gate.
sealed unsafe class Stage:ICanvas{
 public readonly object gate=new object();
 static readonly Dictionary<string,Stage> active=new Dictionary<string,Stage>();
 string key;int users;
 [DllImport("d3d11.dll")]static extern int D3D11CreateDevice(P adapter,int driver,P sw,uint flags,P levels,int count,int sdk,out P dev,out int feature,out P ctx);
 [DllImport("dxgi.dll")]static extern int CreateDXGIFactory1(ref Guid id,out P factory);
 [DllImport("d3dcompiler_47.dll",CharSet=CharSet.Ansi)]static extern int D3DCompile(string text,P len,string file,P defs,P inc,string entry,string profile,int flags,int flags2,out P code,out P error);
 static readonly P Z=P.Zero;
 internal static T Fn<T>(P o,int slot) where T:class{return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o),slot*8),typeof(T));}
 internal static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
 delegate int Make(P o,void* desc,void* init,out P handle);
 internal delegate int View(P o,P resource,P desc,out P result);
 delegate int Shader(P o,P ptr,P size,P linkage,out P result);
 delegate P Blob(P o);
 delegate int Layout(P o,void* desc,int n,P ptr,P size,out P result);
 internal delegate int Chain(P o,P device,void* desc,P output,out P result);
 internal delegate int GetBuffer(P o,int idx,ref Guid id,out P result);
 delegate void SetValue(P o,P val);
 delegate void Sh(P o,P shader,P classes,int n);
 delegate void Bind(P o,int start,int count,P* value);
 delegate void VBuffer(P o,int start,int n,ref P buffer,ref int stride,ref int offset);
 delegate void IBuffer(P o,P buffer,int fmt,int offset);
 delegate void RenderTarget(P o,int n,ref P target,P ds);
 delegate void State(P o,P state,P factors,uint mask);
 delegate void VPort(P o,int n,float* view);
 delegate void Clear(P o,P target,float* color);
 delegate void Update(P o,P resource,int sub,int* box,void* src,int row,int slice);
 delegate void DrawIndexed(P o,int count,int offset,int b);
 internal delegate int Swap(P o,int sync,int flags);
 internal delegate void Empty(P o);
 delegate int MakeState(P o,void* desc,out P result);
 delegate int Latency(P o,int frames);
 delegate int Preferred(P factory,uint index,int preference,ref Guid iid,out P adapter);
 struct Initial{public P data;public int pitch,slice;}
 struct Input{public P name;public int semantic,format,slot,offset,kind,step;}
 // One or two COM pointers: a texture view, a pixel shader, or a vertex and index buffer.
 sealed class Res{public P a,b;public int stride,kind;}
 readonly List<P> resources=new List<P>();
 P Keep(P p){resources.Add(p);return p;}
 internal P dev,ctx;P frameBuffer,boneBuffer;readonly P[] vertexShaders=new P[3],layouts=new P[3];bool packed;Scene scene;
 VBuffer vertex;IBuffer index;Bind texture;RenderTarget bindRT;Clear clear;Update update;DrawIndexed draw;VPort port;Sh setVertex,setPixel;SetValue setLayout;
 P Compile(string source,string entry,string profile){
 P blob,error;int hr=D3DCompile(source,(P)source.Length,null,Z,Z,entry,profile,0,0,out blob,out error);
 if(error!=Z){string msg=Marshal.PtrToStringAnsi(Fn<Blob>(error,3)(error));Marshal.Release(error);if(hr<0)throw new Exception("Shader: "+msg);}
 Check(hr);return blob;
 }
 public object Program(int kind,string source){
 if(vertexShaders[kind]==Z){
 P code=Compile(kind==0?Shaders.FlatVertex:kind==1?Shaders.SkinVertex:Shaders.SparkVertex,"VS","vs_4_0"),shader,layout,ptr=Fn<Blob>(code,3)(code),len=Fn<Blob>(code,4)(code);
 try{
 Check(Fn<Shader>(dev,12)(dev,ptr,len,Z,out shader));Keep(shader);
 int n=kind==2?2:3;var name=Marshal.StringToHGlobalAnsi("TEXCOORD");
 try{Input* inputs=stackalloc Input[3];for(int i=0;i<n;i++)inputs[i]=new Input{name=name,semantic=i,slot=0,kind=0,step=0,format=2,offset=i*16};Check(Fn<Layout>(dev,11)(dev,inputs,n,ptr,len,out layout));Keep(layout);}finally{Marshal.FreeHGlobal(name);}
 vertexShaders[kind]=shader;layouts[kind]=layout;
 }finally{Marshal.Release(code);}
 }
 P blob=Compile(source,"PS","ps_4_0"),pixel;
 try{Check(Fn<Shader>(dev,15)(dev,Fn<Blob>(blob,3)(blob),Fn<Blob>(blob,4)(blob),Z,out pixel));}finally{Marshal.Release(blob);}
 return new Res{a=Keep(pixel),kind=kind};
 }
 P Buffer(int length,int flags,bool changes,void* src){
 int* desc=stackalloc int[6];desc[0]=length;desc[1]=changes?0:1;desc[2]=flags;desc[3]=0;desc[4]=0;desc[5]=0;
 var input=new Initial{data=(P)src};P buf;Check(Fn<Make>(dev,3)(dev,desc,src==null?null:&input,out buf));return Keep(buf);
 }
 public object Mesh(float[] vertices,int stride,int[] triangles,bool changes){
 var r=new Res{stride=stride};fixed(float* v=vertices)r.a=Buffer(vertices.Length*4,1,changes,v);fixed(int* t=triangles)r.b=Buffer(triangles.Length*4,2,false,t);return r;
 }
 public object Texture(int wide,int high,Pixels kind,byte[] data){
 int* desc=stackalloc int[11];desc[0]=wide;desc[1]=high;desc[2]=1;desc[3]=1;desc[4]=kind==Pixels.Mask?61:kind==Pixels.Pair?49:kind==Pixels.Packed?98:87;desc[5]=1;desc[6]=0;desc[7]=1;desc[8]=8;desc[9]=0;desc[10]=0;
 P tex,view;fixed(byte* bytes=data){var init=new Initial{data=(P)bytes,pitch=wide*(kind==Pixels.Mask?1:kind==Pixels.Pair?2:4),slice=0};Check(Fn<Make>(dev,5)(dev,desc,&init,out tex));}
 try{Check(Fn<View>(dev,7)(dev,tex,Z,out view));}finally{Marshal.Release(tex);}
 return new Res{a=Keep(view)};
 }
 public void Drop(object resource){var r=(Res)resource;if(r.a!=Z&&resources.Remove(r.a))Marshal.Release(r.a);if(r.b!=Z&&resources.Remove(r.b))Marshal.Release(r.b);r.a=r.b=Z;}
 public void Fill(object mesh,float[] vertices,int count){int* box=stackalloc int[6];box[0]=0;box[1]=0;box[2]=0;box[3]=count*4;box[4]=1;box[5]=1;fixed(float* src=vertices)update(ctx,((Res)mesh).a,0,box,src,0,0);}
 public void Bones(float[] values){fixed(float* src=values)update(ctx,boneBuffer,0,null,src,0,0);}
 public void Draw(object program,object mesh,int indices,float[] frame,object[] textures){
 var p=(Res)program;var m=(Res)mesh;fixed(float* src=frame)update(ctx,frameBuffer,0,null,src,0,0);
 setVertex(ctx,vertexShaders[p.kind],Z,0);setLayout(ctx,layouts[p.kind]);setPixel(ctx,p.a,Z,0);
 P* views=stackalloc P[Shaders.Slots];for(int i=0;i<Shaders.Slots;i++)views[i]=i<textures.Length&&textures[i]!=null?((Res)textures[i]).a:Z;texture(ctx,0,Shaders.Slots,views);
 int stride=m.stride,offset=0;vertex(ctx,0,1,ref m.a,ref stride,ref offset);index(ctx,m.b,42,0);draw(ctx,indices,0,0);
 }
 static P PerformanceAdapter(){
 var iid=new Guid("c1b6694f-ff09-44a9-b03c-77900a0a1d17");var adapterId=new Guid("29038f61-3839-4626-91fd-086879011a05");P factory,adapter;
 if(CreateDXGIFactory1(ref iid,out factory)<0)return Z;
 try{return Fn<Preferred>(factory,29)(factory,0,2,ref adapterId,out adapter)>=0?adapter:Z;}finally{Marshal.Release(factory);}
 }
 void Init(bool fast){
 int feature;P selected=fast?PerformanceAdapter():Z;int result=D3D11CreateDevice(selected,selected==Z?1:0,Z,32,Z,0,7,out dev,out feature,out ctx);
 if(selected!=Z)Marshal.Release(selected);
 // Try the default adapter next, then Windows' software renderer.
 if(result<0&&selected!=Z)result=D3D11CreateDevice(Z,1,Z,32,Z,0,7,out dev,out feature,out ctx);
 if(result<0)result=D3D11CreateDevice(Z,5,Z,32,Z,0,7,out dev,out feature,out ctx);
 Check(result);Keep(dev);Keep(ctx);packed=feature>=0xb000;
 // The displays queue frames on this device, so allow for several.
 Guid dxgi=new Guid("77db970f-6276-48ba-ba28-070143b4392c");P link;if(Marshal.QueryInterface(dev,ref dxgi,out link)>=0){Fn<Latency>(link,12)(link,6);Marshal.Release(link);}
 frameBuffer=Buffer(56*16,4,true,null);boneBuffer=Buffer(512*16,4,true,null);
 P* pair=stackalloc P[2];int* sm=stackalloc int[13];
 for(int i=0;i<2;i++){for(int k=0;k<13;k++)sm[k]=0;sm[0]=21;sm[1]=sm[2]=sm[3]=i==0?3:1;sm[5]=1;sm[6]=1;P sampler;Check(Fn<MakeState>(dev,23)(dev,sm,out sampler));pair[i]=Keep(sampler);}
 Fn<Bind>(ctx,10)(ctx,0,2,pair);pair[0]=frameBuffer;pair[1]=boneBuffer;Fn<Bind>(ctx,7)(ctx,0,2,pair);Fn<Bind>(ctx,16)(ctx,0,1,pair);
 // Premultiplied blending. Additive sprites write zero alpha.
 P state;int* bl=stackalloc int[66];for(int i=0;i<66;i++)bl[i]=0;bl[2]=1;bl[3]=2;bl[4]=6;bl[5]=1;bl[6]=2;bl[7]=6;bl[8]=1;bl[9]=15;Check(Fn<MakeState>(dev,20)(dev,bl,out state));Keep(state);Fn<State>(ctx,35)(ctx,state,Z,uint.MaxValue);
 int* rs=stackalloc int[10];rs[0]=3;rs[1]=1;rs[2]=0;rs[3]=0;rs[4]=0;rs[5]=0;rs[6]=1;rs[7]=0;rs[8]=0;rs[9]=0;Check(Fn<MakeState>(dev,22)(dev,rs,out state));Keep(state);Fn<SetValue>(ctx,43)(ctx,state);Fn<SetValue>(ctx,24)(ctx,(P)4);
 vertex=Fn<VBuffer>(ctx,18);index=Fn<IBuffer>(ctx,19);texture=Fn<Bind>(ctx,8);setVertex=Fn<Sh>(ctx,11);setPixel=Fn<Sh>(ctx,9);setLayout=Fn<SetValue>(ctx,17);
 bindRT=Fn<RenderTarget>(ctx,33);clear=Fn<Clear>(ctx,50);update=Fn<Update>(ctx,48);draw=Fn<DrawIndexed>(ctx,12);port=Fn<VPort>(ctx,44);
 }
 // The caller holds the gate.
 internal void Render(P rt,int width,int height,int fit,global::View view,double step){
 float* area=stackalloc float[6];area[0]=0;area[1]=0;area[2]=width;area[3]=height;area[4]=0;area[5]=1;port(ctx,1,area);
 float* black=stackalloc float[4];black[0]=0;black[1]=0;black[2]=0;black[3]=1;bindRT(ctx,1,ref rt,Z);clear(ctx,rt,black);
 scene.Draw(view,width,height,fit,step);Backdrop();
 }
 internal void Unbind(){P none=Z;bindRT(ctx,1,ref none,Z);Fn<Empty>(ctx,111)(ctx);}
 // The user's own background. It is read and compressed on a worker, then swapped in between frames.
 readonly Package package;readonly double scale;string shown="";volatile bool loading;
 void Backdrop(){
 string want=package.look["newproperty4"];if(want==shown||loading)return;shown=want;
 if(want.Length==0){scene.Background(0,0,Pixels.Color,null);return;}
 loading=true;lock(active)users++;
 ThreadPool.QueueUserWorkItem(delegate{
 int w=0,h=0;byte[] data=null;try{data=Picture.Load(want,package.width,package.height,scale,packed,out w,out h);}catch(Exception){}
 try{lock(gate)if(!dead)scene.Background(w,h,packed?Pixels.Packed:Pixels.Color,data);}catch(Exception){}
 loading=false;Release();
 });
 }
 // Scale that fills the largest connected screen, so mixed displays can share one copy.
 static double Largest(Package art,System.Drawing.Rectangle area){
 double scale=0;foreach(var s in System.Windows.Forms.Screen.AllScreens)scale=Math.Max(scale,Math.Max(s.Bounds.Width/art.width,s.Bounds.Height/art.height));
 return Math.Max(scale,Math.Max(area.Width/art.width,area.Height/art.height));
 }
 public static Stage Acquire(Package art,System.Drawing.Rectangle area,bool fast){
 double scale=Largest(art,area);string key=art.key+"|"+fast+"|"+Look.Text(scale);
 lock(active){
 Stage s;if(!active.TryGetValue(key,out s)||s.dead){s=new Stage(art,scale,fast){key=key};active[key]=s;}
 s.users++;return s;
 }}
 public volatile bool dead;
 Stage(Package art,double detail,bool fast){package=art;scale=detail;try{Init(fast);scene=new Scene(art,this,detail,packed);}catch{Free();throw;}}
 public void Release(){
 lock(active){
 if(--users>0)return;
 Stage s;if(key!=null&&active.TryGetValue(key,out s)&&s==this)active.Remove(key);dead=true;}
 lock(gate)Free();
 }
 void Free(){for(int i=resources.Count-1;i>=0;i--)Marshal.Release(resources[i]);resources.Clear();}
}
// One window: a swap chain, its composition target and a paced render thread.
sealed unsafe class Gpu:IDisposable {
 [DllImport("dxgi.dll")]static extern int CreateDXGIFactory1(ref Guid id,out P factory);
 [DllImport("dcomp.dll",PreserveSig=false)]static extern void DCompositionCreateDevice(P dxgi,ref Guid iid,out IDevice device);
 [DllImport("kernel32.dll",SetLastError=true)]static extern P CreateWaitableTimerEx(P sa,string name,int flags,uint access);
 [DllImport("kernel32.dll")]static extern bool SetWaitableTimer(P timer,ref long due,int period,P cb,P param,bool wake);
 [DllImport("kernel32.dll")]static extern int WaitForSingleObject(P obj,int ms);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(P h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool EnumDisplaySettings(string name,int mode,byte* data);
 static readonly P Z=P.Zero;
 delegate int ResizeBuffers(P o,int count,int width,int height,int format,int flags);
 [DllImport("user32.dll")]static extern bool GetCursorPos(out System.Drawing.Point point);
 [DllImport("user32.dll")]static extern bool ScreenToClient(P window,ref System.Drawing.Point point);
 Stage stage;P chain,rt,window;int width,height;Stage.Swap present;readonly View view=new View();
 IDevice compositor;ITarget target;IVisual visual;
 void Init(P window){
 Guid factoryID=new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0");P factory;
 Stage.Check(CreateDXGIFactory1(ref factoryID,out factory));
 try{int* desc=stackalloc int[12];desc[0]=width;desc[1]=height;desc[2]=87;desc[3]=0;desc[4]=1;desc[5]=0;desc[6]=32;desc[7]=3;desc[8]=0;desc[9]=3;desc[10]=3;desc[11]=0;
 Stage.Check(Stage.Fn<Stage.Chain>(factory,24)(factory,stage.dev,desc,Z,out chain));
 }finally{Marshal.Release(factory);}
 Target();
 present=Stage.Fn<Stage.Swap>(chain,8);
 var id=typeof(IDevice).GUID;DCompositionCreateDevice(Z,ref id,out compositor);
 compositor.CreateTargetForHwnd(window,true,out target);compositor.CreateVisual(out visual);visual.SetContent(chain);target.SetRoot(visual);compositor.Commit();
 }
 void Target(){
 Guid texid=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");P back;
 Stage.Check(Stage.Fn<Stage.GetBuffer>(chain,9)(chain,0,ref texid,out back));
 try{Stage.Check(Stage.Fn<Stage.View>(stage.dev,9)(stage.dev,back,Z,out rt));}finally{Marshal.Release(back);}
 }
 public void Resize(int w,int h){
 if(w==width&&h==height||w<1||h<1)return;
 lock(stage.gate){
 stage.Unbind();if(rt!=Z)Marshal.Release(rt);rt=Z;
 Stage.Check(Stage.Fn<ResizeBuffers>(chain,13)(chain,0,w,h,0,0));width=w;height=h;Target();
 }
 Touch();
 }
 // Draw again even while paused, for example after a setting changed.
 public void Touch(){dirty=true;changed.Set();}
 // Reads the cursor relative to this window. Only its position is used.
 void Mouse(){
 System.Drawing.Point p;view.mouseHere=GetCursorPos(out p)&&ScreenToClient(window,ref p)&&p.X>=0&&p.Y>=0&&p.X<width&&p.Y<height;
 if(view.mouseHere){view.mouseX=p.X/(double)width;view.mouseY=p.Y/(double)height;}
 }
 int Show(int flags){lock(stage.gate)return present(chain,0,flags);}
 public static int Hertz(System.Drawing.Rectangle bounds){
 byte* dm=stackalloc byte[220];for(int i=0;i<220;i++)dm[i]=0;*(short*)(dm+68)=220;
 var display=System.Windows.Forms.Screen.FromRectangle(bounds);
 if(EnumDisplaySettings(display.DeviceName,-1,dm)){int hz=*(int*)(dm+184);if(hz>10&&hz<1000)return hz==59?60:hz;}
 return 60;
 }
 public volatile int hz;public volatile int rate;volatile int mode;
 volatile bool stop,dirty;Thread worker;
 AutoResetEvent changed=new AutoResetEvent(false);
 public volatile string status="Starting";public volatile bool failed;public volatile string problem="";
 public void Set(bool play,Stretch shape,int requested){
 int fit=shape==Stretch.Uniform?1:shape==Stretch.Fill?2:0;
 int n=play?Math.Min(hz,requested):0;
 if(mode==fit&&rate==n)return;
 if(mode!=fit){mode=fit;dirty=true;}rate=n;changed.Set();
 }
 public Gpu(P hwnd,Package art,System.Drawing.Rectangle area){
 window=hwnd;
 width=area.Width;height=area.Height;hz=Hertz(area);
 stage=Stage.Acquire(art,area,Vista.Rate>60);
 try{
 lock(stage.gate){Init(hwnd);stage.Render(rt,width,height,mode,view,0);Stage.Check(present(chain,0,0));}
 worker=new Thread(Loop){IsBackground=true,Name="Drift GPU"};worker.Start();
 }catch{Dispose();throw;}
 }
 void Loop(){
 var timer=CreateWaitableTimerEx(Z,null,2,0x1f0003);
 var clock=Stopwatch.StartNew();double time=0,last=0,deadline=0,begin=0;
 int submitted=0,previous=-1;
 try{
 while(!stop){
 int fps=rate;
 double now=clock.Elapsed.TotalSeconds;
 if(fps!=previous){previous=fps;deadline=last=begin=now;submitted=-1;status=fps==0?"paused":"measuring";}
 if(fps==0&&!dirty){changed.WaitOne();continue;}
 if(fps!=0&&now<deadline){
 long delay=-(long)((deadline-now)*10000000);
 if(timer!=Z&&delay<0&&SetWaitableTimer(timer,ref delay,0,Z,Z,false))WaitForSingleObject(timer,120);
 else Thread.Sleep(1);continue;
 }
 double step=0;if(fps!=0){step=Math.Min(.1,now-last);time+=step;last=now;deadline+=1.0/fps;if(deadline<now)deadline=now;}
 dirty=false;int hr;
 Mouse();view.time=time;lock(stage.gate){stage.Render(rt,width,height,mode,view,step);hr=present(chain,0,fps==0?0:8);}
 if(hr==unchecked((int)0x887a000a)&&fps>0&&timer!=Z){for(int retry=0;retry<5&&clock.Elapsed.TotalSeconds+.001<deadline;retry++){long delay=-8500;if(!SetWaitableTimer(timer,ref delay,0,Z,Z,false))break;WaitForSingleObject(timer,10);hr=Show(8);if(hr!=unchecked((int)0x887a000a))break;}}if(hr==0)submitted++;else if(hr!=unchecked((int)0x887a000a))Stage.Check(hr);
 if(fps>0&&now-begin>=2){
 status=(submitted/(now-begin)).ToString("0.0") + "/"+fps;submitted=0;begin=now;
 }
 }
 }catch(Exception e){status="Error "+e.HResult.ToString("X");problem=e.Message;failed=stage.dead=true;}
 finally{if(timer!=Z)CloseHandle(timer);}
 }
 public void Dispose(){
 stop=true;changed.Set();if(worker!=null)worker.Join();changed.Dispose();
 if(visual!=null)Marshal.ReleaseComObject(visual);if(target!=null)Marshal.ReleaseComObject(target);if(compositor!=null)Marshal.ReleaseComObject(compositor);
 if(stage==null)return;
 lock(stage.gate){if(rt!=Z||chain!=Z)stage.Unbind();if(rt!=Z)Marshal.Release(rt);if(chain!=Z)Marshal.Release(chain);rt=chain=Z;if(!stage.dead&&stage.ctx!=Z)stage.Unbind();}
 stage.Release();stage=null;
 }
}
