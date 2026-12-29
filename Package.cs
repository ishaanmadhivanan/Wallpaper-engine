using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Keyframes, parsed once.
sealed class Curve{
 readonly double[] frame,value;readonly double fps,length;readonly bool wrap;
 public Curve(object[] keys,object options){
 fps=Look.Num(Package.Get(options,"fps"),30);length=Math.Max(1,Look.Num(Package.Get(options,"length"),900));wrap=Package.Get(options,"wraploop") as bool?==true;
 frame=keys.Select(k=>Look.Num(Package.Get(k,"frame"))).ToArray();value=keys.Select(k=>Look.Num(Package.Get(k,"value"))).ToArray();
 }
 static double Ease(double from,double to,double k){k=Math.Min(1,Math.Max(0,k));k=k*k*(3-2*k);return from*(1-k)+to*k;}
 public double At(double time){
 int n=frame.Length;if(n==0)return 0;if(n==1)return value[0];
 double f=time*fps%length;
 if(f<frame[0]||f>frame[n-1]){
 if(!wrap)return f<frame[0]?value[0]:value[n-1];
 double gap=frame[0]+length-frame[n-1],passed=f<frame[0]?f+length-frame[n-1]:f-frame[n-1];return Ease(value[n-1],value[0],passed/Math.Max(.0001,gap));
 }
 for(int i=1;i<n;i++)if(f<=frame[i])return Ease(value[i-1],value[i],(f-frame[i-1])/Math.Max(.0001,frame[i]-frame[i-1]));
 return value[n-1];
 }
}
// A number, vector, color, switch or text from the scene. It can follow a user setting or keyframes.
sealed class Val{
 public readonly string text,user,condition;public readonly bool script;readonly double[] fixedValue;readonly Curve[] curves;readonly bool relative;
 int seen;double[] current;
 public Val(object source,string fallback){
 object v=source;var m=source as Map;
 if(m!=null){
 v=Package.Get(m,"value");script=m.ContainsKey("script");
 var u=Package.Get(m,"user");user=u as string;
 if(u is Map){user=Package.Get(u,"name") as string;condition=Convert.ToString(Package.Get(u,"condition"),CultureInfo.InvariantCulture);}
 var anim=Package.Get(m,"animation") as Map;
 if(anim!=null){
 relative=Package.Get(anim,"relative") as bool?==true;var list=new List<Curve>();
 for(int i=0;i<4;i++){var keys=Package.Get(anim,"c"+i) as object[];if(keys==null)break;list.Add(new Curve(keys,Package.Get(anim,"options")));}
 if(list.Count>0)curves=list.ToArray();
 }}
 text=v==null?fallback:Convert.ToString(v,CultureInfo.InvariantCulture);fixedValue=Look.List(text);
 }
 public bool Moves{get{return curves!=null;}}
 public double[] All(Look look){
 if(user==null||!look.Has(user))return fixedValue;
 if(current==null||seen!=look.Version){seen=look.Version;current=look.Numbers(user);if(current.Length==0)current=fixedValue;}
 return current;
 }
 public double At(int i,Look look,double time){
 var n=All(look);double still=n.Length==0?0:n[Math.Min(i,n.Length-1)];if(n.Length>1&&i>=n.Length)still=0;
 if(curves==null||i>=curves.Length)return still;
 return curves[i].At(time)+(relative?still:0);
 }
 public bool On(Look look){
 if(user!=null&&look.Has(user))return condition!=null?look[user]==condition:look.On(user);
 return String.Equals(text,"true",StringComparison.OrdinalIgnoreCase);
 }
 public string Words(Look look){return user!=null&&look.Has(user)?look[user]:text;}
}
sealed class Effect{
 public string kind;public Val visible;public MobileTexture[] masks;public Map values,combos;
 readonly Dictionary<string,Val> cache=new Dictionary<string,Val>();
 // Reads a value under any of its names. Some authors translate them.
 public Val Get(string fallback,params string[] names){
 Val v;if(cache.TryGetValue(names[0],out v))return v;object found=null;
 foreach(string n in names)if((found=Package.Get(values,n))!=null)break;
 return cache[names[0]]=new Val(found,fallback);
 }
 public int Combo(string name,int other){return (int)Look.Num(Package.Get(combos,name),other);}
}
sealed class Node{
 public int id;public string name;public Node parent;public Val origin,angles,scale,alpha,visible,color,words,points;public double w,h;public Val depth;
 public MobileTexture tex;public Rig rig;public List<Effect> effects=new List<Effect>();public Map particle,tweak;public string sprite;public bool compose,text;
 // Scene layers that the author let users drag.
 public bool Loose{get{return origin.script;}}
 public string MoveKey{get{return "drift.move."+id;}}
 public Node Root{get{var n=this;while(n.parent!=null)n=n.parent;return n;}}
 public bool Shown(Look look){for(var n=this;n!=null;n=n.parent)if(!n.visible.On(look))return false;return true;}
 public Affine World(Look look,double time){
 var m=Affine.Place(origin.At(0,look,time),origin.At(1,look,time),angles.At(2,look,time),scale.At(0,look,time),scale.At(1,look,time));
 if(Loose){var move=look.Numbers(MoveKey);if(move.Length==2){m.x+=move[0];m.y+=move[1];}}
 return parent==null?m:m*parent.World(look,time);
 }
}
// Reads a PKGM0018 mobile scene as data. Scripts and shaders in the file are never executed.
sealed class Package{
 public static object Get(object o,string name){object v;var m=o as Map;return m!=null&&m.TryGetValue(name,out v)?v:null;}
 static double Part(object v,int i,double other){var a=Look.List(Convert.ToString(v,CultureInfo.InvariantCulture));return i<a.Length?a[i]:other;}
 public readonly string path,key;public readonly double width,height;public readonly bool parallax,sakura;public readonly double depthAmount,depthDelay,mouseAmount;
 public readonly List<Node> nodes=new List<Node>();public readonly Look look;
 readonly Dictionary<MobileTexture,long[]> source=new Dictionary<MobileTexture,long[]>();int largest;
 // Reads textures one at a time through a single reused buffer. Nothing decoded stays here.
 public void Decode(IEnumerable<MobileTexture> wanted,Action<MobileTexture,byte[]> use){
 var buffer=new byte[largest];
 using(var stream=new BinaryReader(File.OpenRead(path)))foreach(var tex in wanted.Distinct()){
 var at=source[tex];if(at[0]+at[1]>stream.BaseStream.Length)throw new InvalidDataException("The scene file changed. Open it again.");
 stream.BaseStream.Position=at[0];var data=stream.ReadBytes((int)at[1]);
 if(MobileTexture.Size(data)!=tex.bytes)throw new InvalidDataException("The scene file changed. Open it again.");
 MobileTexture.Read(data,buffer);use(tex,buffer);
 }}
 Package(string file,string id){
 path=file;key=id;
 using(var stream=new BinaryReader(File.OpenRead(path))){
 if(stream.ReadInt32()!=8||Encoding.ASCII.GetString(stream.ReadBytes(8))!="PKGM0018")throw new InvalidDataException("Unsupported package. Drift supports PKGM0018 mobile scenes.");
 var entries=new Dictionary<string,long[]>(StringComparer.OrdinalIgnoreCase);
 int count=stream.ReadInt32();if(count<1||count>4096)throw new InvalidDataException();
 for(int i=0;i<count;i++){
 int l=stream.ReadInt32();if(l<1||l>512)throw new InvalidDataException();
 string name=Encoding.UTF8.GetString(stream.ReadBytes(l));
 long offset=stream.ReadInt32(),size=stream.ReadInt32();if(offset<0||size<0)throw new InvalidDataException();
 entries[name]=new[]{offset,size};
 }
 long start=stream.BaseStream.Position;
 Func<string,byte[]> read=name=>{var e=entries[name];if(e[1]>67108864||start+e[0]+e[1]>stream.BaseStream.Length)throw new InvalidDataException();stream.BaseStream.Position=start+e[0];return stream.ReadBytes((int)e[1]);};
 Func<string,object> json=name=>new JavaScriptSerializer{MaxJsonLength=67108864}.DeserializeObject(Encoding.UTF8.GetString(read(name)));
 var scene=json("scene.json");var general=Get(scene,"general");
 var projection=Get(general,"orthogonalprojection");width=Look.Num(Get(projection,"width"));height=Look.Num(Get(projection,"height"));
 if(width<1||height<1)throw new InvalidDataException("Missing mobile scene dimensions.");
 parallax=Get(general,"cameraparallax") as bool?==true;depthAmount=Look.Num(Get(general,"cameraparallaxamount"),.5);
 depthDelay=Look.Num(Get(general,"cameraparallaxdelay"),.1);mouseAmount=Look.Num(Get(general,"cameraparallaxmouseinfluence"),.5);
 var cache=new Dictionary<string,MobileTexture>();long total=0;var buffer=new byte[0];
 Func<string,MobileTexture> open=asset=>{
 MobileTexture known;if(cache.TryGetValue(asset,out known))return known;
 if(!entries.ContainsKey(asset))return cache[asset]=null;
 var data=read(asset);int size;try{size=MobileTexture.Size(data);}catch(InvalidDataException){return cache[asset]=null;}
 total+=size;if(total>268435456)throw new InvalidDataException("Scene exceeds memory limit.");
 if(size>buffer.Length)buffer=new byte[size];
 var tex=new MobileTexture(data,buffer);source[tex]=new[]{start+entries[asset][0],entries[asset][1]};largest=buffer.Length;return cache[asset]=tex;
 };
 var all=new Dictionary<int,Node>();var raw=new List<KeyValuePair<Node,object>>();
 foreach(var obj in Get(scene,"objects") as object[]??new object[0]){
 var n=new Node{id=(int)Look.Num(Get(obj,"id")),name=Get(obj,"name") as string??"",origin=new Val(Get(obj,"origin"),"0 0 0"),angles=new Val(Get(obj,"angles"),"0 0 0"),scale=new Val(Get(obj,"scale"),"1 1 1"),
 alpha=new Val(Get(obj,"alpha"),"1"),visible=new Val(Get(obj,"visible"),"true"),color=new Val(Get(obj,"color"),"1 1 1"),depth=new Val(Get(obj,"parallaxDepth"),"1 1"),w=Part(Get(obj,"size"),0,0),h=Part(Get(obj,"size"),1,0)};
 all[n.id]=n;raw.Add(new KeyValuePair<Node,object>(n,obj));
 }
 foreach(var pair in raw){
 var n=pair.Key;var obj=pair.Value;Node parent;
 if(Get(obj,"parent")!=null&&all.TryGetValue((int)Look.Num(Get(obj,"parent")),out parent)){
 for(var p=parent;p!=null;p=p.parent)if(p==n){parent=null;break;}
 n.parent=parent;}
 string model=Get(obj,"image") as string,part=Get(obj,"particle") as string;
 if(model!=null){
 if(model.Contains("/util/composelayer"))n.compose=true;
 else if(model.StartsWith("models/")&&!model.Contains("/util/")){
 n.tex=open("materials/"+Path.GetFileNameWithoutExtension(model)+".tex");if(n.tex!=null&&(n.tex.width==0||n.tex.kind!=5))n.tex=null;
 string mdl=Path.ChangeExtension(model,null)+"_puppet.mdl";if(n.tex!=null&&entries.ContainsKey(mdl))n.rig=new Rig(read(mdl));
 }
 foreach(var fx in Get(obj,"effects") as object[]??new object[0]){
 string file2=Get(fx,"file") as string??"";var bits=file2.Split('/');
 foreach(var pass in (Get(fx,"passes") as object[]??new object[0]).Take(1)){
 var names=Get(pass,"textures") as object[]??new object[0];
 n.effects.Add(new Effect{kind=bits.Length>1?bits[bits.Length-2]:"",visible=new Val(Get(fx,"visible"),"true"),values=Get(pass,"constantshadervalues") as Map??new Map(),combos=Get(pass,"combos") as Map??new Map(),
 masks=names.Select(t=>t is string?open("materials/"+t+".tex"):null).ToArray()});
 }}
 }else if(part!=null&&entries.ContainsKey(part)){
 n.particle=json(part) as Map;n.tweak=Get(obj,"instanceoverride") as Map??new Map();
 string material=Get(n.particle,"material") as string;
 if(material!=null&&entries.ContainsKey(material)){var passes=Get(json(material),"passes") as object[];if(passes!=null&&passes.Length>0){var t=Get(passes[0],"textures") as object[];n.sprite=(t!=null&&t.Length>0?t[0] as string:"")+"|"+Get(passes[0],"blending");}}
 }else if(Get(obj,"text")!=null){n.text=true;n.words=new Val(Get(obj,"text"),"");n.points=new Val(Get(obj,"pointsize"),"40");}
 nodes.Add(n);
 }
 if(!nodes.Any(n=>n.tex!=null))throw new InvalidDataException("No supported image layers.");
 sakura=entries.ContainsKey("models/龙_puppet.mdl")&&entries.ContainsKey("materials/新壁纸，樱.tex");
 string save;using(var sha=SHA1.Create())save=BitConverter.ToString(sha.ComputeHash(read("scene.json")),0,8).Replace("-","").ToLowerInvariant();
 look=new Look(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DriftWallpaper",save+".json"));
 Settings.Fill(look,entries.ContainsKey("project.json")?Get(Get(json("project.json"),"general"),"properties") as Map:null,this);look.Load();
 }}
 // Textures finer than the screen can show are halved. Each step halves both dimensions.
 public int Shift(MobileTexture tex,double scale){
 if(tex.kind!=5)return tex.w>=1024?1:0;
 var users=nodes.Where(n=>n.tex==tex).ToArray();if(users.Length==0)return MobileTexture.MaxShift;
 double density=users.Max(n=>Math.Max(Math.Abs(n.w*n.scale.At(0,look,0))/tex.w,Math.Abs(n.h*n.scale.At(1,look,0))/tex.h))*scale;
 int shift=0;while(shift<MobileTexture.MaxShift&&density*(2<<shift)<=1)shift++;return shift;
 }
 static WeakReference cached=new WeakReference(null);
 public static Package Load(string path){
 string key=path+File.GetLastWriteTimeUtc(path).Ticks;var p=cached.Target as Package;
 if(p==null||p.key!=key){p=new Package(path,key);cached.Target=p;}
 return p;
 }
}
