using System;
using System.Collections.Generic;
using System.Linq;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Particles from the scene's own description: petals, fog, light, flames and the mouse trail.
sealed class Sparks{
 struct Bit{public float x,y,vx,vy,size,life,age,r,g,b,a,rx,ry,rz,wx,wy,wz;public int frame;}
 sealed class Range{
 readonly double[] lo,hi;readonly double power;
 public Range(Map m,string low,string high){lo=List(m,"min",low);hi=List(m,"max",high);power=Look.Num(Package.Get(m,"exponent"),1);}
 public double Pick(Random r,int i){double a=lo[Math.Min(i,lo.Length-1)],b=hi[Math.Min(i,hi.Length-1)];return a+(b-a)*(power==1?r.NextDouble():Math.Pow(r.NextDouble(),power));}
 }
 static double[] List(Map m,string key,string other){var v=Package.Get(m,key);var a=Look.List(v==null?other:Convert.ToString(v,System.Globalization.CultureInfo.InvariantCulture));return a.Length==0?new double[]{0}:a;}
 static double Num(Map m,string key,double other){return Look.Num(Package.Get(m,key),other);}
 // One initializer or operator, with its numbers read once.
 sealed class Rule{
 public string name;public Range range;public double[] a,b;public double from,to,x,y,lo,hi,scale,time,early,late;public bool single;
 public Rule(Map m){
 name=Package.Get(m,"name") as string??"";string n=name;
 range=n=="colorrandom"?new Range(m,"255 255 255","255 255 255"):n=="alpharandom"?new Range(m,"0.05","1"):n=="lifetimerandom"?new Range(m,"0","1"):n=="sizerandom"?new Range(m,"0","20"):n=="rotationrandom"?new Range(m,"0 0 0","0 0 6.283"):n=="angularvelocityrandom"?new Range(m,"0 0 -5","0 0 5"):new Range(m,"-32 -32 0","32 32 0");
 single=List(m,"max","0 0 6.283").Length<2;from=Num(m,"starttime",0);to=Num(m,"endtime",1);
 if(n=="colorrandom"){a=List(m,"min","255 255 255");b=List(m,"max","255 255 255");}
 else if(n=="colorchange"){a=List(m,"startvalue","1 1 1");b=List(m,"endvalue","1 1 1");}
 else if(n=="sizechange"||n=="alphachange"){x=Num(m,"startvalue",1);y=Num(m,"endvalue",0);}
 else if(n=="alphafade"){x=Num(m,"fadeintime",.5);y=Num(m,"fadeouttime",.5);}
 else if(n=="movement"){a=List(m,"gravity","0 0 0");x=a[0];y=a.Length>1?a[1]:0;scale=Num(m,"drag",0);}
 else if(n=="turbulentvelocityrandom"){lo=Num(m,"speedmin",100);hi=Num(m,"speedmax",250);time=Num(m,"timescale",1);early=Num(m,"phasemin",0);late=Num(m,"phasemax",.1);x=Num(m,"offset",0);scale=Num(m,"scale",1);}
 else if(n=="mapsequencearoundcontrolpoint"){x=Math.Max(1,Num(m,"count",1));a=List(m,"speedmin","0 0 0");y=a.Length>1?a[1]:0;}
 else if(n=="controlpointattract"||n=="vortex"){if((int)Num(m,"controlpoint",0)!=0)name="";lo=Num(m,"distanceinner",0);hi=Num(m,"distanceouter",500);x=Num(m,"speedinner",0);y=Num(m,"speedouter",0);scale=Num(m,"scale",0);time=Num(m,"threshold",64);}
 }}
 static IEnumerable<Map> Parts(Map m,string key){return (Package.Get(m,key) as object[]??new object[0]).OfType<Map>();}
 public readonly int most,quads;public readonly bool rope,trail,follow,additive;public readonly string sprite;public readonly int frames;
 readonly Map emitter;readonly Rule[] starts,steps;readonly Random random;readonly Bit[] bits;int count;double owed,clock;readonly int seed;
 readonly double rate,distanceMin,distanceMax;readonly double[] directions,origin,tint;
 readonly double lifeScale,sizeScale,speedScale,alphaScale,pushMin,pushMax;readonly bool tinted;
 public Sparks(Map source,Map change,string material,int start){
 seed=start;random=new Random(start);emitter=Parts(source,"emitter").FirstOrDefault()??new Map();
 starts=Parts(source,"initializer").Select(m=>new Rule(m)).ToArray();steps=Parts(source,"operator").Select(m=>new Rule(m)).ToArray();pushMin=Num(emitter,"speedmin",0);pushMax=Num(emitter,"speedmax",0);tinted=change.ContainsKey("colorn");
 double amount=Num(change,"count",1);most=(int)Math.Max(1,Math.Min(1000,Num(source,"maxcount",100)*amount));
 rate=Num(emitter,"rate",10)*amount*Num(change,"rate",1);distanceMin=Num(emitter,"distancemin",0);distanceMax=Num(emitter,"distancemax",0);
 directions=List(emitter,"directions","1 1 0");origin=List(emitter,"origin","0 0 0");tint=List(change,"colorn","1 1 1");
 lifeScale=Num(change,"lifetime",1);sizeScale=Num(change,"size",1);speedScale=Num(change,"speed",1);alphaScale=Num(change,"alpha",1);
 string render=Package.Get(Parts(source,"renderer").FirstOrDefault(),"name") as string??"sprite";rope=render=="rope";trail=render=="spritetrail";
 var control=Parts(source,"controlpoint").FirstOrDefault();follow=((int)Num(control??new Map(),"flags",0)&1)!=0;
 var bitsOf=(material??"").Split('|');sprite=bitsOf[0];additive=bitsOf.Length>1&&bitsOf[1]=="additive";frames=sprite.Contains("petal")||sprite.Contains("lea")?4:1;
 bits=new Bit[most];quads=rope?most*3:most;
 double warm=Math.Min(20,Num(source,"starttime",0));if(!follow)for(double t=0;t<warm;t+=.05)Step(.05,0,0,true);
 }
 static double Hash(int n){n=(n<<13)^n;return 1-((n*(n*n*15731+789221)+1376312589)&0x7fffffff)/1073741824.0;}
 // Smooth noise between -1 and 1.
 double Drift(double t){int i=(int)Math.Floor(t);double k=t-i;k=k*k*(3-2*k);return Hash(i+seed*57)*(1-k)+Hash(i+1+seed*57)*k;}
 void Spawn(double cx,double cy){
 var b=new Bit{life=1,size=20,r=1,g=1,b=1,a=1,frame=random.Next(frames)};
 double angle=random.NextDouble()*Math.PI*2,z=random.NextDouble()*2-1,flat=Math.Sqrt(1-z*z),far=distanceMin+(distanceMax-distanceMin)*random.NextDouble();
 double dx=Math.Cos(angle)*flat*directions[0],dy=Math.Sin(angle)*flat*(directions.Length>1?directions[1]:1),out_=pushMin+(pushMax-pushMin)*random.NextDouble();
 b.x=(float)(origin[0]+dx*far);b.y=(float)((origin.Length>1?origin[1]:0)+dy*far);b.vx=(float)(dx*out_);b.vy=(float)(dy*out_);
 if(follow){b.x+=(float)cx;b.y+=(float)cy;}
 foreach(var m in starts){
 string name=m.name;var r=m.range;
 if(name=="lifetimerandom")b.life=(float)Math.Max(.05,r.Pick(random,0));
 else if(name=="sizerandom")b.size=(float)r.Pick(random,0);
 else if(name=="alpharandom")b.a=(float)r.Pick(random,0);
 else if(name=="velocityrandom"){b.vx+=(float)r.Pick(random,0);b.vy+=(float)r.Pick(random,1);}
 else if(name=="colorrandom"){double k=random.NextDouble();if(m.a.Length>2&&m.b.Length>2){b.r=(float)((m.a[0]+(m.b[0]-m.a[0])*k)/255);b.g=(float)((m.a[1]+(m.b[1]-m.a[1])*k)/255);b.b=(float)((m.a[2]+(m.b[2]-m.a[2])*k)/255);}}
 else if(name=="rotationrandom"){if(m.single)b.rz+=(float)r.Pick(random,0);else{b.rx+=(float)r.Pick(random,0);b.ry+=(float)r.Pick(random,1);b.rz+=(float)r.Pick(random,2);}}
 else if(name=="angularvelocityrandom"){b.wx=(float)r.Pick(random,0);b.wy=(float)r.Pick(random,1);b.wz=(float)r.Pick(random,2);}
 else if(name=="turbulentvelocityrandom"){
 double speed=m.lo+(m.hi-m.lo)*random.NextDouble(),phase=clock*m.time+m.early+(m.late-m.early)*random.NextDouble();
 double way=m.x+Drift(phase*2)*m.scale*Math.PI/2;b.vx+=(float)(-Math.Sin(way)*speed);b.vy+=(float)(Math.Cos(way)*speed);
 }else if(name=="mapsequencearoundcontrolpoint"){double way=(sequence++%m.x)/m.x*Math.PI*2;b.vx+=(float)(-Math.Sin(way)*m.y);b.vy+=(float)(Math.Cos(way)*m.y);}
 }
 // An override color replaces the hue and keeps the brightness.
 if(tinted){float light=b.r*.3f+b.g*.59f+b.b*.11f;b.r=b.g=b.b=light;}
 b.life*=(float)lifeScale;b.size*=(float)sizeScale;b.vx*=(float)speedScale;b.vy*=(float)speedScale;b.a*=(float)alphaScale;
 b.r*=(float)tint[0];b.g*=(float)(tint.Length>1?tint[1]:1);b.b*=(float)(tint.Length>2?tint[2]:1);
 bits[count++]=b;
 }
 int sequence;
 public void Step(double dt,double cx,double cy,bool emit){
 clock+=dt;float d=(float)dt;int keep=0;
 for(int i=0;i<count;i++){
 var b=bits[i];b.age+=d;if(b.age>=b.life)continue;
 foreach(var m in steps){
 string name=m.name;
 if(name=="movement"){
 b.vx+=(float)(m.x*dt);b.vy+=(float)(m.y*dt);if(m.scale>0){float slow=(float)Math.Max(0,1-m.scale*dt);b.vx*=slow;b.vy*=slow;}
 b.x+=b.vx*d;b.y+=b.vy*d;
 }else if(name=="angularmovement"){b.rx+=b.wx*d;b.ry+=b.wy*d;b.rz+=b.wz*d;}
 else if(name=="controlpointattract"||name=="vortex"){
 double x=(follow?cx:0)-b.x,y=(follow?cy:0)-b.y,len=Math.Sqrt(x*x+y*y);if(len<.001)continue;x/=len;y/=len;
 if(name=="vortex"){double k=Math.Min(1,Math.Max(0,(len-m.lo)/Math.Max(.001,m.hi-m.lo))),t=(m.x*(1-k)+m.y*k)*dt;b.vx+=(float)(y*t);b.vy+=(float)(-x*t);}
 else if(len<m.time){double t=m.scale*dt;b.vx+=(float)(x*t);b.vy+=(float)(y*t);}
 }}
 bits[keep++]=b;
 }
 count=keep;if(!emit){owed=0;return;}
 owed=Math.Min(owed+rate*dt,most);while(owed>=1){owed--;if(count<most)Spawn(cx,cy);}
 }
 // Size and color over a particle's life.
 void Age(Bit b,out double size,out double r,out double g,out double bl,out double a){
 size=b.size;r=b.r;g=b.g;bl=b.b;a=b.a;double t=b.age/b.life;
 foreach(var m in steps){
 string name=m.name;
 if(name=="alphafade"){if(t<m.x)a*=t/m.x;if(t>m.y)a*=(1-t)/Math.Max(.0001,1-m.y);}
 else if(name=="sizechange"||name=="colorchange"||name=="alphachange"){
 double k=Math.Min(1,Math.Max(0,(t-m.from)/Math.Max(.0001,m.to-m.from)));
 if(name=="colorchange"){if(m.a.Length>2&&m.b.Length>2){r*=m.a[0]+(m.b[0]-m.a[0])*k;g*=m.a[1]+(m.b[1]-m.a[1])*k;bl*=m.a[2]+(m.b[2]-m.a[2])*k;}}
 else{double v=m.x+(m.y-m.x)*k;if(name=="sizechange")size*=v;else a*=v;}
 }}}
 static void Corner(float[] v,ref int at,double x,double y,double u,double w,double r,double g,double b,double a){v[at++]=(float)x;v[at++]=(float)y;v[at++]=(float)u;v[at++]=(float)w;v[at++]=(float)r;v[at++]=(float)g;v[at++]=(float)b;v[at++]=(float)a;}
 // Four corners of eight floats per quad. Returns the number of quads.
 public int Write(float[] v){
 int at=0;double size,r,g,b,a;
 if(rope){
 double lx=0,ly=0,rx=0,ry=0,lr=0,lg=0,lb=0,la=0;bool open=false;
 for(int i=0;i+1<count;i++){
 var p0=bits[Math.Max(0,i-1)];var p1=bits[i];var p2=bits[i+1];var p3=bits[Math.Min(count-1,i+2)];double s1,s2,r1,g1,b1,a1,r2,g2,b2,a2;Age(p1,out s1,out r1,out g1,out b1,out a1);Age(p2,out s2,out r2,out g2,out b2,out a2);
 for(int j=0;j<3;j++){
 double t=j/3.0,t2=t*t,t3=t2*t;
 double x=.5*(2*p1.x+(p2.x-p0.x)*t+(2*p0.x-5*p1.x+4*p2.x-p3.x)*t2+(3*p1.x-p0.x-3*p2.x+p3.x)*t3),y=.5*(2*p1.y+(p2.y-p0.y)*t+(2*p0.y-5*p1.y+4*p2.y-p3.y)*t2+(3*p1.y-p0.y-3*p2.y+p3.y)*t3);
 double dx=(p2.x-p0.x)+2*(2*p0.x-5*p1.x+4*p2.x-p3.x)*t+3*(3*p1.x-p0.x-3*p2.x+p3.x)*t2,dy=(p2.y-p0.y)+2*(2*p0.y-5*p1.y+4*p2.y-p3.y)*t+3*(3*p1.y-p0.y-3*p2.y+p3.y)*t2,len=Math.Max(.0001,Math.Sqrt(dx*dx+dy*dy));
 double w=(s1+(s2-s1)*t)*.5,nx=-dy/len*w,ny=dx/len*w,cr=r1+(r2-r1)*t,cg=g1+(g2-g1)*t,cb=b1+(b2-b1)*t,ca=a1+(a2-a1)*t;
 if(open){Corner(v,ref at,lx,ly,0,0,lr,lg,lb,la);Corner(v,ref at,x-nx,y-ny,0,1,cr,cg,cb,ca);Corner(v,ref at,x+nx,y+ny,1,1,cr,cg,cb,ca);Corner(v,ref at,rx,ry,1,0,lr,lg,lb,la);}
 lx=x-nx;ly=y-ny;rx=x+nx;ry=y+ny;lr=cr;lg=cg;lb=cb;la=ca;open=true;
 }}
 return at/32;
 }
 for(int i=0;i<count;i++){
 var p=bits[i];Age(p,out size,out r,out g,out b,out a);if(a<=0||size<=0)continue;
 double ax,ay,bx,by,h=size*.5;
 if(trail){double s=Math.Sqrt(p.vx*p.vx+p.vy*p.vy),ux=s<.001?0:p.vx/s,uy=s<.001?1:p.vy/s,tall=h+Math.Min(h,s*.05*.5);ax=uy*h;ay=-ux*h;bx=ux*tall;by=uy*tall;}
 else{
 double cx=Math.Cos(p.rx),sx=Math.Sin(p.rx),cy=Math.Cos(p.ry),sy=Math.Sin(p.ry),cz=Math.Cos(p.rz),sz=Math.Sin(p.rz);
 ax=cy*cz*h;ay=cy*sz*h;bx=(sx*sy*cz-cx*sz)*h;by=(sx*sy*sz+cx*cz)*h;
 }
 double u=frames>1?p.frame%2*.5:0,w=frames>1?p.frame/2*.5:0,span=frames>1?.5:1;
 Corner(v,ref at,p.x-ax+bx,p.y-ay+by,u,w,r,g,b,a);Corner(v,ref at,p.x-ax-bx,p.y-ay-by,u,w+span,r,g,b,a);Corner(v,ref at,p.x+ax-bx,p.y+ay-by,u+span,w+span,r,g,b,a);Corner(v,ref at,p.x+ax+bx,p.y+ay+by,u+span,w,r,g,b,a);
 }
 return at/32;
 }
 // Wallpaper Engine's stock sprites are not part of a scene file, so these are drawn here. Premultiplied BGRA.
 public static byte[] Sprite(string name,out int wide,out int high){
 bool petal=name.Contains("petal")||name.Contains("lea"),fog=name.Contains("fog")||name.Contains("smoke"),shaft=name.Contains("shaft");wide=high=petal?256:fog?256:shaft?256:64;var d=new byte[wide*high*4];
 for(int y=0;y<high;y++)for(int x=0;x<wide;x++){
 double r=1,g=1,b=1,a;
 if(petal){
 int fx=x/128,fy=y/128;double u=(x%128-63.5)/60,v=(y%128-63.5)/60,k=fy*2+fx,wide2=.62+.1*(k%3),bend=.16*(k-1.5);
 u-=bend*(1-v*v);double t=(v+1)*.5,edge=wide2*Math.Pow(Math.Max(0,Math.Sin(Math.PI*Math.Pow(Math.Min(1,Math.Max(0,t)),.72))),.62);
 // A small notch at the tip, as on a cherry petal.
 double notch=v<-.78?Math.Max(0,(.13-Math.Abs(u))*3*(-.78-v)):0;a=v<-1||v>1?0:Math.Min(1,Math.Max(0,(edge-Math.Abs(u))*30-notch*60));
 double vein=.06*Math.Exp(-Math.Abs(u)*22),shadow=.80+.20*(1-t)+.10*u*(k%2==0?1:-1);r=Math.Min(1,shadow*1.06);g=Math.Min(1,shadow*(.70+.22*(1-t))-vein);b=Math.Min(1,shadow*(.82+.14*(1-t))-vein*.6);
 }else if(fog){
 double u=(x-127.5)/127.5,v=(y-127.5)/127.5,rr=Math.Sqrt(u*u+v*v),n=0,amp=.5;
 for(int o=0,f=3;o<5;o++,f*=2,amp*=.55)n+=amp*Cloud(u*f+17*o,v*f+31*o);
 a=Math.Max(0,1-rr);a=a*a*(3-2*a)*Math.Min(1,Math.Max(0,.55+n*.8));r=g=b=1;
 }else if(shaft){
 double u=x/255.0,v=y/255.0,n=0;for(int o=1;o<=4;o++)n+=(.5+.5*Math.Sin(v*Math.PI*2*(o*1.7+1)+o*2.1))/o;
 double along=Math.Sin(Math.PI*Math.Min(1,u*1.15)),across=Math.Sin(Math.PI*v);a=.42*Math.Max(0,along)*Math.Max(0,along)*across*across*Math.Pow(n/2.08,1.7);
 }else{double u=(x-31.5)/32;a=Math.Max(0,1-Math.Abs(u));a=a*a*(3-2*a);}
 int p=(y*wide+x)*4;d[p]=(byte)(255*a*b);d[p+1]=(byte)(255*a*g);d[p+2]=(byte)(255*a*r);d[p+3]=(byte)(255*a);
 }
 return d;
 }
 static double Cloud(double x,double y){
 int i=(int)Math.Floor(x),j=(int)Math.Floor(y);double u=x-i,v=y-j;u=u*u*(3-2*u);v=v*v*(3-2*v);
 Func<int,int,double> h=(p,q)=>Hash(p*73+q*9277+11);
 return (h(i,j)*(1-u)+h(i+1,j)*u)*(1-v)+(h(i,j+1)*(1-u)+h(i+1,j+1)*u)*v;
 }
}
