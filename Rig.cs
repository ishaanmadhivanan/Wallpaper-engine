using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// 2D transform. Applying l*r to a point applies l first.
struct Affine{
 public double a,b,c,d,x,y;
 public Affine(double a,double b,double c,double d,double x,double y){this.a=a;this.b=b;this.c=c;this.d=d;this.x=x;this.y=y;}
 public static Affine Place(double x,double y,double angle,double sx,double sy){double c=Math.Cos(angle),s=Math.Sin(angle);return new Affine(c*sx,s*sx,-s*sy,c*sy,x,y);}
 public static Affine operator*(Affine l,Affine r){
 return new Affine(l.a*r.a+l.b*r.c,l.a*r.b+l.b*r.d,l.c*r.a+l.d*r.c,l.c*r.b+l.d*r.d,l.x*r.a+l.y*r.c+r.x,l.x*r.b+l.y*r.d+r.y);
 }
 public Affine Inverse(){
 double det=a*d-b*c;if(Math.Abs(det)<1e-12)throw new InvalidDataException("Bad transform");
 return new Affine(d/det,-b/det,-c/det,a/det,(c*y-d*x)/det,(b*x-a*y)/det);
 }
 public void Map(double px,double py,out double ox,out double oy){ox=px*a+py*c+x;oy=px*b+py*d+y;}
}

// Reader for the planar subset of MDLV0019, MDLS0002 and MDLA0005.
sealed class Rig{
 readonly byte[] data;
 int I(int offset){return BitConverter.ToInt32(data,offset);}
 double F(int offset){double n=BitConverter.ToSingle(data,offset);if(!(Math.Abs(n)<10000000))throw new InvalidDataException("Invalid bone data");return n;}
 int Find(string tag){int ix=Encoding.ASCII.GetString(data).IndexOf(tag,StringComparison.Ordinal);if(ix<0)throw new InvalidDataException(tag);return ix;}
 int Next(int k){int i=Array.IndexOf(data,(byte)0,k);if(i<0)throw new InvalidDataException();return i+1;}
 readonly int[] parents,tracks;readonly Affine[] inverse;readonly int frames;readonly double fps;
 // Twelve floats per vertex: position, texture coordinate, four bone numbers, four weights.
 public readonly float[] vertices;public readonly int[] triangles;
 public Rig(byte[] bytes){
 data=bytes;
 int block=0;while(block+8<data.Length&&I(block)!=0x0180000f)block++;if(block+8>=data.Length)throw new InvalidDataException();
 int n=I(block+4)/80;if(n<1||n>60000)throw new InvalidDataException("Vertex count");
 int start=block+8,ix=start+80*n;
 int ns=I(ix);if(ns<6||ns>1600000||ns%6!=0)throw new InvalidDataException("Index count");
 triangles=new int[ns/2];
 for(int j=0;j<triangles.Length;j++){int v=BitConverter.ToUInt16(data,ix+4+j*2);if(v>=n)throw new InvalidDataException("Bad mesh");triangles[j]=v;}
 int sk=Find("MDLS0002"),at=Find("MDLA0005");
 int bones=I(sk+13);if(bones<1||bones>256)throw new InvalidDataException("Bone count");
 parents=new int[bones];inverse=new Affine[bones];tracks=new int[bones];int p=sk+17;
 for(int i=0;i<bones;i++){
 p=Next(p);int parent=parents[i]=I(p+4);if(parent>=i||parent< -1||I(p+8)!=64)throw new InvalidDataException("Unsupported bone hierarchy");
 p+=12;var m=new Affine(F(p),F(p+4),F(p+16),F(p+20),F(p+48),F(p+52));
 inverse[i]=parent>=0?m*inverse[parent]:m;
 p=Next(p+64);
 }
 for(int i=0;i<bones;i++)inverse[i]=inverse[i].Inverse();
 p=Next(Next(at+25));fps=F(p);frames=I(p+4);
 if(frames<1||frames>36000||fps<=0||fps>240||I(p+12)!=bones)throw new InvalidDataException("Unsupported animation tracks");
 p+=16;
 for(int i=0;i<bones;i++){int len=I(p+4);if(len<(frames+1)*36||len>data.Length-p-8)throw new InvalidDataException("Invalid keyframes");tracks[i]=p+8;p+=len+8;}
 vertices=new float[n*12];
 for(int j=0;j<n;j++){
 p=start+80*j;int k=j*12;vertices[k]=(float)F(p);vertices[k+1]=(float)F(p+4);vertices[k+2]=(float)F(p+72);vertices[k+3]=(float)F(p+76);
 for(int b=0;b<4;b++){double w=F(p+56+b*4);int bone=I(p+40+b*4);if(w>0&&(uint)bone>=bones)throw new InvalidDataException("Bone index");vertices[k+4+b]=w>0?bone:0;vertices[k+8+b]=(float)w;}
 }}
 double At(int p,double blend){return F(p)+(F(p+36)-F(p))*blend;}
 // Writes two rows of four floats per bone.
 public void Pose(double time,float[] values){
 double f=time*fps%frames;int frame=(int)f;double mix=f-frame;var mats=new Affine[parents.Length];
 for(int i=0;i<parents.Length;i++){
 int p=tracks[i]+36*frame;
 var m=Affine.Place(At(p,mix),At(p+4,mix),At(p+20,mix),At(p+24,mix),At(p+28,mix));
 mats[i]=parents[i]>=0?m*mats[parents[i]]:m;
 }
 for(int i=0;i<mats.Length;i++){
 var m=inverse[i]*mats[i];int k=i*8;
 values[k]=(float)m.a;values[k+1]=(float)m.c;values[k+2]=(float)m.x;
 values[k+4]=(float)m.b;values[k+5]=(float)m.d;values[k+6]=(float)m.y;
 }}
}
