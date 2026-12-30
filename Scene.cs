using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

enum Pixels{Mask=1,Pair=2,Color=4,Packed=5}
// What the scene needs from a graphics API.
interface ICanvas{
 object Texture(int wide,int high,Pixels kind,byte[] data);
 // Kind 0 is flat, 1 is skinned, 2 is a particle.
 object Program(int kind,string pixel);
 object Mesh(float[] vertices,int stride,int[] triangles,bool changes);
 void Fill(object mesh,float[] vertices,int count);
 void Bones(float[] values);
 void Draw(object program,object mesh,int indices,float[] frame,object[] textures);
 void Drop(object resource);
}
// The state of one display: its clock, particles and eased mouse position.
sealed class View{
 public double time;public double mouseX=.5,mouseY=.5;public bool mouseHere;internal double easeX=.5,easeY=.5;
 internal readonly Dictionary<object,Sparks> sparks=new Dictionary<object,Sparks>();internal readonly Dictionary<object,float[]> scratch=new Dictionary<object,float[]>();
}
// Draws a package through a canvas. All calls hold the owner's gate.
sealed class Scene{
 const int Head=32,Regs=56;
 sealed class Part{public Node node;public object program,mesh;public int count;public MobileTexture tex;public object[] textures;public List<Effect> effects;public Effect bars,mask;public int style=-2;public bool back,outline;public float[] crop;}
 readonly Package package;readonly ICanvas canvas;readonly double detail;readonly Look look;readonly List<Part> parts=new List<Part>();
 readonly Dictionary<MobileTexture,object> art=new Dictionary<MobileTexture,object>();readonly Dictionary<string,object> programs=new Dictionary<string,object>(),sprites=new Dictionary<string,object>();
 object grain,quad;readonly float[] frame=new float[Regs*4],bones=new float[512*4];
 sealed class Label{public string key;public object texture;public int wide,high;}
 readonly Dictionary<Part,Label> labels=new Dictionary<Part,Label>();readonly Dictionary<Part,object> labelMesh=new Dictionary<Part,object>();
 public static bool IsBars(Effect e){return e.kind=="simple_audio_bars_modified"||e.kind.Contains("audio_bars")||e.values.ContainsKey("Bar Count")||e.values.ContainsKey("栏的条数");}
 public Scene(Package source,ICanvas target,double scale,bool packed){
 package=source;canvas=target;detail=scale;look=source.look;
 var first=package.nodes.FirstOrDefault(n=>n.tex!=null);
 foreach(var node in package.nodes){
 if(node.particle!=null)parts.Add(new Part{node=node});
 else if(node.text){
 int style=-1;if(node.words.script){style=0;if(node.visible.condition!=null){int k;if(Int32.TryParse(node.visible.condition,out k))style=Math.Max(0,(k-1)%Words.styles.Length);}}
 parts.Add(new Part{node=node,style=style});
 }else if(node.compose){foreach(var e in node.effects.Where(IsBars)){int at=node.effects.IndexOf(e);parts.Add(new Part{node=node,bars=e,mask=node.effects.Skip(at+1).FirstOrDefault(m=>m.kind=="opacity")});}}
 else if(node.tex!=null)parts.Add(new Part{node=node,tex=node.tex,back=node==first,effects=node.effects.Where(e=>Shaders.Known(e.kind)).Take(8).ToList()});
 }
 quad=canvas.Mesh(Quad(-.5,-.5,.5,.5,0,1,1,0),48,Square(1),false);
 Build(packed);
 }
 static int[] Square(int n){var ix=new int[n*6];for(int i=0;i<n;i++){int k=i*4;ix[i*6]=k;ix[i*6+1]=k+1;ix[i*6+2]=k+2;ix[i*6+3]=k;ix[i*6+4]=k+2;ix[i*6+5]=k+3;}return ix;}
 // Corners from the lower left to the upper right, with matching texture coordinates.
 static float[] Quad(double x0,double y0,double x1,double y1,double u0,double v0,double u1,double v1){
 var d=new float[48];Action<int,double,double,double,double> set=(i,x,y,u,v)=>{int k=i*12;d[k]=(float)x;d[k+1]=(float)y;d[k+2]=(float)u;d[k+3]=(float)v;};
 set(0,x0,y1,u0,v1);set(1,x0,y0,u0,v0);set(2,x1,y0,u1,v0);set(3,x1,y1,u1,v1);return d;
 }
 object Program(int kind,string source){object p;string key=kind+source;if(!programs.TryGetValue(key,out p))programs[key]=p=canvas.Program(kind,source);return p;}
 void Build(bool packed){
 // Work out which textures the shaders use, then decode the file once.
 var maskKind=new Dictionary<MobileTexture,bool>();
 foreach(var p in parts){
 if(p.tex!=null){
 List<MobileTexture> masks;bool noise;string source=Shaders.Layer(p.node,p.effects,look,out masks,out noise);
 p.program=Program(p.node.rig!=null?1:0,source);p.textures=new object[Shaders.Slots];p.textures[0]=p.tex;for(int i=0;i<masks.Count;i++){p.textures[i+1]=masks[i];maskKind[masks[i]]=true;}if(noise)p.textures[Shaders.Slots-1]="grain";
 var t=p.tex;double sx=t.ScaleX*t.w,sy=t.ScaleY*t.h;const float all=1000;
 p.crop=new[]{(float)(sx/t.width),(float)(sy/t.height),-(float)(t.left/(double)t.width),-(float)(t.top/(double)t.height),
 t.left==0?-all:(float)(t.left/sx),t.top==0?-all:(float)(t.top/sy),t.left+t.width>=t.w?all:(float)((t.left+t.width)/sx),t.top+t.height>=t.h?all:(float)((t.top+t.height)/sy)};
 if(p.node.rig!=null){p.mesh=canvas.Mesh(p.node.rig.vertices,48,p.node.rig.triangles,false);p.count=p.node.rig.triangles.Length;}
 else{
 // Leave room for effects that push pixels past the cropped edge.
 double room=0;foreach(var e in p.effects){double size=e.Get("0.1","strength").At(0,look,0);if(e.kind=="waterwaves"||e.kind=="shake")room+=size*size*1.1;else if(e.kind=="foliagesway"){double k=p.node.w/Math.Max(1,p.node.h)*e.Get("0.3","ratio").At(0,look,0);room+=size*size*.0125*Math.Max(k,1/Math.Max(.01,k));}else if(e.kind=="twirl")room=1;}
 double u0=Math.Max(0,t.left/sx-room),v0=Math.Max(0,t.top/sy-room),u1=Math.Min(1,(t.left+t.width)/sx+room),v1=Math.Min(1,(t.top+t.height)/sy+room);
 p.mesh=canvas.Mesh(Quad((u0-.5)*p.node.w,(.5-v1)*p.node.h,(u1-.5)*p.node.w,(.5-v0)*p.node.h,u0,v1,u1,v0),48,Square(1),false);p.count=6;
 }
 }else if(p.bars!=null){
 var e=p.bars;var mask=p.mask!=null&&p.mask.masks.Length>1?p.mask.masks[1]:null;
 int style=e.kind.Contains("audio_bars")?e.Combo("BAR_STYLE",1):0,remap=e.Combo("V_REMAPPING",0);
 p.program=Program(0,Shaders.Bars(e.Combo("SHAPE",0),style,e.Combo("HOLLOW",0)==1,e.Combo("HID_BTM",0)==1,remap,mask!=null));p.mesh=quad;p.count=6;p.textures=new object[]{null,mask};if(mask!=null)maskKind[mask]=true;
 }else if(p.node.particle!=null){
 var probe=new Sparks(p.node.particle,p.node.tweak,p.node.sprite,p.node.id);object sprite;
 if(!sprites.TryGetValue(probe.sprite,out sprite)){int w,h;var data=Sparks.Sprite(probe.sprite,out w,out h);sprites[probe.sprite]=sprite=canvas.Texture(w,h,Pixels.Color,data);}
 p.program=Program(2,Shaders.Spark);p.mesh=canvas.Mesh(new float[probe.quads*32],32,Square(probe.quads),true);p.textures=new[]{sprite};
 }else p.program=Program(0,Shaders.Words);
 }
 var art_=new HashSet<MobileTexture>(parts.Where(p=>p.tex!=null).Select(p=>p.tex));
 package.Decode(art_.Concat(maskKind.Keys),(tex,data)=>{
 int shift=package.Shift(tex,detail),wide,high;
 if(tex.kind!=5){var small=tex.Mask(data,shift,out wide,out high);art[tex]=canvas.Texture(wide,high,tex.kind==8?Pixels.Pair:Pixels.Mask,small);return;}
 if(!art_.Contains(tex)){
 // Artwork used as a mask only needs its red channel at a quarter of the size.
 int by=MobileTexture.MaxShift;wide=tex.width>>by;high=tex.height>>by;var full=tex.Pixels(data,by);var red=new byte[wide*high];for(int i=0;i<red.Length;i++)red[i]=full[i*4+2];
 art[tex]=canvas.Texture(wide,high,Pixels.Mask,red);return;
 }
 wide=tex.width>>shift;high=tex.height>>shift;var block=packed?tex.Compress(data,shift):null;
 art[tex]=block!=null?canvas.Texture(wide,high,Pixels.Packed,block):canvas.Texture(wide,high,Pixels.Color,tex.Pixels(data,shift));
 });
 var random=new Random(5);var rough=new byte[128*128];random.NextBytes(rough);grain=canvas.Texture(128,128,Pixels.Mask,rough);
 foreach(var p in parts)if(p.textures!=null)for(int i=0;i<p.textures.Length;i++){var t=p.textures[i] as MobileTexture;if(t!=null)p.textures[i]=art[t];else if(p.textures[i] is string)p.textures[i]=grain;}
 }
 static double Turn(double v){v%=Math.PI*2;return v;}
 static double Smooth(double a,double b,double x){double k=Math.Min(1,Math.Max(0,(x-a)/Math.Max(.0001,b-a)));return k*k*(3-2*k);}
 void Reg(int i,double x,double y,double z,double w){i*=4;frame[i]=(float)x;frame[i+1]=(float)y;frame[i+2]=(float)z;frame[i+3]=(float)w;}
 // Depth moves a layer by its distance from the center as well as by the mouse.
 void Shift(Node node,View view,double time,out double x,out double y){
 x=y=0;if(!package.parallax)return;var root=node.Root;double dx=root.depth.At(0,look,time),dy=root.depth.At(1,look,time),k=package.depthAmount,pull=look.Has("drift.depth")?look.Number("drift.depth",1):1;
 double ox=root.origin.At(0,look,time),oy=root.origin.At(1,look,time);
 x=(ox-package.width/2+(.5-view.easeX)*package.width*package.mouseAmount*pull)*dx*k;y=(oy-package.height/2-(.5-view.easeY)*package.height*package.mouseAmount*pull)*dy*k;
 }
 static double Fit(int mode,double sx,double sy){return mode==1?Math.Min(sx,sy):Math.Max(sx,sy);}
 // Finds the draggable layer nearest a point in the scene. Both arguments and results use scene units.
 public static Node Pick(Package package,double x,double y){
 Node best=null;double least=1e18;
 foreach(var n in package.nodes){
 if(!n.Loose||!n.Shown(package.look)||!(n.text||package.nodes.Any(c=>c.parent==n&&c.text&&c.Shown(package.look))))continue;
 var m=n.World(package.look,0);double kx=(n.origin.At(0,package.look,0)-package.width/2)*n.depth.At(0,package.look,0)*package.depthAmount,ky=(n.origin.At(1,package.look,0)-package.height/2)*n.depth.At(1,package.look,0)*package.depthAmount;
 if(!package.parallax)kx=ky=0;double dx=m.x+kx-x,dy=m.y+ky-(n.text?0:80)-y,far=dx*dx+dy*dy*4;if(Math.Abs(dx)<700&&Math.Abs(dy)<260&&far<least){least=far;best=n;}
 }
 return best;
 }
 // Fit is 0 to fill, 1 to fit and 2 to stretch.
 public void Draw(View view,int width,int height,int fit,double step){
 double time=view.time,sx=width/package.width,sy=height/package.height;if(fit!=2)sx=sy=Fit(fit,sx,sy);
 double ease=step<=0?1:1-Math.Exp(-step/Math.Max(.02,package.depthDelay));view.easeX+=((view.mouseHere?view.mouseX:.5)-view.easeX)*ease;view.easeY+=((view.mouseHere?view.mouseY:.5)-view.easeY)*ease;
 bool motion=!look.Has("drift.motion")||look.On("drift.motion"),music=look.Has("drift.music")&&look.On("drift.music");var sound=Listen.Levels;
 if(music&&step>0&&parts.Any(p=>(p.bars!=null||p.effects!=null&&p.effects.Any(e=>e.kind=="pulse"&&e.Combo("AUDIOPROCESSING",0)>0))&&p.node.Shown(look)))Listen.Want(look.Number("drift.gain",1));else if(!music)sound=silence;
 if(test!=null)sound=test;
 bool calm=package.sakura&&!look.On("drift.dragonAttack");
 bool covered=package.sakura&&look["newproperty36"]!="0"&&look["newproperty36"]!="";
 Reg(0,2*sx/width,2*sy/height,2/package.width,2/package.height);
 for(int i=0;i<32;i++)Reg(24+i,sound[i*2],sound[i*2+1],0,0);
 foreach(var p in parts){
 var node=p.node;if(!node.Shown(look)||p.back&&covered)continue;
 double poseTime=PoseTime(node,time,calm,motion);
 double alpha=node.alpha.At(0,look,poseTime);if(alpha<=.001)continue;
 // Red Warbler masks these bars with her full-size silhouette, so they follow her body.
 if(p.bars!=null&&package.sakura&&p.mask!=null){var body=package.nodes.FirstOrDefault(n=>n.id==21);if(body!=null){node=body;p.outline=true;}}
 double x,y;Shift(node,view,poseTime,out x,out y);var m=node.World(look,poseTime);m.x+=x-package.width/2;m.y+=y-package.height/2;
 if(p.tex!=null)Layer(p,m,alpha,time,poseTime,motion,sound);
 else if(p.bars!=null)Bars(p,m,alpha,poseTime);
 else if(node.particle!=null)Particles(p,m,alpha,view,step,sx,sy,width,height);
 else Text(p,m,alpha,view,width/sx*.5,height/sy*.5);
 }}
 void Place(Affine m,double alpha,double additive){Reg(1,m.a,m.c,m.b,m.d);Reg(2,m.x,m.y,Math.Min(1,Math.Max(0,alpha)),additive);}
 // Red Warbler pairs the dragon strike and the crane escape at about 20 seconds.
 // Ease the rigs back through their idle poses. Keep the shader clock independent
 // so flowing textures never reverse or pause at a turn.
 internal static double PoseTime(Node n,double time,bool calm,bool motion){
 if(!calm)return time;
 bool dragon=n.id==266&&n.name=="龙";
 if(dragon&&!motion)return 0;
 // Both flames and the glint fade out for the throw. Sample their stable
 // keyframes, while the flame shaders and live spectrum keep running.
 switch(n.id){
 case 242: case 246: case 391: case 510: case 654:return 10;
 }
 if(dragon||(n.id==403&&n.name=="朱鹤")||(n.id==278&&n.name=="刀")){
 double t=time%40;if(t>20)t=40-t;
 if(t<1)return .5*t*t;
 if(t>19)return 19-.5*(20-t)*(20-t);
 return t-.5;
 }
 return time;
 }
 void Layer(Part p,Affine m,double alpha,double time,double poseTime,bool motion,float[] sound){
 Place(m,alpha,0);for(int i=0;i<8;i++)frame[12+i]=p.crop[i];
 for(int i=0;i<p.effects.Count;i++){
 var e=p.effects[i];double on=e.visible.On(look)?1:0,still=motion?on:0;int k=8+i*2;
 if(e.kind=="waterwaves")Reg(k,Turn(e.Get("5","speed").At(0,look,time)*time),0,0,still);
 else if(e.kind=="twirl")Reg(k,Math.Sin(Turn(e.Get("1","speed").At(0,look,time)*time+e.Get("0","phase").At(0,look,time)*Math.PI*2))*e.Get("1","amount").At(0,look,time),0,0,still);
 else if(e.kind=="shake")Reg(k,Turn(e.Get("1","speed").At(0,look,time)*time),0,0,still);
 else if(e.kind=="foliagesway"){double t=e.Get("5","speeduv").At(0,look,time)*time;Reg(k,Turn(t),Turn(t*-.16161616),Turn(t*.0083333),still);Reg(k+1,Turn(t*-.00019841),Turn(.4-t*.5),Turn(.4+t*.041666666),Turn(.4-t*.0013888889));}
 else if(e.kind=="pulse")Reg(k,Pulse(e,time,sound),0,0,on);
 else if(e.kind=="opacity")Reg(k,e.Get("1","alpha").At(0,look,time),0,0,on);
 else{var c=e.Get("1 0 0","color");Reg(k,c.At(0,look,time),c.At(1,look,time),c.At(2,look,time),on);Reg(k+1,e.Get("1","alpha").At(0,look,time),0,0,0);}
 }
 if(node(p).rig!=null){node(p).rig.Pose(poseTime,bones);canvas.Bones(bones);}
 object[] t2=p.textures;if(p.back&&custom!=null){t2=(object[])p.textures.Clone();t2[0]=custom;frame[12]=frame[13]=1;frame[14]=frame[15]=0;frame[16]=frame[17]=-1000;frame[18]=frame[19]=1000;}
 canvas.Draw(p.program,p.mesh,p.count,frame,t2);
 }
 static Node node(Part p){return p.node;}
 // A pulse follows a range of the music, or a sine wave if it is not tied to sound.
 double Pulse(Effect e,double time,float[] sound){
 int mode=e.Combo("AUDIOPROCESSING",0);
 if(mode==0){var b=e.Get("0 1","bounds");return Math.Pow(Smooth(b.At(0,look,time),b.At(1,look,time),Math.Sin(e.Get("3","speed").At(0,look,time)*time+e.Get("0","phase").At(0,look,time)-Math.PI/2)*.5+.5)*e.Get("1","amount").At(0,look,time),e.Get("1","power").At(0,look,time));}
 int from=(int)Math.Max(0,Math.Min(15,e.Get("0","frequencymin").At(0,look,time))),to=(int)Math.Max(from,Math.Min(15,e.Get("1","frequencymax").At(0,look,time)));double sum=0;
 for(int i=from;i<=to;i++)for(int c=0;c<2;c++)if(mode==3||mode==c+1)sum+=(sound[i*4+c]+sound[i*4+2+c])*.5;
 sum/=(to-from+1)*(mode==3?2:1);var limits=e.Get("0.5 1.0","audiobounds");
 return Math.Min(1,Math.Pow(Smooth(limits.At(0,look,time),limits.At(1,look,time),sum),e.Get("1","audioexponent").At(0,look,time)))*e.Get("1","audioamount").At(0,look,time);
 }
 void Bars(Part p,Affine m,double alpha,double time){
 var e=p.bars;m=(p.outline?new Affine(package.width,0,0,package.height,0,0):new Affine(p.node.w,0,0,p.node.h,0,0))*m;Place(m,alpha,0);
 var color=e.Get("1 1 1","Bar Color","ui_browse_properties_scheme_color");double opacity=e.Get("1","ui_editor_properties_opacity").At(0,look,time);if(opacity<=.001)return;
 var span=e.Get("0 1","Lower/Upper Bar Bounds","栏的上下限");double small=Math.Min(p.node.w,p.node.h);int style=e.kind.Contains("audio_bars")?e.Combo("BAR_STYLE",1):0;
 // A replaced layer blends once in the effect and once on screen.
 if(e.Combo("TRANSPARENCY",1)==1)opacity*=opacity;
 Reg(8,color.At(0,look,time),color.At(1,look,time),color.At(2,look,time),opacity);
 Reg(9,Math.Max(1,e.Get("32","Bar Count","栏的条数").At(0,look,time)),e.Get("0.1","Bar Spacing","栏的间距").At(0,look,time),e.Get("0.2","Border Width").At(0,look,time),e.Get("1",e.Combo("HOLLOW",0)==1?"Radius (Too small will become solid)":"Radius").At(0,look,time));
 Reg(10,e.Get("0.1","Threshold of Hiding").At(0,look,time),e.Get("0","Dynamic Hiding Threshold").At(0,look,time),span.At(0,look,time),span.At(1,look,time));
 Reg(11,p.node.w/Math.Max(1,p.node.h),style==1?.75/Math.Max(1,small):.001,p.mask==null?1:p.mask.Get("1","alpha").At(0,look,time),0);
 canvas.Draw(p.program,p.mesh,p.count,frame,p.textures);
 }
 void Particles(Part p,Affine m,double alpha,View view,double step,double sx,double sy,int width,int height){
 Sparks s;if(!view.sparks.TryGetValue(p,out s)){view.sparks[p]=s=new Sparks(p.node.particle,p.node.tweak,p.node.sprite,p.node.id);view.scratch[p]=new float[s.quads*32];}
 double cx=0,cy=0;if(s.follow){double px=(view.mouseX-.5)*width/sx,py=(.5-view.mouseY)*height/sy;m.Inverse().Map(px,py,out cx,out cy);}
 if(step>0)s.Step(Math.Min(.1,step),cx,cy,!s.follow||view.mouseHere);
 var data=view.scratch[p];int n=s.Write(data);if(n==0)return;canvas.Fill(p.mesh,data,n*32);Place(m,alpha,s.additive?1:0);canvas.Draw(p.program,p.mesh,n*6,frame,p.textures);
 }
 static void Hue(double[] c,double turn){
 double max=Math.Max(c[0],Math.Max(c[1],c[2])),min=Math.Min(c[0],Math.Min(c[1],c[2])),d=max-min,h=d<=0?0:max==c[0]?((c[1]-c[2])/d+6)%6:max==c[1]?(c[2]-c[0])/d+2:(c[0]-c[1])/d+4;h=(h/6+turn)%1*6;
 for(int i=0;i<3;i++){double k=((i==0?5:i==1?3:1)+h)%6;c[i]=max-d*Math.Max(0,Math.Min(1,Math.Min(k,4-k)));}
 }
 void Text(Part p,Affine m,double alpha,View view,double halfWide,double halfHigh){
 string text=p.style<0?p.node.words.Words(look):DateTime.Now.ToString((look.On("drift.clock12")?"h":"HH")+"':'mm"+(look.On("drift.seconds")?"':'ss":""),System.Globalization.CultureInfo.InvariantCulture);
 if(String.IsNullOrWhiteSpace(text))return;if(text.Length>200)text=text.Substring(0,200);
 double points=Math.Max(1,p.node.points.At(0,look,view.time))*2.88,big=Math.Sqrt(Math.Abs(m.a*m.d-m.b*m.c)),em=Math.Min(400,Math.Max(8,points*big*detail)),unit=points/em;
 string key=p.style+"|"+em.ToString("0")+"|"+text;Label l;
 if(!labels.TryGetValue(p,out l))labels[p]=l=new Label();
 if(l.key!=key){
 int w,h;byte[] data;l.key=key;
 // A font problem should cost the text, not the wallpaper.
 try{data=Words.Draw(text,p.style,(float)em,out w,out h);}catch(Exception){data=new byte[1];w=h=1;}
 if(l.texture!=null)canvas.Drop(l.texture);l.texture=null;l.texture=canvas.Texture(w,h,Pixels.Mask,data);l.wide=w;l.high=h;
 }
 var c=new[]{p.node.color.At(0,look,view.time),p.node.color.At(1,look,view.time),p.node.color.At(2,look,view.time)};
 if(p.node.effects.Any(e=>e.kind=="shift_hue"&&e.visible.On(look)))Hue(c,view.time*p.node.effects.First(e=>e.kind=="shift_hue").Get("1","Speed").At(0,look,view.time)%1);
 // Displays that crop the scene would cut off a corner clock, so pull text back inside.
 double w2=l.wide*unit*big*.5,h2=l.high*unit*big*.5,edgeX=Math.Max(0,Math.Min(halfWide,package.width*.5)-w2-24),edgeY=Math.Max(0,Math.Min(halfHigh,package.height*.5)-h2-24);
 m.x=Math.Max(-edgeX,Math.Min(edgeX,m.x));m.y=Math.Max(-edgeY,Math.Min(edgeY,m.y));
 Place(new Affine(l.wide*unit,0,0,l.high*unit,0,0)*m,alpha,0);Reg(5,c[0],c[1],c[2],0);canvas.Draw(p.program,quad,6,frame,new[]{l.texture});
 }
 static readonly float[] silence=new float[64];public static float[] test=null;
 // The user's own background picture. A worker decodes it and the next frame picks it up.
 object custom;public void Background(int wide,int high,Pixels kind,byte[] data){if(custom!=null)canvas.Drop(custom);custom=null;if(data!=null)custom=canvas.Texture(wide,high,kind,data);}
}
