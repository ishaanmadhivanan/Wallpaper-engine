using System.Windows.Controls;
using System.Windows.Media.Media3D;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Map=System.Collections.Generic.Dictionary<string,object>;

sealed class MobileScene:FrameworkElement {
 static object Get(object o,string name){object v;var m=o as Map;return m!=null&&m.TryGetValue(name,out v)?v:null;}
 static object Value(object v){return Get(v,"value")??v;}
 static double Num(object v,double def=0){double d;return double.TryParse(Convert.ToString(v,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out d)&&Math.Abs(d)<10000000?d:def;}
 static double Vec(object v,int i,double def=0){var a=Convert.ToString(Value(v)).Split(' ');return i<a.Length?Num(a[i],def):def;}
 public class Layer{
 public Rig rig;public int id;public double x,y,w,h,angle;public MobileTexture tex;public Curve moveX,moveY,turn;
 }
 // Keyframes are parsed once so rendering does not walk the scene file on every frame.
 public sealed class Curve{
 readonly double[] frame,value;readonly double fps,length;
 public Curve(object source,string channel){
 object anim=Get(source,"animation");var keys=Get(anim,channel) as object[];
 if(keys==null||keys.Length<2)return;
 object options=Get(anim,"options");fps=Num(Get(options,"fps"),30);length=Math.Max(1,Num(Get(options,"length"),900));
 frame=keys.Select(k=>Num(Get(k,"frame"))).ToArray();value=keys.Select(k=>Num(Get(k,"value"))).ToArray();
 }
 public double At(double time){
 if(frame==null)return 0;
 double f=time*fps%length;
 for(int i=1;i<frame.Length;i++)if(f<=frame[i]){
 double a=frame[i-1],k=Math.Min(1,Math.Max(0,(f-a)/Math.Max(.0001,frame[i]-a)));k=k*k*(3-2*k);
 return value[i-1]*(1-k)+value[i]*k;
 }
 return value[value.Length-1];
 }}
 public class Art{
 public readonly string path,key;readonly Dictionary<MobileTexture,long[]> source=new Dictionary<MobileTexture,long[]>();int largest;
 // Reads one texture at a time through a single reused buffer. Nothing decoded stays on the Art.
 public void Decode(Action<MobileTexture,byte[]> use){
 var buffer=new byte[largest];
 using(var stream=new BinaryReader(File.OpenRead(path)))
 foreach(var tex in layers.Where(l=>!Skip(l)).Select(l=>l.tex).Distinct()){
 var at=source[tex];if(at[0]+at[1]>stream.BaseStream.Length)throw new InvalidDataException("The scene file changed. Open it again.");
 stream.BaseStream.Position=at[0];var data=stream.ReadBytes((int)at[1]);
 if(MobileTexture.Size(data)!=tex.w*tex.h)throw new InvalidDataException("The scene file changed. Open it again.");
 MobileTexture.Read(data,buffer);use(tex,buffer);
 }}
 // Pixels finer than the screen can show are dropped. Each step halves both dimensions.
 public int Shift(MobileTexture tex,double scale){
 double density=layers.Where(l=>l.tex==tex).Max(l=>Math.Max(Math.Abs(l.w)/tex.w,Math.Abs(l.h)/tex.h))*scale;
 int shift=0;while(shift<MobileTexture.MaxShift&&density*(2<<shift)<=1)shift++;return shift;
 }
 public bool sakura;public List<Layer> layers=new List<Layer>();public double width,height;
 public bool Skip(Layer l){return sakura&&new[]{45,487,403,115,105,111}.Contains(l.id);} public void Motion(Layer l,double time,out double x,out double y,out double angle){ x=l.x;y=height-l.y;angle=-l.angle;
 double turn=l.turn.At(time);
 x+=l.moveX.At(time);y+=l.moveY.At(time);angle+=turn*180/Math.PI;
 if(sakura){
 // Calibrate offsets for the desktop framing of the mobile export.
 if(l.id==119){x+=255;y+=100;}
 if(l.id==278||l.id==242)y-=304;
 if(l.id==266){x-=110;y-=116;}
 if(l.id==246){x+=515+22*Math.Sin(time*.8);y+=340+33*Math.Cos(time*.6);angle+=6+2*Math.Sin(time*.7);}
 if(l.id==482){double dip=turn/.13962634;y+=45-34*dip;angle-=4*dip;angle+=.65*Math.Sin(1.3*time);}
 if(l.id==242){y+=18*Math.Sin(time*2);angle+=4*Math.Sin(time*.88);}
 if(l.id==52)angle+=1.2*Math.Sin(time*1.6);
 }} public Art(string file,string id){
 path=file;key=id;
 using(var stream=new BinaryReader(File.OpenRead(path))){
 if(stream.ReadInt32()!=8||Encoding.ASCII.GetString(stream.ReadBytes(8))!="PKGM0018")throw new InvalidDataException("Unsupported package. Drift supports PKGM0018 mobile scenes.");
 var entries=new Dictionary<string,long[]>(StringComparer.OrdinalIgnoreCase);
 int count=stream.ReadInt32();if(count<1||count>4096)throw new InvalidDataException();
 for(int i=0;i<count;i++){
 int l=stream.ReadInt32();if(l<1||l>512)throw new InvalidDataException();
 string name=Encoding.UTF8.GetString(stream.ReadBytes(l));
 long offset=stream.ReadInt32(),size=stream.ReadInt32();if(offset<0||size<0)throw new InvalidDataException();
 entries[name]=new long[]{offset,size};
 }
 long start=stream.BaseStream.Position;
 Func<string,byte[]> read=name=>{var e=entries[name];if(e[1]>33554432||start+e[0]+e[1]>stream.BaseStream.Length)throw new InvalidDataException();stream.BaseStream.Position=start+e[0];return stream.ReadBytes((int)e[1]);};
 sakura=entries.ContainsKey("models/龙_puppet.mdl")&&entries.ContainsKey("models/刀_puppet.mdl")&&entries.ContainsKey("materials/新壁纸，樱.tex");var scene=new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(read("scene.json")));
 var projection=Get(Get(scene,"general"),"orthogonalprojection");width=Num(Get(projection,"width"));height=Num(Get(projection,"height"));
 if(width<1||height<1)throw new InvalidDataException("Missing mobile scene dimensions.");
 var nodes=(object[])Get(scene,"objects");var all=new Dictionary<int,object>();
 foreach(var obj in nodes)all[(int)Num(Get(obj,"id"))]=obj;
 var cache=new Dictionary<string,MobileTexture>();long total=0;byte[] buffer=new byte[0];
 foreach(var obj in nodes){
 string model=Get(obj,"image") as string;if(model==null||!model.StartsWith("models/")||model.Contains("/util/"))continue;
 string asset="materials/"+Path.GetFileNameWithoutExtension(model)+".tex";
 if(!entries.ContainsKey(asset)||Convert.ToString(Value(Get(obj,"visible")))=="False")continue;
 var layer=new Layer{id=(int)Num(Get(obj,"id")),moveX=new Curve(Get(obj,"origin"),"c0"),moveY=new Curve(Get(obj,"origin"),"c1"),turn=new Curve(Get(obj,"angles"),"c2")};
 object parent=obj;
 for(int depth=0;depth<12&&parent!=null;depth++){
 var origin=Get(parent,"origin");layer.x+=Vec(origin,0);layer.y+=Vec(origin,1);
 if(Get(parent,"parent")==null)break;
 all.TryGetValue((int)Num(Get(parent,"parent")),out parent);
 }
 layer.y=height-layer.y;
 layer.w=Vec(Get(obj,"size"),0)*Vec(Get(obj,"scale"),0,1);
 layer.h=Vec(Get(obj,"size"),1)*Vec(Get(obj,"scale"),1,1);
 layer.angle=-Vec(Get(obj,"angles"),2)*180/Math.PI;
 if(!cache.ContainsKey(asset)){
 var data=read(asset);int size=MobileTexture.Size(data);total+=size;if(total>268435456)throw new InvalidDataException("Scene exceeds memory limit.");
 if(size>buffer.Length)buffer=new byte[size];
 var tex=cache[asset]=new MobileTexture(data,buffer);source[tex]=new[]{start+entries[asset][0],entries[asset][1]};largest=buffer.Length;}
 layer.tex=cache[asset];string mdl=Path.ChangeExtension(model,null)+"_puppet.mdl";if(layer.tex.width>0&&entries.ContainsKey(mdl))layer.rig=new Rig(read(mdl),layer.tex);if(layer.tex.width>0)layers.Add(layer);
 }
 if(layers.Count<1)throw new InvalidDataException("No supported image layers.");
 }}
 }
 static WeakReference cached=new WeakReference(null);static string last;
 public static Art Load(string path){
 string key=path+File.GetLastWriteTimeUtc(path).Ticks;
 var art=key==last?cached.Target as Art:null;
 if(art==null){art=new Art(path,key);cached.Target=art;last=key;}
 return art;
 }
 public readonly Art art;public Stretch fit=Stretch.UniformToFill;
 public MobileScene(Art source,int shift){art=source;ClipToBounds=true;Setup(shift);}
 readonly Viewport3D stage=new Viewport3D{IsHitTestVisible=false,ClipToBounds=true};
 readonly OrthographicCamera camera=new OrthographicCamera();
 readonly List<Action<double>> moves=new List<Action<double>>();
 readonly DispatcherTimer tick=new DispatcherTimer(DispatcherPriority.Background);
 readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
 public bool Active{get{return tick.IsEnabled;}}
 public void Run(bool enabled,Stretch mode,int rate){
 if(fit!=mode){fit=mode;InvalidateArrange();}
 var interval=TimeSpan.FromMilliseconds(1000.0/Math.Min(30,rate));
 if(tick.Interval!=interval)tick.Interval=interval;
 if(enabled&&!tick.IsEnabled){clock.Start();tick.Start();}
 if(!enabled&&tick.IsEnabled){clock.Stop();tick.Stop();}
 }
 protected override int VisualChildrenCount{get{return 2;}}
 protected override Visual GetVisualChild(int index){return index==0?(Visual)stage:overlay;}
 protected override Size MeasureOverride(Size s){stage.Measure(s);return new Size();}
 protected override Size ArrangeOverride(Size size){
 double sx=size.Width/art.width,sy=size.Height/art.height;
 if(fit!=Stretch.Fill)sx=sy=fit==Stretch.Uniform?Math.Min(sx,sy):Math.Max(sx,sy);
 double w=sx*art.width,h=sy*art.height;
 stage.Arrange(new Rect((size.Width-w)/2,(size.Height-h)/2,w,h));
 Blossom(clock.Elapsed.TotalSeconds);return size;
 }
 void Setup(int shift){
 var images=new Dictionary<MobileTexture,BitmapSource>();
 art.Decode((tex,data)=>{
 int wide=tex.width>>shift,high=tex.height>>shift;
 var image=BitmapSource.Create(wide,high,96,96,PixelFormats.Pbgra32,null,tex.Pixels(data,shift),wide*4);image.Freeze();images[tex]=image;
 });
 AddVisualChild(stage);AddVisualChild(overlay);
 camera.Position=new Point3D(art.width/2,art.height/2,500);camera.LookDirection=new Vector3D(0,0,-1);camera.UpDirection=new Vector3D(0,1,0);camera.Width=art.width;camera.NearPlaneDistance=1;camera.FarPlaneDistance=1000;
 stage.Camera=camera;stage.Children.Add(new ModelVisual3D{Content=new AmbientLight(Colors.White)});RenderOptions.SetEdgeMode(stage,EdgeMode.Aliased);
 int z=0;
 foreach(var l in art.layers){
 if(art.Skip(l))continue;var tex=l.tex;
 var mesh=new MeshGeometry3D();
 if(l.rig!=null){
 mesh.TextureCoordinates=l.rig.uv;mesh.TriangleIndices=l.rig.triangles;
 }else{
 double x=l.w*(tex.left/(double)tex.w-.5),y=l.h*(.5-tex.top/(double)tex.h);
 double r=x+l.w*tex.UsedWidth/tex.w,b=y-l.h*tex.UsedHeight/tex.h,u=tex.UsedWidth/(double)tex.width,v=tex.UsedHeight/(double)tex.height;
 mesh.Positions=new Point3DCollection{new Point3D(x,y,0),new Point3D(x,b,0),new Point3D(r,b,0),new Point3D(r,y,0)};
 mesh.TextureCoordinates=new PointCollection{new Point(0,0),new Point(0,v),new Point(u,v),new Point(u,0)};
 mesh.TriangleIndices=new Int32Collection{0,1,2,0,2,3};mesh.Freeze();
 }
 var brush=new ImageBrush(images[tex]){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),Stretch=Stretch.Fill};
 var material=new DiffuseMaterial(brush);material.Freeze();
 var tr=new MatrixTransform3D();var model=new GeometryModel3D(mesh,material){BackMaterial=material,Transform=tr};
 stage.Children.Add(new ModelVisual3D{Content=model});
 int depth=z++;
 moves.Add(time=>{
 double x,y,angle;art.Motion(l,time,out x,out y,out angle);var m=Matrix3D.Identity;
 if(l.rig!=null)mesh.Positions=l.rig.Pose(time);
 m.Rotate(new Quaternion(new Vector3D(0,0,1),angle));
 m.Translate(new Vector3D(x,y,depth));tr.Matrix=m;
 });
 }
 Frame(0);tick.Tick+=delegate{Frame(clock.Elapsed.TotalSeconds);};
 }
 readonly DrawingVisual overlay=new DrawingVisual();
 static readonly Geometry petal=Geometry.Parse("M -12,0 Q -1,-10 12,-2 Q 3,8 -12,0 Z");
 void Blossom(double t){
 using(var dc=overlay.RenderOpen()){
 if(!art.sakura||ActualWidth<=0||ActualHeight<=0)return;
 double sx=ActualWidth/art.width,sy=ActualHeight/art.height;
 if(fit!=Stretch.Fill)sx=sy=fit==Stretch.Uniform?Math.Min(sx,sy):Math.Max(sx,sy);
 dc.PushTransform(new TranslateTransform((ActualWidth-sx*art.width)/2,(ActualHeight-sy*art.height)/2));
 dc.PushTransform(new ScaleTransform(sx,sy));dc.PushClip(new RectangleGeometry(new Rect(0,0,art.width,art.height)));
 var tint=new SolidColorBrush(Color.FromArgb(18,115,142,224));dc.DrawRectangle(tint,null,new Rect(0,0,art.width,art.height));
 var random=new Random(29);
 for(int i=0;i<54;i++){
 double seed=random.NextDouble()*6.28,speed=.018+random.NextDouble()*.035;
 double x=(random.NextDouble()+t*speed)%1*4340-110;
 double y=(random.NextDouble()+t*speed*.39)%1*2460-80+68*Math.Sin(seed+t*.8);
 double size=.55+random.NextDouble()*1.4;
 Matrix m=Matrix.Identity;m.Scale(size,size*(.19+.78*Math.Abs(Math.Sin(t*1.8+seed))));m.Rotate(seed*60+timeAngle(i,t));m.Translate(x,y);
 dc.PushTransform(new MatrixTransform(m));dc.PushOpacity(.21+.53*random.NextDouble());
 dc.DrawGeometry(i%3==0?Brushes.HotPink:Brushes.LightPink,null,petal);dc.Pop();dc.Pop();
 }
 dc.Pop();dc.Pop();dc.Pop();
 }}
 static double timeAngle(int i,double t){return (i%2==0?32:-41)*t+25*Math.Sin(.6*t+i);}


 public void Frame(double seconds){Blossom(seconds);foreach(var move in moves)move(seconds);}
}
