using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

// Reader for the planar subset of MDLV0019, MDLS0002 and MDLA0005.
sealed class Rig{
 readonly byte[] data;
 int I(int offset){return BitConverter.ToInt32(data,offset);}
 double F(int offset){double n=BitConverter.ToSingle(data,offset);if(!(Math.Abs(n)<10000000))throw new InvalidDataException("Invalid bone data");return n;}
 int Find(string tag){int ix=Encoding.ASCII.GetString(data).IndexOf(tag,StringComparison.Ordinal);if(ix<0)throw new InvalidDataException(tag);return ix;}
 int Next(int k){int i=Array.IndexOf(data,(byte)0,k);if(i<0)throw new InvalidDataException();return i+1;}
 int[] parents,tracks,indices;double[] weights;Point[] points;
 Matrix[] inverse;
 int frames;double fps;
 public PointCollection uv=new PointCollection();
 public Int32Collection triangles=new Int32Collection();
 public Rig(byte[] bytes,MobileTexture tex){
 data=bytes;
 int block=0;while(block+8<data.Length && I(block)!=0x0180000f)block++;if(block+8>=data.Length)throw new InvalidDataException();
 int n=I(block+4)/80;if(n<1||n>60000)throw new InvalidDataException("Vertex count");
 int start=block+8,ix=start+80*n;
 int ns=I(ix);if(ns<6||ns>1600000||ns%6!=0)throw new InvalidDataException("Index count");
 for(int j=0;j<ns;j+=2){int v=BitConverter.ToUInt16(data,ix+4+j);if(v>=n)throw new InvalidDataException("Bad mesh");triangles.Add(v);}
 int sk=Find("MDLS0002"),a=Find("MDLA0005");
 int bones=I(sk+13);if(bones<1||bones>256)throw new InvalidDataException("Bone count");
 parents=new int[bones];inverse=new Matrix[bones];tracks=new int[bones];int p=sk+17;
 for(int i=0;i<bones;i++){
 p=Next(p);int parent=parents[i]=I(p+4);if(parent>=i||parent< -1||I(p+8)!=64)throw new InvalidDataException("Unsupported bone hierarchy");
 p+=12;Matrix m=new Matrix(F(p),F(p+4),F(p+16),F(p+20),F(p+48),F(p+52));
 if(parent>=0)m.Append(inverse[parent]);inverse[i]=m;
 p=Next(p+64);
 }
 for(int i=0;i<bones;i++)inverse[i].Invert();
 p=Next(Next(a+25));fps=F(p);frames=I(p+4);
 if(frames<1||frames>36000||fps<=0||fps>240||I(p+12)!=bones)throw new InvalidDataException("Unsupported animation tracks");
 p+=16;
 for(int i=0;i<bones;i++){int len=I(p+4);if(len<(frames+1)*36||len>data.Length-p-8)throw new InvalidDataException("Invalid keyframes");tracks[i]=p+8;p+=len+8;}
 indices=new int[n*4];weights=new double[n*4];points=new Point[n];
 for(int j=0;j<n;j++){
 p=start+80*j;points[j]=new Point(F(p),F(p+4));
 for(int b=0;b<4;b++){int k=4*j+b;weights[k]=F(p+56+b*4);indices[k]=I(p+40+b*4);if(weights[k]>0&&(uint)indices[k]>=bones)throw new InvalidDataException("Bone index");}
 uv.Add(new Point((F(p+72)*tex.w-tex.left)/tex.image.PixelWidth,(F(p+76)*tex.h-tex.top)/tex.image.PixelHeight));
 }
 uv.Freeze();triangles.Freeze();
 }
 double At(int p,double blend){return F(p)+(F(p+36)-F(p))*blend;}
 Matrix[] PoseMatrices(double time){ double f=time*fps%frames;int frame=(int)f;double mix=f-frame;
 var mats=new Matrix[parents.Length];
 for(int i=0;i<parents.Length;i++){
 int p=tracks[i]+36*frame;
 double angle=At(p+20,mix),c=Math.Cos(angle),s=Math.Sin(angle),sx=At(p+24,mix),sy=At(p+28,mix);
 var m=new Matrix(c*sx,s*sx,-s*sy,c*sy,At(p,mix),At(p+4,mix));
 if(parents[i]>=0)m.Append(mats[parents[i]]);mats[i]=m;
 }
 for(int i=0;i<mats.Length;i++)mats[i]=inverse[i]*mats[i];
return mats;} public float[] Vertices(){
 var v=new float[points.Length*12];
 for(int i=0;i<points.Length;i++){
 int k=i*12;v[k]=(float)points[i].X;v[k+1]=(float)points[i].Y;
 v[k+2]=(float)uv[i].X;v[k+3]=(float)uv[i].Y;
 for(int j=0;j<4;j++){
 v[k+4+j]=weights[i*4+j]>0?indices[i*4+j]:0;
 v[k+8+j]=(float)weights[i*4+j];
 }}
 return v;
 }
 public void Skin(double time,float[] values){
 var mats=PoseMatrices(time);
 for(int i=0;i<mats.Length;i++){
 var m=mats[i];int k=12+i*8;
 values[k]=(float)m.M11;values[k+1]=(float)m.M21;values[k+2]=(float)m.OffsetX;
 values[k+4]=(float)m.M12;values[k+5]=(float)m.M22;values[k+6]=(float)m.OffsetY;
 }} public Point3DCollection Pose(double time){
 var mats=PoseMatrices(time); var vertices=new Point3D[points.Length];
 for(int j=0;j<points.Length;j++){
 double x=0,y=0;
 for(int k=j*4;k<j*4+4;k++){
 double w=weights[k];if(w<=0)continue;var v=mats[indices[k]].Transform(points[j]);x+=v.X*w;y+=v.Y*w;
 }
 vertices[j]=new Point3D(x,y,0);
 }
 return new Point3DCollection(vertices);
 }
}


