using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using P=System.IntPtr;

// Render a user-selected mobile scene locally for video-only players.
static unsafe class Export {
 delegate int Create(P o,int* d,P init,out P tex);
 delegate void Copy(P ctx,P dest,P src);
 struct Pixels { public P data; public int pitch,slice; }
 delegate int Map(P ctx,P res,int ix,int type,int flags,out Pixels map);
 delegate void Unmap(P ctx,P res,int ix);
 static P Texture(Stage stage,int width,int height,bool read){
 int[] desc={width,height,1,1,87,1,0,read?3:0,read?0:32,read?0x20000:0,0};
 P tex;fixed(int* d=desc)Stage.Check(Stage.Fn<Create>(stage.dev,5)(stage.dev,d,P.Zero,out tex));return tex;
 }
 [STAThread]static int Main(string[] args){
 if(args.Length<3){Console.WriteLine("Usage: Export scene.mpkg ffmpeg.exe output.mp4 [nvenc]");return 1;}
 Console.InputEncoding=new System.Text.UTF8Encoding(false);var package=Package.Load(args[0]);var look=package.look;look.Reset();
 foreach(string key in new[]{"newproperty","newproperty3","newproperty11","newproperty7","newproperty10","newproperty12","drift.music","drift.dragonAttack"})look.Set(key,key=="newproperty"||key=="newproperty3"?"0":"false");
 look.Set("drift.motion","true");
 const int w=1920,h=1080,fps=60;
 var stage=Stage.Acquire(package,new System.Drawing.Rectangle(0,0,w,h),true);
 P back=Texture(stage,w,h,false),read=Texture(stage,w,h,true),rt;
 Stage.Check(Stage.Fn<Stage.View>(stage.dev,9)(stage.dev,back,P.Zero,out rt));
 var view=new View();var bytes=new byte[w*h*4];
 string codec=args.Length>3&&args[3]=="nvenc"?"h264_nvenc -preset p5 -cq 19 -b:v 0":"libx264 -crf 18 -preset fast";
 var info=new ProcessStartInfo(args[1],"-nostdin -n -loglevel error -f rawvideo -pixel_format bgra -video_size 1920x1080 -framerate 60 -i pipe:0 -an -c:v "+codec+" -pix_fmt yuv420p -movflags +faststart \""+Path.GetFullPath(args[2])+"\""){UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true};
 try{using(var proc=Process.Start(info)){
 var output=proc.StandardInput.BaseStream;
 for(int i=0;i<40*fps;i++){
 view.time=i/(double)fps;stage.Render(rt,w,h,0,view,1.0/fps);
 Stage.Fn<Copy>(stage.ctx,47)(stage.ctx,read,back);
 Pixels pixels;Stage.Check(Stage.Fn<Map>(stage.ctx,14)(stage.ctx,read,0,1,0,out pixels));
 try{if(pixels.pitch==w*4)Marshal.Copy(pixels.data,bytes,0,bytes.Length);
 else for(int y=0;y<h;y++)Marshal.Copy(P.Add(pixels.data,y*pixels.pitch),bytes,y*w*4,w*4);}
 finally{Stage.Fn<Unmap>(stage.ctx,15)(stage.ctx,read,0);}
 output.Write(bytes,0,bytes.Length);
 if(i%300==0)Console.WriteLine(i/60+" seconds");
 }
 output.Close();proc.WaitForExit();return proc.ExitCode;
 }}finally{Marshal.Release(rt);Marshal.Release(read);Marshal.Release(back);stage.Release();}
 }
}
