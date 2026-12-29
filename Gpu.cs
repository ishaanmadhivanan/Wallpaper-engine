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
sealed unsafe class Stage{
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
 delegate void Bind(P o,int start,int count,ref P value);
 delegate void VBuffer(P o,int start,int n,ref P buffer,ref int stride,ref int offset);
 delegate void IBuffer(P o,P buffer,int fmt,int offset);
 delegate void RenderTarget(P o,int n,ref P target,P ds);
 delegate void State(P o,P state,P factors,uint mask);
 delegate void VPort(P o,int n,float* view);
 delegate void Clear(P o,P target,float* color);
 delegate void Update(P o,P resource,int sub,P box,float* src,int row,int slice);
 delegate void Draw(P o,int count,int offset,int b);
 internal delegate int Swap(P o,int sync,int flags);
 internal delegate void Empty(P o);
 struct Initial{public P data;public int pitch,slice;}
 struct Input{public P name;public int semantic,format,slot,offset,kind,step;}
 readonly List<P> resources=new List<P>();
 P Keep(P p){resources.Add(p);return p;}
 internal P dev,ctx;P constants,vs,ps,layout,sampler,blend,raster;bool packed;
 VBuffer vertex;IBuffer index;Bind texture;RenderTarget bindRT;Clear clear;Update update;Draw draw;VPort port;
 const string shader=@"
 cbuffer Scene : register(b0) {float4 screen; float4 transform; float4 origin; float4 bones[512];};
 struct InV {float4 pos:TEXCOORD0;float4 ids:TEXCOORD1;float4 weights:TEXCOORD2;};
 struct OutV{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float2 clipSpace:TEXCOORD1;};
 OutV VS(InV v){
 float3 p=float3(v.pos.xy,1);
 float2 xy=p.xy;
 if(origin.z>0){xy=0;
 [unroll] for(int k=0;k<4;k++){int ix=int(v.ids[k])*2;
 xy+=float2(dot(bones[ix].xyz,p),dot(bones[ix+1].xyz,p))*v.weights[k];}}
 float2 loc=float2(dot(transform.xy,xy),dot(transform.zw,xy))+origin.xy;
 OutV result;result.pos=float4(loc*screen.xy,0,1);result.uv=v.pos.zw;result.clipSpace=loc*screen.zw;return result;}
 Texture2D art:register(t0);SamplerState samp:register(s0);
 float4 PS(OutV v):SV_TARGET{clip(1-abs(v.clipSpace));return art.Sample(samp,v.uv);}";
 void Compile(bool pixel){
 P blob,error;int hr=D3DCompile(shader,(P)shader.Length,null,Z,Z,pixel?"PS":"VS",pixel?"ps_4_0":"vs_4_0",32768,0,out blob,out error);
 if(error!=Z){string msg=Marshal.PtrToStringAnsi(Fn<Blob>(error,3)(error));Marshal.Release(error);if(hr<0)throw new Exception(msg);}
 Check(hr);try{
 P ptr=Fn<Blob>(blob,3)(blob),len=Fn<Blob>(blob,4)(blob),obj;
 Check(Fn<Shader>(dev,pixel?15:12)(dev,ptr,len,Z,out obj));Keep(obj);
 if(pixel){ps=obj;return;}vs=obj;
 var s=Marshal.StringToHGlobalAnsi("TEXCOORD");
 try{Input* inputs=stackalloc Input[3];
 for(int i=0;i<3;i++)inputs[i]=new Input{name=s,semantic=i,slot=0,kind=0,step=0,format=2,offset=i*16};
 Check(Fn<Layout>(dev,11)(dev,inputs,3,ptr,len,out layout));Keep(layout);
 }finally{Marshal.FreeHGlobal(s);}
 }finally{Marshal.Release(blob);}
 }
 P Buffer(int length,int flags,void* src){
 int* desc=stackalloc int[6];desc[0]=length;desc[1]=0;desc[2]=flags;desc[3]=0;desc[4]=0;desc[5]=0;
 var input=new Initial{data=(P)src};P buf;
 Check(Fn<Make>(dev,3)(dev,desc,src==null?null:&input,out buf));return Keep(buf);
 }
 P Texture(int width,int height,byte[] bytes,bool bc7=false){
 int* desc=stackalloc int[11];desc[0]=width;desc[1]=height;desc[2]=1;desc[3]=1;desc[4]=bc7?98:87;desc[5]=1;desc[6]=0;desc[7]=1;desc[8]=8;desc[9]=0;desc[10]=0;
 P tex,view;fixed(byte* data=bytes){
 var init=new Initial{data=(P)data,pitch=width*4,slice=0};
 Check(Fn<Make>(dev,5)(dev,desc,&init,out tex));}
 try{Check(Fn<View>(dev,7)(dev,tex,Z,out view));return Keep(view);}finally{Marshal.Release(tex);}
 }
 delegate int Preferred(P factory,uint index,int preference,ref Guid iid,out P adapter);
 static P PerformanceAdapter(){
 var iid=new Guid("c1b6694f-ff09-44a9-b03c-77900a0a1d17");
 var adapterId=new Guid("29038f61-3839-4626-91fd-086879011a05");
 P factory,adapter;
 if(CreateDXGIFactory1(ref iid,out factory)<0)return Z;
 try{return Fn<Preferred>(factory,29)(factory,0,2,ref adapterId,out adapter)>=0?adapter:Z;}
 finally{Marshal.Release(factory);}
 }
 void Init(bool fast){
 int feature;P selected=fast?PerformanceAdapter():Z;
 int result=D3D11CreateDevice(selected,selected==Z?1:0,Z,32,Z,0,7,out dev,out feature,out ctx);
 if(selected!=Z)Marshal.Release(selected);
 if(result<0&&selected!=Z)result=D3D11CreateDevice(Z,1,Z,32,Z,0,7,out dev,out feature,out ctx);
 Check(result);Keep(dev);Keep(ctx);
 packed=feature>=0xb000;
 // Two displays queue frames on this device, so allow for both.
 Guid dxgi=new Guid("77db970f-6276-48ba-ba28-070143b4392c");P link;
 if(Marshal.QueryInterface(dev,ref dxgi,out link)>=0){Fn<Latency>(link,12)(link,6);Marshal.Release(link);}
 Compile(false);Compile(true);
 constants=Buffer(values.Length*4,4,null);
 int* sm=stackalloc int[13];sm[0]=21;sm[1]=3;sm[2]=3;sm[3]=3;sm[4]=0;sm[5]=1;sm[6]=1;sm[7]=0;sm[8]=0;sm[9]=0;sm[10]=0;sm[11]=0;sm[12]=0;
 Check(Fn<MakeState>(dev,23)(dev,sm,out sampler));Keep(sampler);
 int* bl=stackalloc int[66];for(int i=0;i<66;i++)bl[i]=0;
 bl[2]=1;bl[3]=2;bl[4]=6;bl[5]=1;bl[6]=2;bl[7]=6;bl[8]=1;bl[9]=15;
 Check(Fn<MakeState>(dev,20)(dev,bl,out blend));Keep(blend);
 int* rs=stackalloc int[10];rs[0]=3;rs[1]=1;rs[2]=0;rs[3]=0;rs[4]=0;rs[5]=0;rs[6]=1;rs[7]=0;rs[8]=0;rs[9]=0;
 Check(Fn<MakeState>(dev,22)(dev,rs,out raster));Keep(raster);
 Fn<SetValue>(ctx,43)(ctx,raster);Fn<SetValue>(ctx,17)(ctx,layout);Fn<SetValue>(ctx,24)(ctx,(P)4);
 Fn<Sh>(ctx,11)(ctx,vs,Z,0);Fn<Sh>(ctx,9)(ctx,ps,Z,0);Fn<Bind>(ctx,10)(ctx,0,1,ref sampler);
 Fn<Bind>(ctx,7)(ctx,0,1,ref constants);Fn<State>(ctx,35)(ctx,blend,Z,uint.MaxValue);
 vertex=Fn<VBuffer>(ctx,18);index=Fn<IBuffer>(ctx,19);texture=Fn<Bind>(ctx,8);
 bindRT=Fn<RenderTarget>(ctx,33);clear=Fn<Clear>(ctx,50);update=Fn<Update>(ctx,48);draw=Fn<Draw>(ctx,12);port=Fn<VPort>(ctx,44);
 }
 delegate int Latency(P o,int frames);
 delegate int MakeState(P o,void* desc,out P result);

 sealed class Part{public P vb,ib,srv;public int count;public MobileScene.Layer layer;}
 List<Part> parts=new List<Part>();
 readonly MobileScene.Art art;
 float[] values=new float[12+512*4];
 static void Quad(float[] data,int start,double left,double top,double right,double bottom,double u=1,double v=1){
 for(int i=0;i<4;i++){
 int k=start+i*12;bool r=i>=2,b=i==1||i==2;
 data[k]=(float)(r?right:left);data[k+1]=(float)(b?bottom:top);data[k+2]=(float)(r?u:0);data[k+3]=(float)(b?v:0);
 }}
 Part Create(float[] v,int[] ix,P tex){
 var part=new Part{count=ix.Length,srv=tex};
 fixed(float* pv=v)part.vb=Buffer(v.Length*4,1,pv);
 fixed(int* pi=ix)part.ib=Buffer(ix.Length*4,2,pi);
 return part;
 }
 float[] petals=new float[54*4*12];Part flowers,tint;
 void Prepare(double scale){
 int[] quad={0,1,2,0,2,3};
 var views=new Dictionary<MobileTexture,P>();
 art.Decode((tex,data)=>{
 int shift=art.Shift(tex,scale),wide=tex.width>>shift,high=tex.height>>shift;
 var small=packed?tex.Compress(data,shift):null;
 views[tex]=small!=null?Texture(wide,high,small,true):Texture(wide,high,tex.Pixels(data,shift));
 });
 foreach(var l in art.layers){
 if(art.Skip(l))continue;
 var t=l.tex;int w=t.UsedWidth,h=t.UsedHeight;
 float[] v;int[] ix;
 if(l.rig!=null){v=l.rig.Vertices();ix=new int[l.rig.triangles.Count];l.rig.triangles.CopyTo(ix,0);}
 else{
 v=new float[48];ix=quad;
 double x=l.w*(t.left/(double)t.w-.5),y=l.h*(.5-t.top/(double)t.h);
 Quad(v,0,x,y,x+l.w*w/t.w,y-l.h*h/t.h,w/(double)t.width,h/(double)t.height);
 }
 var p=Create(v,ix,views[t]);p.layer=l;parts.Add(p);
 }
 if(!art.sakura)return;
 var rect=new float[48];Quad(rect,0,0,art.height,art.width,0);
 tint=Create(rect,quad,Texture(1,1,new byte[]{16,10,8,18}));
 var sprite=new byte[64*32*4];
 for(int y=0;y<32;y++)for(int x=0;x<64;x++){
 double dx=(x-31.5)/32,dy=(y-15.5)/16+dx*.19;
 int a=(int)(140*Math.Min(1,Math.Max(0,(1-dx*dx-Math.Abs(dy))*8)));
 int k=(64*y+x)*4;sprite[k]=(byte)(a*.81);sprite[k+1]=(byte)(a*.57);sprite[k+2]=(byte)a;sprite[k+3]=(byte)a;
 }
 int[] list=new int[54*6];for(int i=0;i<list.Length;i++)list[i]=i/6*4+quad[i%6];
 flowers=Create(petals,list,Texture(64,32,sprite));
 }
 void Paint(Part p,double x,double y,double angle,bool rig){
 float c=(float)Math.Cos(angle),s=(float)Math.Sin(angle);
 values[4]=c;values[5]=-s;values[6]=s;values[7]=c;
 values[8]=(float)(x-art.width*.5);values[9]=(float)(y-art.height*.5);values[10]=rig?1:0;
 fixed(float* src=values)update(ctx,constants,0,Z,src,0,0);
 int stride=48,offset=0;vertex(ctx,0,1,ref p.vb,ref stride,ref offset);
 index(ctx,p.ib,42,0);texture(ctx,0,1,ref p.srv);draw(ctx,p.count,0,0);
 }
 // The caller holds the gate.
 internal void Render(P rt,int width,int height,Stretch fit,double time){
 float* view=stackalloc float[6];view[0]=0;view[1]=0;view[2]=width;view[3]=height;view[4]=0;view[5]=1;port(ctx,1,view);
 float* black=stackalloc float[4];black[0]=0;black[1]=0;black[2]=0;black[3]=1;
 bindRT(ctx,1,ref rt,Z);clear(ctx,rt,black);
 double sx=width/art.width,sy=height/art.height;
 if(fit!=Stretch.Fill)sx=sy=fit==Stretch.Uniform?Math.Min(sx,sy):Math.Max(sx,sy);
 values[0]=(float)(2*sx/width);values[1]=(float)(2*sy/height);
 values[2]=(float)(2/art.width);values[3]=(float)(2/art.height);foreach(var p in parts){
 double x,y,a;var l=p.layer;
 art.Motion(l,time,out x,out y,out a);
 if(l.rig!=null)l.rig.Skin(time,values);
 Paint(p,x,y,a*Math.PI/180,l.rig!=null);
 }
 if(flowers!=null){
 Paint(tint,0,0,0,false);
 var rnd=new Random(29);
 for(int i=0;i<54;i++){
 double seed=rnd.NextDouble()*6.28,speed=.018+rnd.NextDouble()*.035;
 double x=(rnd.NextDouble()+time*speed)%1*4340-110;
 double y=art.height-((rnd.NextDouble()+time*speed*.39)%1*2460-80+68*Math.Sin(seed+time*.8));
 double size=.55+rnd.NextDouble()*1.4,scale=.19+.78*Math.Abs(Math.Sin(time*1.8+seed));
 double a=-(seed*60+(i%2==0?32:-41)*time+25*Math.Sin(.6*time+i))*Math.PI/180;
 double c=Math.Cos(a)*size,s=Math.Sin(a)*size;rnd.NextDouble();
 for(int j=0;j<4;j++){int k=i*48+j*12;double u=j>=2?1:0,v=j==1||j==2?1:0;
 petals[k]=(float)(x+(u-.5)*24*c+(v-.5)*12*scale*s);petals[k+1]=(float)(y+(u-.5)*24*s-(v-.5)*12*scale*c);
 petals[k+2]=(float)u;petals[k+3]=(float)v;}
 }
 fixed(float* src=petals)update(ctx,flowers.vb,0,Z,src,0,0);
 Paint(flowers,0,0,0,false);
 }
 }
 internal void Unbind(){P none=Z;bindRT(ctx,1,ref none,Z);Fn<Empty>(ctx,111)(ctx);}
 // Scale that fills the largest connected screen, so mixed displays can share one copy.
 static double Largest(MobileScene.Art art,System.Drawing.Rectangle area){
 double scale=Math.Max(area.Width/art.width,area.Height/art.height);
 foreach(var s in System.Windows.Forms.Screen.AllScreens)scale=Math.Max(scale,Math.Max(s.Bounds.Width/art.width,s.Bounds.Height/art.height));
 return scale;
 }
 public static Stage Acquire(MobileScene.Art art,System.Drawing.Rectangle area,bool fast){
 double scale=Largest(art,area);string key=art.key+"|"+fast+"|"+String.Join(",",art.layers.Select(l=>art.Shift(l.tex,scale)));
 Stage s;
 if(!active.TryGetValue(key,out s)||s.dead){
 s=new Stage(art,scale,fast){key=key};active[key]=s;
 }
 s.users++;return s;
 }
 public volatile bool dead;
 Stage(MobileScene.Art source,double scale,bool fast){art=source;try{Init(fast);Prepare(scale);}catch{Free();throw;}}
 public void Release(){
 if(--users>0)return;
 Stage s;if(key!=null&&active.TryGetValue(key,out s)&&s==this)active.Remove(key);Free();
 }
 void Free(){for(int i=resources.Count-1;i>=0;i--)Marshal.Release(resources[i]);resources.Clear();}
}
// One display: a swap chain, its composition target and a paced render thread.
sealed unsafe class Gpu:IDisposable {
 [DllImport("dxgi.dll")]static extern int CreateDXGIFactory1(ref Guid id,out P factory);
 [DllImport("dcomp.dll",PreserveSig=false)]static extern void DCompositionCreateDevice(P dxgi,ref Guid iid,out IDevice device);
 [DllImport("kernel32.dll",SetLastError=true)]static extern P CreateWaitableTimerEx(P sa,string name,int flags,uint access);
 [DllImport("kernel32.dll")]static extern bool SetWaitableTimer(P timer,ref long due,int period,P cb,P param,bool wake);
 [DllImport("kernel32.dll")]static extern int WaitForSingleObject(P obj,int ms);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(P h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool EnumDisplaySettings(string name,int mode,byte* data);
 static readonly P Z=P.Zero;
 Stage stage;P chain,rt;int width,height;Stage.Swap present;
 IDevice compositor;ITarget target;IVisual visual;
 void Init(P window){
 Guid factoryID=new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0");P factory;
 Stage.Check(CreateDXGIFactory1(ref factoryID,out factory));
 try{int* desc=stackalloc int[12];desc[0]=width;desc[1]=height;desc[2]=87;desc[3]=0;desc[4]=1;desc[5]=0;desc[6]=32;desc[7]=3;desc[8]=0;desc[9]=3;desc[10]=3;desc[11]=0;
 Stage.Check(Stage.Fn<Stage.Chain>(factory,24)(factory,stage.dev,desc,Z,out chain));
 }finally{Marshal.Release(factory);}
 Guid texid=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");P back;
 Stage.Check(Stage.Fn<Stage.GetBuffer>(chain,9)(chain,0,ref texid,out back));
 try{Stage.Check(Stage.Fn<Stage.View>(stage.dev,9)(stage.dev,back,Z,out rt));}finally{Marshal.Release(back);}
 present=Stage.Fn<Stage.Swap>(chain,8);
 var id=typeof(IDevice).GUID;DCompositionCreateDevice(Z,ref id,out compositor);
 compositor.CreateTargetForHwnd(window,true,out target);compositor.CreateVisual(out visual);visual.SetContent(chain);target.SetRoot(visual);compositor.Commit();
 }
 int Show(int flags){lock(stage.gate)return present(chain,0,flags);}
 public static int Hertz(System.Drawing.Rectangle bounds){
 byte* dm=stackalloc byte[220];for(int i=0;i<220;i++)dm[i]=0;*(short*)(dm+68)=220;
 var display=System.Windows.Forms.Screen.FromRectangle(bounds);
 if(EnumDisplaySettings(display.DeviceName,-1,dm)){int hz=*(int*)(dm+184);if(hz>10&&hz<1000)return hz==59?60:hz;}
 return 60;
 }
 public volatile int hz;public volatile int rate;volatile Stretch mode;
 volatile bool stop,dirty;Thread worker;
 AutoResetEvent changed=new AutoResetEvent(false);
 public volatile string status="Starting";public volatile bool failed;
 public void Set(bool play,Stretch fit,int requested){
 int n=play?Math.Min(hz,requested):0;
 if(mode==fit&&rate==n)return;
 if(mode!=fit){mode=fit;dirty=true;}rate=n;changed.Set();
 }
 public Gpu(P hwnd,MobileScene.Art art,System.Drawing.Rectangle area){
 width=area.Width;height=area.Height;hz=Hertz(area);mode=Stretch.UniformToFill;
 stage=Stage.Acquire(art,area,Vista.Rate>60);
 try{
 lock(stage.gate){Init(hwnd);stage.Render(rt,width,height,mode,0);Stage.Check(present(chain,0,0));}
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
 if(fps!=0){time+=Math.Min(.1,now-last);last=now;deadline+=1.0/fps;if(deadline<now)deadline=now;}
 dirty=false;int hr;
 lock(stage.gate){stage.Render(rt,width,height,mode,time);hr=present(chain,0,fps==0?0:8);}
 if(hr==unchecked((int)0x887a000a)&&fps>0&&timer!=Z){for(int retry=0;retry<5&&clock.Elapsed.TotalSeconds+.001<deadline;retry++){long delay=-8500;if(!SetWaitableTimer(timer,ref delay,0,Z,Z,false))break;WaitForSingleObject(timer,10);hr=Show(8);if(hr!=unchecked((int)0x887a000a))break;}}if(hr==0)submitted++;else if(hr!=unchecked((int)0x887a000a))Stage.Check(hr);
 if(fps>0&&now-begin>=2){
 status=(submitted/(now-begin)).ToString("0.0") + "/"+fps;submitted=0;begin=now;
 }
 }
 }catch(Exception e){status="Error "+e.HResult.ToString("X");failed=stage.dead=true;}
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
