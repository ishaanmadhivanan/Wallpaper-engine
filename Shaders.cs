using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

// Drift's own shaders. Each layer gets one pixel shader that chains its effects, so no effect needs a full-size buffer.
// An effect that moves pixels changes the lookup position, so they are applied last to first.
static class Shaders{
 public const int Slots=8;
 const string common=@"
cbuffer Frame:register(b0){float4 screen;float4 turn;float4 place;float4 crop;float4 edge;float4 shade;float4 extra;float4 spare;float4 fx[16];float4 sound[32];};
cbuffer Bones:register(b1){float4 bones[512];};
SamplerState flat_:register(s0);SamplerState tile_:register(s1);
Texture2D art:register(t0);
struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float2 view:TEXCOORD1;float4 color:TEXCOORD2;};
V Emit(float2 xy,float2 uv,float4 color){
 float2 loc=float2(dot(turn.xy,xy),dot(turn.zw,xy))+place.xy;
 V o;o.pos=float4(loc*screen.xy,0,1);o.uv=uv;o.view=loc*screen.zw;o.color=color;return o;}
";
 public const string FlatVertex=common+@"
struct I{float4 pos:TEXCOORD0;float4 ids:TEXCOORD1;float4 weights:TEXCOORD2;};
V VS(I v){return Emit(v.pos.xy,v.pos.zw,float4(1,1,1,1));}";
 public const string SkinVertex=common+@"
struct I{float4 pos:TEXCOORD0;float4 ids:TEXCOORD1;float4 weights:TEXCOORD2;};
V VS(I v){
 float3 p=float3(v.pos.xy,1);float2 xy=float2(0,0);
 [unroll] for(int k=0;k<4;k++){int ix=int(v.ids[k])*2;xy+=float2(dot(bones[ix].xyz,p),dot(bones[ix+1].xyz,p))*v.weights[k];}
 return Emit(xy,v.pos.zw,float4(1,1,1,1));}";
 public const string SparkVertex=common+@"
struct I{float4 pos:TEXCOORD0;float4 color:TEXCOORD1;};
V VS(I v){return Emit(v.pos.xy,v.pos.zw,v.color);}";
 public const string Spark=common+@"
float4 PS(V v):SV_TARGET{clip(1-abs(v.view));float4 c=art.SampleLevel(flat_,v.uv,0)*float4(v.color.rgb,1)*v.color.a*place.z;c.a*=1-place.w;return c;}";
 public const string Words=common+@"
float4 PS(V v):SV_TARGET{clip(1-abs(v.view));float a=art.SampleLevel(flat_,v.uv,0).r*place.z;return float4(shade.rgb*a,a);}";
 const string art=@"
float2 Rot(float2 v,float2 cs){return float2(v.x*cs.x-v.y*cs.y,v.x*cs.y+v.y*cs.x);}
float4 Art(float2 uv){
 float2 inside=step(edge.xy,uv)*step(uv,edge.zw);
 return art.SampleLevel(flat_,uv*crop.xy+crop.zw,0)*(inside.x*inside.y);}
float2 Wave(float2 uv,float2 dir,float scale,float power,float size,float phase){
 float s=sin(phase+dot(uv,dir)*scale);
 return uv+float2(dir.y,-dir.x)*(pow(max(abs(s),0.00001),power)*sign(s)*size);}
float2 Twirl(float2 uv,float2 center,float size,float feather,float aspect,float ratio,float2 axis,float amount){
 float2 p=uv-center;p.x*=aspect;p=Rot(p,axis);p.x*=ratio;
 float len=length(p),hold=1-smoothstep(size-feather,size+feather+0.00001,len),angle=amount*len/size;
 p=Rot(p,float2(cos(angle),sin(angle)));p.x/=ratio;p=Rot(p,float2(axis.x,-axis.y));p.x/=aspect;
 return lerp(uv,frac(p+center),hold);}
float Ease(float x,float2 friction){
 float s=sin(x)*0.498+0.5,up=step(0,cos(x));
 return lerp(1-pow(max(1-s,0.00001),friction.x),pow(max(s,0.00001),friction.y),up);}
float2 Sway(float2 uv,float2 turned,float grains,float spread,float power,float2 way,float4 a,float4 b){
 float phase=(grains*6.2831853+turned.x*10+turned.y*5)*spread;
 float4 s=sin(phase+a),c=sin(phase+b);
 s=pow(max(abs(s),0.00001),power)*sign(s);c=pow(max(abs(c),0.00001),power)*sign(c);
 return uv+float2(way.x*dot(s,1),way.y*dot(c,1));}
";
 static string N(double v){return v.ToString("0.0#######",CultureInfo.InvariantCulture);}
 static string N2(double x,double y){return "float2("+N(x)+","+N(y)+")";}
 // Phases advance on the CPU and wrap there, so they stay precise after days of running.
 // fx[i*2].w switches effect i on or off.
 public static string Layer(Node node,List<Effect> effects,Look look,out List<MobileTexture> masks,out bool noise){
 var list=masks=new List<MobileTexture>();var code=new StringBuilder();var after=new List<string>();noise=false;bool grain=false;
 Func<Effect,int,string,string> mask=(e,n,at)=>{
 if(n>=e.masks.Length||e.masks[n]==null)return null;var t=e.masks[n];int slot=list.IndexOf(t);
 if(slot<0){if(list.Count>=Slots-2)return null;slot=list.Count;list.Add(t);}
 return "mask"+slot+".SampleLevel(flat_,"+at+"*"+N2(t.ScaleX,t.ScaleY)+",0)";
 };
 for(int i=effects.Count-1;i>=0;i--){
 var e=effects[i];string on="fx["+i*2+"].w",t="fx["+i*2+"]",u="fx["+(i*2+1)+"]";
 Func<string,string,double> get=(name,other)=>e.Get(other,name).At(0,look,0);Func<string,string,int,double> part=(name,other,k)=>e.Get(other,name).At(k,look,0);
 double aspect=node.w/Math.Max(1,node.h);
 if(e.kind=="waterwaves"){
 double a=get("direction","0"),size=get("strength","0.1");string m=mask(e,1,"uv"),late=mask(e,2,"uv");
 code.Append(" uv=Wave(uv,"+N2(-Math.Sin(a),Math.Cos(a))+","+N(get("scale","200"))+","+N(get("exponent","1"))+","+N(size*size)+"*"+on+(m==null?"":"*"+m+".r")+","+t+".x"+(late==null?"":"+"+late+".r*6.2831853")+");\n");
 }else if(e.kind=="twirl"){
 bool oval=e.Combo("ELLIPTICAL",1)==1;double a=oval?get("angle","0"):0;
 code.Append(" uv=Twirl(uv,"+N2(part("center","0.5 0.5",0),part("center","0.5 0.5",1))+","+N(Math.Max(.0001,get("size","0.5")))+","+N(Math.Max(.0001,get("feather","0.002")))+","+N(aspect)+","+N(oval?Math.Max(.01,get("ratio","1")):1)+","+N2(Math.Cos(a),Math.Sin(a))+","+t+".x*"+on+");\n");
 }else if(e.kind=="shake"){
 string flow=mask(e,1,"uv"),late=mask(e,2,"uv");if(flow==null)continue;
 double lo=part("bounds","0 1",0),hi=part("bounds","0 1",1),size=get("strength","0.1");
 code.Append(" uv+=(saturate((Ease("+t+".x"+(late==null?"":"+"+late+".r*6.2831853")+","+N2(part("friction","1 1",0),part("friction","1 1",1))+")-"+N(lo)+")*"+N(1/Math.Max(.001,hi-lo))+")*2-1)*"+N(size*size)+"*"+on+"*("+flow+".rg-0.498)*2;\n");
 }else if(e.kind=="foliagesway"&&e.Combo("MODE",0)==0){
 double a=get("scrolldirection","0"),ratio=aspect*get("ratio","0.3"),size=get("strength","0.4");string m=mask(e,1,"uv");grain=true;
 double cos=Math.Cos(a),sin=Math.Sin(a),x=1/ratio,y=ratio,amp=size*size*.005;
 code.Append(" uv=Sway(uv,Rot(uv,"+N2(cos,sin)+"),grain.SampleLevel(tile_,uv*"+N(get("scale","0.05"))+",0).r,"+N(get("phase","0.5"))+","+N(get("power","1"))+","+N2((x*cos-y*sin)*amp,(x*sin+y*cos)*amp)+"*"+on+(m==null?"":"*"+m+".r")+",float4("+t+".xyz,"+u+".x),float4("+u+".yzw,0.4));\n");
 }else if(e.kind=="pulse"){
 string m=mask(e,2,"uv");code.Append(" float glow"+i+"="+t+".x*"+on+(m==null?"":"*"+m+".r")+";\n");after.Add(" c.rgb+=c.rgb*glow"+i+";\n");
 }else if(e.kind=="opacity"){
 string m=mask(e,1,"uv");code.Append(" float keep"+i+"=lerp(1,"+t+".x"+(m==null?"":"*"+m+".r")+","+on+");\n");after.Add(" c*=keep"+i+";\n");
 }else if(e.kind=="tint")after.Add(" c.rgb=lerp(c.rgb,max(c.r,max(c.g,c.b))*"+t+".rgb,"+u+".x*"+on+");\n");
 }
 noise=grain;after.Reverse();var head=new StringBuilder(common);
 for(int i=0;i<list.Count;i++)head.Append("Texture2D mask"+i+":register(t"+(i+1)+");\n");
 if(grain)head.Append("Texture2D grain:register(t"+(Slots-1)+");\n");
 return head+art+"float4 PS(V v):SV_TARGET{\n clip(1-abs(v.view));float2 uv=v.uv;\n"+code+" float4 c=Art(uv);\n"+String.Concat(after)+" c=saturate(c)*place.z;c.a*=1-place.w;return c;\n}";
 }
 public static bool Known(string kind){return new[]{"waterwaves","twirl","shake","foliagesway","pulse","opacity","tint"}.Contains(kind);}
 // Music bars. sound[i] holds the left and right level of band i.
 public static string Bars(int shape,int style,bool hollow,bool hide,int curve,bool masked){
 string remap=curve==1?"log2(9*v+1)*0.30103":curve==3?"v*v":curve==4?"1-(1-v)*(1-v)":curve==5?"v*v*v":curve==6?"1-(1-v)*(1-v)*(1-v)":"v";
 string at=shape==2?"float2(v.uv.y,1-v.uv.x)":shape==3?"v.uv.yx":shape==1?"float2(v.uv.x,1-v.uv.y)":"v.uv";
 bool middle=shape==7;
 var s=new StringBuilder(common);if(masked)s.Append("Texture2D mask0:register(t1);\n");
 // fx0 color, opacity. fx1 count, gap, border, roundness. fx2 band height, share, low, high. fx3 aspect, softness.
 s.Append(@"
float Map(float v){v=saturate(v);return "+remap+@";}
float2 Level(float f){
 int a=int(f)%32,b=(a+1)%32;return lerp(sound[a].xy,sound[b].xy,smoothstep(0,1,frac(f)));}
float Column(float x,float up,float level){
 float high=lerp(fx[2].z,fx[2].w,level)"+(middle?"*0.5":"")+@",low="+(hide?"max(0,high-fx[2].x-fx[2].y*high)":"0")+@";
");
 if(style==1)s.Append(@"
 float wide=(1-fx[1].y)/fx[1].x*0.5*fx[3].x,mid=(high+low)*0.5,tall=max((high-low)*0.5,0);
 float2 p=float2(abs(frac(x*fx[1].x)*2-1)/fx[1].x*0.5*fx[3].x,abs(up-mid));
 float r=fx[1].w*min(wide,tall)"+(hollow?"-fx[1].z*0.01":"")+@";
 float d=length(max(p-float2(wide,tall)+r"+(hollow?"+fx[1].z*0.01":"")+@",0))-r;
 float body="+(hollow?"1-smoothstep(-fx[3].y,0,abs(d)-fx[1].z*0.01)":"1-smoothstep(-fx[3].y,0,d)")+@";
 return body*step(0.0005,tall);}");
 else s.Append(@"
 float soft=fx[3].y*saturate(level*100)+0.00001;
 return smoothstep(up-soft,up+soft,high)*smoothstep(low-soft,low+soft,up)"+(style==0?"*step(abs(frac(x*fx[1].x)*2-1),1-fx[1].y)":"")+@";}");
 s.Append(@"
float4 PS(V v):SV_TARGET{
 clip(1-abs(v.view));float2 at="+at+@";
 float f="+(style==2?"at.x*32":"floor(at.x*fx[1].x)/fx[1].x*32")+@";float2 level=Level(clamp(f,0,31.999));
 float a="+(middle?"at.y<0.5?Column(at.x,0.5-at.y,Map(level.x)):Column(at.x,at.y-0.5,Map(level.y))":"Column(at.x,1-at.y,Map((level.x+level.y)*0.5))")+@";
 a*=fx[0].w*place.z"+(masked?"*mask0.SampleLevel(flat_,v.uv,0).r*fx[3].z":"")+@";
 return float4(fx[0].rgb*a,a);}");
 return s.ToString();
 }
}
