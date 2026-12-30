using System;
using System.Windows;
using System.Windows.Media;
using System.Globalization;

sealed class CatPond {
 static SolidColorBrush Ink(uint rgb){var b=new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));b.Freeze();return b;}
 static Geometry Shape(string path){var g=Geometry.Parse(path);g.Freeze();return g;}
 static readonly Brush night=Ink(0x041216),black=Ink(0x061416),mint=Ink(0xb7ffdd),jade=Ink(0x47edac),leaf=Ink(0x0b584c);
 static readonly Brush air=new RadialGradientBrush(Color.FromRgb(33,111,92),Color.FromRgb(4,18,22)){Center=new Point(.5,.97),GradientOrigin=new Point(.5,.97),RadiusX=.6,RadiusY=1.03};
 static readonly Brush water=new RadialGradientBrush(Color.FromRgb(65,225,160),Color.FromRgb(3,18,23)){Center=new Point(.5,.27),GradientOrigin=new Point(.5,.27),RadiusX=.48,RadiusY=.68};
 static readonly Brush halo=new RadialGradientBrush(Color.FromArgb(155,98,255,166),Color.FromArgb(0,98,255,166));
 static readonly Geometry cat=Shape("M -48,0 Q -60,-16 -37,-54 Q -27,-70 -27,-90 Q -50,-101 -45,-128 L -48,-157 Q -35,-153 -22,-141 Q 0,-146 20,-141 Q 32,-155 45,-158 L 43,-127 Q 50,-102 26,-90 Q 24,-68 42,-42 Q 58,-13 47,0 Q 0,7 -48,0 Z");
 static readonly Geometry tail=Shape("M 27,-12 C 80,-1 89,-33 132,-23 S 180,-9 196,-31 C 200,-39 212,-33 206,-22 C 186,12 152,-3 129,-5 S 75,15 27,1 Z");
 static readonly Geometry petal=Shape("M 0,0 Q 6,-13 28,-7 Q 18,4 0,0");
 static readonly Pen ring=new Pen(mint,1.6),edge=new Pen(jade,1.1);
 static readonly Typeface font=new Typeface("Segoe UI Light");
 string stamp;FormattedText time,date;
 static FormattedText Label(string text,int size){return new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,font,size,mint,1.0);}
 public void Draw(DrawingContext d,double w,double h,double t,bool animate){
 if(animate)Listen.Want(1);
 var audio=Listen.Levels;
 double beat=audio[2]*.5+audio[6]*.5;
 double s=h/900,half=w/(2*s);
 d.PushTransform(new MatrixTransform(s,0,0,s,w*.5,0));
 d.DrawRectangle(air,null,new Rect(-half,0,half*2,493));
 var rng=new Random(322);
 for(int i=0;i<50;i++){
 double x=(rng.NextDouble()-.5)*2*half;
 if(Math.Abs(x)<230)continue;
 double thick=4+rng.NextDouble()*42;
 d.PushOpacity(.08+rng.NextDouble()*.42);
 d.DrawLine(new Pen(night,thick),new Point(x,500),new Point(x+100*rng.NextDouble()-50,-30));d.Pop();
 }
 d.DrawRectangle(water,null,new Rect(-half,492,half*2,408));
 d.DrawEllipse(halo,null,new Point(0,526),460+beat*80,174);
 for(int i=0;i<160;i++){
 double x=(rng.NextDouble()-.5)*2*half,y=496+rng.NextDouble()*400;
 d.PushOpacity(.02+.09*Math.Abs(Math.Sin(t+i)));
 d.DrawEllipse(i%3==0?mint:night,null,new Point(x+9*Math.Sin(t+i),y),8+rng.NextDouble()*80,1+rng.NextDouble()*2);d.Pop();
 }
 for(int i=0;i<6;i++){
 double u=(i+t*.72)%6/6,r=68+440*u;
 d.PushOpacity(.85*(1-u));d.DrawEllipse(null,ring,new Point(0,606),r,r*.257);d.Pop();
 }
 d.PushTransform(new MatrixTransform(1,0,0,-1.45,0,610));d.PushOpacity(.34);
 d.DrawGeometry(black,null,cat);d.DrawGeometry(black,null,tail);d.Pop();d.Pop();
 d.PushTransform(new TranslateTransform(0,605));
 d.PushTransform(new RotateTransform(Math.Sin(t*.78)*2,35,0));d.DrawGeometry(black,null,tail);d.Pop();
 d.PushTransform(new ScaleTransform(1,1+.008*Math.Sin(t*1.7)));
 d.DrawGeometry(black,edge,cat);
 for(int j=-1;j<=1;j+=2)for(int k=0;k<3;k++)d.DrawLine(new Pen(black,1.4),new Point(j*34,-110),new Point(j*68,-118+k*9));
 d.Pop();d.Pop();
 for(int i=0;i<56;i++){
 double x=(rng.NextDouble()-.5)*2*half+22*Math.Sin(i+t*.45),y=(rng.NextDouble()*900+t*(i%4+1)*4)%900;
 if(Math.Abs(x)<220&&y<640)continue;
 d.PushOpacity(.25+.24*Math.Sin(i+t));
 if(i%3==0){d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new RotateTransform(i*34+Math.Sin(i+t*.6)*30));d.DrawGeometry(y>500?leaf:jade,null,petal);d.Pop();d.Pop();}
 else{d.DrawEllipse(halo,null,new Point(x,y),15,15);d.DrawEllipse(mint,null,new Point(x,y),2,2);}
 d.Pop();
 }
 var now=DateTime.Now;string key=now.ToString("HH:mm");
 if(stamp!=key){stamp=key;time=Label(key,129);date=Label(now.ToString("dddd   ·   dd MMMM").ToUpper(CultureInfo.CurrentCulture),23);}
 d.DrawText(time,new Point(-time.Width/2,85));d.DrawText(date,new Point(-date.Width/2,251));
 for(int i=0;i<63;i++){
 int n=Math.Abs(i-31)*2;double v=4+50*(audio[n]+audio[n+1])*.5;
 d.DrawRoundedRectangle(mint,null,new Rect((i-31)*5-1.35,344-v*.5,2.7,v),1.35,1.35);
 }
 d.Pop();
 }
}
