using System;
using System.Runtime.InteropServices;
using System.Threading;

[ComImport,Guid("bcde0395-e52f-467c-8e3d-c4579291692e")]class DeviceEnumerator{}
// Declarations keep COM method order. Only called methods need parameters.
[ComImport,Guid("a95664d2-9614-4f35-a746-de8db63617e6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDeviceEnumerator{void EnumAudioEndpoints();[PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out ISoundDevice device);}
[ComImport,Guid("d666063f-1587-4e43-81f1-b948e807363f"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISoundDevice{[PreserveSig]int Activate(ref Guid iid,int context,IntPtr options,[MarshalAs(UnmanagedType.IUnknown)]out object result);void OpenPropertyStore();[PreserveSig]int GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);}
[ComImport,Guid("1cb9ad4c-dbfa-4c32-b178-c2f568a703b2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISoundClient{
 [PreserveSig]int Initialize(int mode,int flags,long duration,long period,IntPtr format,IntPtr session);
 void GetBufferSize();void GetStreamLatency();void GetCurrentPadding();void IsFormatSupported();
 [PreserveSig]int GetMixFormat(out IntPtr format);void GetDevicePeriod();[PreserveSig]int Start();[PreserveSig]int Stop();void Reset();void SetEventHandle();
 [PreserveSig]int GetService(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)]out object service);
}
[ComImport,Guid("c8adbd64-e71e-48a0-a4de-185c395cd317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISoundCapture{[PreserveSig]int GetBuffer(out IntPtr data,out int frames,out int flags,IntPtr position,IntPtr clock);[PreserveSig]int ReleaseBuffer(int frames);[PreserveSig]int GetNextPacketSize(out int frames);}

// Splits sound into 32 bands per channel, from deep bass to treble, each between 0 and 1.
sealed class Spectrum{
 public const int Size=2048,Bands=32;readonly float[][] ring={new float[Size],new float[Size]};int at;
 readonly double[] re=new double[Size],im=new double[Size],window=new double[Size];readonly float[][] level={new float[Bands],new float[Bands]};
 public Spectrum(){for(int i=0;i<Size;i++)window[i]=.5-.5*Math.Cos(2*Math.PI*i/(Size-1));}
 public void Add(float left,float right){ring[0][at]=left;ring[1][at]=right;at=(at+1)%Size;}
 public void Silence(){Array.Clear(ring[0],0,Size);Array.Clear(ring[1],0,Size);}
 static void Transform(double[] re,double[] im){
 int n=re.Length;
 for(int i=1,j=0;i<n;i++){int bit=n>>1;for(;(j&bit)!=0;bit>>=1)j^=bit;j^=bit;if(i<j){double t=re[i];re[i]=re[j];re[j]=t;t=im[i];im[i]=im[j];im[j]=t;}}
 for(int len=2;len<=n;len<<=1){
 double a=-2*Math.PI/len,wr=Math.Cos(a),wi=Math.Sin(a);
 for(int i=0;i<n;i+=len){double cr=1,ci=0;for(int k=0;k<len/2;k++){int p=i+k,q=p+len/2;double xr=re[q]*cr-im[q]*ci,xi=re[q]*ci+im[q]*cr;re[q]=re[p]-xr;im[q]=im[p]-xi;re[p]+=xr;im[p]+=xi;double t=cr*wr-ci*wi;ci=cr*wi+ci*wr;cr=t;}}
 }}
 // Both channels go through one transform: left as the real part, right as the imaginary part.
 public float[] Read(int rate,double seconds,double gain){
 for(int i=0;i<Size;i++){int p=(at+i)%Size;re[i]=ring[0][p]*window[i];im[i]=ring[1][p]*window[i];}
 Transform(re,im);var result=new float[Bands*2];double low=40,high=Math.Min(14000,rate*.45);
 for(int b=0;b<Bands;b++){
 double f0=low*Math.Pow(high/low,b/(double)Bands),f1=low*Math.Pow(high/low,(b+1)/(double)Bands);int i0=Math.Max(1,(int)(f0*Size/rate)),i1=Math.Max(i0+1,(int)Math.Ceiling(f1*Size/rate));double l=0,r=0;
 for(int i=i0;i<i1&&i<Size/2;i++){
 int k=Size-i;double lr=(re[i]+re[k])*.5,li=(im[i]-im[k])*.5,rr=(im[i]+im[k])*.5,ri=(re[k]-re[i])*.5;
 l=Math.Max(l,lr*lr+li*li);r=Math.Max(r,rr*rr+ri*ri);
 }
 // Music has less energy at high pitch, so lift it by 2 dB per octave. Then map 52 dB of range to 0..1.
 double lift=2*Math.Log(f0/low,2);
 for(int c=0;c<2;c++){
 double power=(c==0?l:r)/(Size*Size/16.0),want=Math.Max(0,Math.Min(1,(10*Math.Log10(power+1e-12)+lift+20*Math.Log10(Math.Max(.01,gain))+50)/52));
 float old=level[c][b];double speed=want>old?28:7;level[c][b]=(float)(old+(want-old)*(1-Math.Exp(-speed*seconds)));result[b*2+c]=level[c][b];
 }}
 return result;
 }
}
// Reads the level of whatever the PC is playing. Sound is only measured, never stored or sent anywhere.
// The capture runs only while a visible wallpaper asks for it.
static class Listen{
 static readonly object gate=new object();static Thread worker;static int wanted;static volatile float[] levels=new float[Spectrum.Bands*2];
 public static volatile bool failed;static double gain=1;
 public static float[] Levels{get{return levels;}}
 // Call often. The capture stops two seconds after the last call.
 public static void Want(double sensitivity){
 Thread.VolatileWrite(ref gain,sensitivity);Thread.VolatileWrite(ref wanted,Environment.TickCount);if(worker!=null)return;
 lock(gate)if(worker==null){worker=new Thread(Run){IsBackground=true,Name="Drift sound"};worker.SetApartmentState(ApartmentState.MTA);worker.Start();}
 }
 static bool Asked{get{return unchecked(Environment.TickCount-Thread.VolatileRead(ref wanted))<2000;}}
 static void Run(){
 for(;;){
 try{while(Asked)if(!Capture())for(int i=0;i<30&&Asked;i++)Thread.Sleep(100);}
 catch(Exception){failed=true;for(int i=0;i<30&&Asked;i++)Thread.Sleep(100);}
 levels=new float[Spectrum.Bands*2];
 lock(gate)if(!Asked){worker=null;return;}
 }}
 static void Drop(object o){if(o!=null)Marshal.ReleaseComObject(o);}
 static string Current(IDeviceEnumerator all){ISoundDevice d;string id=null;if(all.GetDefaultAudioEndpoint(0,1,out d)>=0){d.GetId(out id);Drop(d);}return id;}
 static bool Capture(){
 IDeviceEnumerator all=null;ISoundDevice device=null;object client_=null,capture_=null;IntPtr format=IntPtr.Zero;ISoundClient client=null;bool started=false;
 try{
 all=(IDeviceEnumerator)new DeviceEnumerator();if(all.GetDefaultAudioEndpoint(0,1,out device)<0)return false;
 string id;device.GetId(out id);Guid iid=typeof(ISoundClient).GUID;if(device.Activate(ref iid,23,IntPtr.Zero,out client_)<0)return false;client=(ISoundClient)client_;
 if(client.GetMixFormat(out format)<0)return false;
 int tag=(ushort)Marshal.ReadInt16(format),channels=Marshal.ReadInt16(format,2),rate=Marshal.ReadInt32(format,4),bits=Marshal.ReadInt16(format,14);
 if(tag==0xfffe)tag=(ushort)Marshal.ReadInt16(format,24);if(channels<1||rate<8000||!(tag==3&&bits==32||tag==1&&bits==16))return false;
 // Shared mode loopback with a 200 ms buffer.
 if(client.Initialize(0,0x20000,2000000,0,format,IntPtr.Zero)<0)return false;
 iid=typeof(ISoundCapture).GUID;if(client.GetService(ref iid,out capture_)<0)return false;var capture=(ISoundCapture)capture_;if(client.Start()<0)return false;started=true;failed=false;
 var spectrum=new Spectrum();var floats=new float[0];var shorts=new short[0];var clock=System.Diagnostics.Stopwatch.StartNew();double last=0,heard=0,check=0;
 while(Asked){
 int frames;int hr;
 while((hr=capture.GetNextPacketSize(out frames))>=0&&frames>0){
 IntPtr data;int flags;if((hr=capture.GetBuffer(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero))<0)break;int n=frames*channels;
 if((flags&2)!=0)for(int i=0;i<frames;i++)spectrum.Add(0,0);
 else if(tag==3){if(floats.Length<n)floats=new float[n];Marshal.Copy(data,floats,0,n);for(int i=0;i<frames;i++)spectrum.Add(floats[i*channels],floats[i*channels+(channels>1?1:0)]);}
 else{if(shorts.Length<n)shorts=new short[n];Marshal.Copy(data,shorts,0,n);for(int i=0;i<frames;i++)spectrum.Add(shorts[i*channels]/32768f,shorts[i*channels+(channels>1?1:0)]/32768f);}
 capture.ReleaseBuffer(frames);heard=clock.Elapsed.TotalSeconds;
 }
 if(hr<0)return false;
 // Nothing arrives while the PC is silent, so let the bars fall.
 double now=clock.Elapsed.TotalSeconds;if(now-heard>.1)spectrum.Silence();
 levels=spectrum.Read(rate,now-last,Thread.VolatileRead(ref gain));last=now;
 if(now-check>2){check=now;if(Current(all)!=id)return true;}
 Thread.Sleep(12);
 }
 return true;
 }finally{
 if(started)client.Stop();if(format!=IntPtr.Zero)Marshal.FreeCoTaskMem(format);Drop(capture_);Drop(client_);Drop(device);Drop(all);
 }}
}
