using System;
using System.Runtime.InteropServices;
using D=System.Drawing;
using DI=System.Drawing.Imaging;
using P=System.IntPtr;

// An independent, transparent DirectComposition layer. The video stays on the GPU.
sealed unsafe partial class Flat {
 delegate int AddChild(P obj,P child,bool above,P reference);
 P overlay,layer,pixels;
 Stage.Swap flip;
 const int W=640,H=312;
 D.Bitmap clockImage;
 int minute=-1,lastDraw;
 bool visible;
 D.Size positioned;
 void BeginClock(){
 Guid fid=new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"),tex=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");P factory;
 Stage.Check(CreateDXGIFactory1(ref fid,out factory));
 try{
 int* d=stackalloc int[12];for(int i=0;i<12;i++)d[i]=0;
 d[0]=W;d[1]=H;d[2]=87;d[4]=1;d[6]=32;d[7]=2;d[9]=3;d[10]=1;
 Stage.Check(Stage.Fn<Stage.Chain>(factory,24)(factory,link.dev,d,Z,out overlay));
 }finally{Marshal.Release(factory);}
 Stage.Check(Stage.Fn<Stage.GetBuffer>(overlay,9)(overlay,0,ref tex,out pixels));
 flip=Stage.Fn<Stage.Swap>(overlay,8);
 Stage.Check(Stage.Fn<NewVisual>(compositor,7)(compositor,out layer));
 Stage.Check(Stage.Fn<SetPointer>(layer,15)(layer,overlay));
 Stage.Check(Stage.Fn<AddChild>(visual,16)(visual,layer,true,Z));
 clockImage=new D.Bitmap(W,H,DI.PixelFormat.Format32bppPArgb);
 }
 void PositionClock(){
 float* m=stackalloc float[6];float scale=Math.Min(screen.Height/1380f,screen.Width/1024f);
 m[0]=scale*canvas.Width/screen.Width;m[3]=scale*canvas.Height/screen.Height;
 m[1]=m[2]=0;m[4]=(canvas.Width-W*m[0])/2;m[5]=canvas.Height*.042f;
 Stage.Check(Stage.Fn<SetMatrix>(layer,8)(layer,m));Stage.Check(Stage.Fn<Call>(compositor,3)(compositor));
 positioned=screen;
 }
 static void Label(D.Graphics g,string text,float font,float y){
 using(var face=new D.Font("Segoe UI",font,D.FontStyle.Regular,D.GraphicsUnit.Pixel))
 using(var shadow=new D.SolidBrush(D.Color.FromArgb(165,0,23,25)))
 using(var ink=new D.SolidBrush(D.Color.FromArgb(250,234,255,248)))
 using(var format=new D.StringFormat{Alignment=D.StringAlignment.Center}){
 for(int i=1;i<=3;i++)g.DrawString(text,face,shadow,W/2+i*.45f,y+i,format);
 g.DrawString(text,face,ink,W/2,y,format);
 }}
 public void Clock(){
 if(overlay==Z)BeginClock();
 if(positioned!=screen)PositionClock();
 int tick=Environment.TickCount;
 if(visible&&unchecked(tick-lastDraw)<30)return;
 lastDraw=tick;Listen.Want(1);
 DateTime now=DateTime.Now;var levels=Listen.Levels;
 int stamp=now.DayOfYear*1440+now.Hour*60+now.Minute;
 bool moving=false;for(int i=0;i<levels.Length;i++)if(levels[i]>.01f){moving=true;break;}
 if(visible&&stamp==minute&&!moving&&!hadSound)return;
 hadSound=moving;
 using(var g=D.Graphics.FromImage(clockImage)){
 g.TextRenderingHint=D.Text.TextRenderingHint.AntiAliasGridFit;
 if(minute!=stamp){
 minute=stamp;g.Clear(D.Color.Transparent);
 Label(g,now.ToString("HH:mm"),146,-9);
 Label(g,now.ToString("dddd   ·   d MMMM").ToUpper(),32,166);
 }
 g.CompositingMode=D.Drawing2D.CompositingMode.SourceCopy;
 g.FillRectangle(D.Brushes.Transparent,0,214,W,H-214);
 g.CompositingMode=D.Drawing2D.CompositingMode.SourceOver;
 using(var shade=new D.SolidBrush(D.Color.FromArgb(155,1,34,34))){
 for(int i=-31;i<=31;i++){
 int b=2*Math.Abs(i),height=4+(int)(40*(levels[b]+levels[b+1])),x=W/2+8*i-2,y=261-height/2;
 g.FillRectangle(shade,x+1,y+2,5,height+1);g.FillRectangle(D.Brushes.Honeydew,x,y,5,height);
 }}
 }
 var data=clockImage.LockBits(new D.Rectangle(0,0,W,H),DI.ImageLockMode.ReadOnly,DI.PixelFormat.Format32bppPArgb);
 try{Stage.Fn<Upload>(link.ctx,48)(link.ctx,pixels,0,null,data.Scan0,data.Stride,0);}finally{clockImage.UnlockBits(data);}
 visible=flip(overlay,0,8)==0;
 }
 bool hadSound;
 void EndClock(){
 if(clockImage!=null)clockImage.Dispose();
 foreach(var o in new[]{layer,pixels,overlay})if(o!=Z)Marshal.Release(o);
 layer=pixels=overlay=Z;
 }
}
