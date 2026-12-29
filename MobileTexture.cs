using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

sealed class MobileTexture {
 static int I(byte[] a,int n){return BitConverter.ToInt32(a,n);}
 static int Length(byte[] src,ref int p,int n){
 if(n==15){int b;do{b=src[p++];n=checked(n+b);}while(b==255);}
 return n;
 }
 // Writes the encoded blocks into a shared buffer that may be larger than this texture.
 static void Expand(byte[] src,byte[] dst,int size){
 if(I(src,83)!=src.Length-87)throw new InvalidDataException("Unexpected mipmap layout");
 int p=87,q=0;
 if(I(src,75)==0){if(src.Length-87<size)throw new InvalidDataException("Incomplete texture");Buffer.BlockCopy(src,p,dst,0,size);return;}
 while(p<src.Length){
 int code=src[p++],lit=Length(src,ref p,code>>4);
 if(lit>size-q)throw new InvalidDataException("Texture overflow");
 Buffer.BlockCopy(src,p,dst,q,lit);q+=lit;p+=lit;
 if(p==src.Length)break;
 int back=src[p++]|src[p++]<<8;
 if(back==0||back>q)throw new InvalidDataException("Bad texture offset");
 int end=checked(q+4+Length(src,ref p,code&15));
 if(end>size)throw new InvalidDataException("Texture overflow");
 while(q<end){dst[q]=dst[q-back];q++;}
 }
 if(q!=size)throw new InvalidDataException("Incomplete texture");
 }
 static int[] modifiers={2,8,5,17,9,29,13,42,18,60,24,80,33,106,47,183};
 static int[] distances={3,6,11,16,23,32,41,64};
 static int[] alpha={2,5,8,14,2,6,9,12,1,4,7,12,1,3,5,12,2,5,7,11,2,6,8,10,3,6,7,10,2,4,7,10,1,5,7,9,1,4,7,9,1,3,7,9,1,4,6,9,2,3,6,9,0,1,2,9,3,5,7,8,2,4,6,8};
 static int clip(int x){return x<0?0:x>255?255:x;}
 static int six(int v){v&=63;return v*4+(v>>4);}
 static int seven(int v){v&=127;return v*2+(v>>6);}
 static int five(int v){return v*8+(v>>2);}
 static int delta(int v){return (v&3)-(v&4);}
 static int plane(int a,int b,int c,int x,int y){return a+(((b-a)*x+(c-a)*y+2)>>2);}
 static int Pixel(int r,int g,int b,int a){return a<<24|clip(r)*a/255<<16|clip(g)*a/255<<8|clip(b)*a/255;}
 static void Decode(byte[] t,int p,int[] dst,int start,int stride){
 int baseA=t[p],mul=t[p+1]>>4,table=(t[p+1]&15)*4;
 ulong bits=0;for(int i=2;i<8;i++)bits=bits*256+t[p+i];
 int a=t[p+8],b=t[p+9],c=t[p+10],d=t[p+11],e=t[p+12],f=t[p+13],g=t[p+14],h=t[p+15];
 int r=a>>3,u=b>>3,v=c>>3,R=r+delta(a),U=u+delta(b),V=v+delta(c);
 int mode=0,dist=0,rr=0,gg=0,bb=0;
 if((d&2)==0){r=(a>>4)*17;u=(b>>4)*17;v=(c>>4)*17;R=(a&15)*17;U=(b&15)*17;V=(c&15)*17;}
 else if((uint)R>31){
 mode=1;r=((a>>1&12)|(a&3))*17;u=(b>>4)*17;v=(b&15)*17;R=(c>>4)*17;U=(c&15)*17;V=(d>>4)*17;
 dist=distances[(d>>1&6)|(d&1)];
 }else if((uint)U>31){
 mode=2;r=(a>>3&15)*17;u=((a&7)*2+(b>>4&1))*17;v=((b&8)+(b&3)*2+(c>>7))*17;
 R=(c>>3&15)*17;U=((c&7)*2+(d>>7))*17;V=(d>>3&15)*17;
 dist=distances[(d&4)+(d&1)*2+((r*65536+u*256+v>=R*65536+U*256+V)?1:0)];
 }else if((uint)V>31){
 mode=3;r=six(a>>1);u=seven(a<<6|(b>>1&63));v=six(b<<5|(c>>1&24)|(c&3)<<1|d>>7);
 R=six((d>>1&62)|(d&1));U=seven(e>>1);V=six(e<<5|f>>3);
 rr=six(f<<3|g>>5);gg=seven(g<<2|h>>6);bb=six(h);
 }else{r=five(r);u=five(u);v=five(v);R=five(R);U=five(U);V=five(V);}
 for(int k=0;k<16;k++){
 int x=k>>2,y=k&3,idx=(int)(bits>>(45-k*3))&7;
 int m=alpha[table+(idx&3)],opacity=clip(baseA+mul*(idx<4? -m-1:m));if(opacity==0)continue;
 int dest=start+y*stride+x;
 if(mode==3){dst[dest]=Pixel(plane(r,R,rr,x,y),plane(u,U,gg,x,y),plane(v,V,bb,x,y),opacity);continue;}
 int selector=((e*256+f)>>k&1)*2+((g*256+h)>>k&1);
 bool first;int add;
 if(mode==1){first=selector==0;add=selector==1?dist:selector==3?-dist:0;}
 else if(mode==2){first=selector<2;add=(selector&1)==0?dist:-dist;}
 else{first=((d&1)==0?x:y)<2;int code=first?d>>5:d>>2&7;add=modifiers[code*2+(selector&1)]*(selector<2?1:-1);}
 dst[dest]=Pixel((first?r:R)+add,(first?u:U)+add,(first?v:V)+add,opacity);
 }}
 // Only the layout is kept. Pixels are decoded a few rows at a time when a renderer asks for them.
 public const int MaxShift=2,Align=4<<MaxShift;
 public int left,top,w,h,width,height,kind,bytes;
 // Size of the picture inside the padded texture.
 public double ScaleX,ScaleY;
 public int UsedWidth{get{return Math.Min(width,w-left);}}
 public int UsedHeight{get{return Math.Min(height,h-top);}}
 public static int Size(byte[] data){
 if(data.Length<88)throw new InvalidDataException("Unsupported mobile texture encoding");
 int w=I(data,67),h=I(data,71);
 int kind=I(data,18),size=kind==8?w*h*2:w*h;
 // 5 is ETC2 with alpha. Masks are 8 (two channels) or 9 (one channel).
 if(w<4||h<4||w>8192||h>8192||(kind!=5&&kind!=8&&kind!=9)||(kind==5&&(w%4+h%4)!=0)||I(data,79)!=size)throw new InvalidDataException("Unsupported mobile texture encoding");
 return size;
 }
 public static void Read(byte[] data,byte[] texels){Expand(data,texels,Size(data));}
 public MobileTexture(byte[] data,byte[] t){
 w=I(data,67);h=I(data,71);kind=I(data,18);bytes=Size(data);Read(data,t);
 ScaleX=I(data,34)>0&&I(data,34)<=w?I(data,34)/(double)w:1;ScaleY=I(data,38)>0&&I(data,38)<=h?I(data,38)/(double)h:1;
 if(kind!=5){width=w;height=h;return;}
 left=w;top=h;int right=0,bottom=0;
 for(int y=0;y<h;y+=4)for(int x=0;x<w;x+=4){
 int p=y*w+x*4;if(t[p]==0&&t[p+1]<16)continue;
 left=Math.Min(x,left);top=Math.Min(y,top);right=Math.Max(right,x+4);bottom=Math.Max(bottom,y+4);}
 if(right==0){left=top=0;return;}
 width=(right-left+Align-1)/Align*Align;height=(bottom-top+Align-1)/Align*Align;
 }
 // Decodes four output rows. Each output pixel averages a square of 1<<shift source pixels.
 void Rows(byte[] t,int row,int shift,int[] full,int[] small){
 int rows=4<<shift,y0=top+row*rows,used=UsedWidth;
 Array.Clear(full,0,full.Length);
 for(int y=0;y<rows&&y0+y<h;y+=4)for(int x=0;x<used;x+=4){
 int p=(y0+y)*w+(left+x)*4;if(t[p]==0&&t[p+1]<16)continue;
 Decode(t,p,full,y*width+x,width);}
 // Repeat the last row and column so padding does not darken an opaque edge.
 if(used<width)for(int y=0;y<rows;y++)for(int x=used;x<width;x++)full[y*width+x]=full[y*width+used-1];
 int last=h-y0;
 if(last<=0){
 last=1;for(int x=0;x<used;x+=4){int p=(h-4)*w+(left+x)*4;if(t[p]!=0||t[p+1]>=16)Decode(t,p,full,x,width);}
 Array.Copy(full,3*width,full,0,width);for(int x=used;x<width;x++)full[x]=full[used-1];
 }
 if(last<rows)for(int y=last;y<rows;y++)Array.Copy(full,(last-1)*width,full,y*width,width);
 if(shift==0)return;
 int n=1<<shift,round=1<<(2*shift-1),wide=width>>shift;
 for(int y=0;y<4;y++)for(int x=0;x<wide;x++){
 int a=round,r=round,g=round,b=round;
 for(int j=0;j<n;j++)for(int i=0;i<n;i++){int c=full[(y*n+j)*width+x*n+i];a+=(int)((uint)c>>24);r+=c>>16&255;g+=c>>8&255;b+=c&255;}
 small[y*wide+x]=a>>2*shift<<24|r>>2*shift<<16|g>>2*shift<<8|b>>2*shift;
 }}
 void Each(byte[] t,int shift,Action<int,int[]> use){
 int wide=width>>shift;
 Parallel.For(0,height>>shift+2,
 ()=>new[]{new int[width*(4<<shift)],shift==0?null:new int[wide*4]},
 (row,state,buf)=>{Rows(t,row,shift,buf[0],buf[1]);use(row,shift==0?buf[0]:buf[1]);return buf;},buf=>{});
 }
 // Masks: one or two bytes per pixel, optionally averaged down.
 public byte[] Mask(byte[] t,int shift,out int wide,out int high){
 int n=1<<shift,ch=kind==8?2:1;wide=w>>shift;high=h>>shift;var data=new byte[wide*high*ch];
 for(int y=0;y<high;y++)for(int x=0;x<wide;x++)for(int c=0;c<ch;c++){
 int sum=0;for(int j=0;j<n;j++)for(int i=0;i<n;i++)sum+=t[((y*n+j)*w+x*n+i)*ch+c];
 data[(y*wide+x)*ch+c]=(byte)((sum+(n*n>>1))/(n*n));}
 return data;
 }
 public byte[] Pixels(byte[] t,int shift){
 int row=(width>>shift)*16;var data=new byte[row*(height>>shift+2)];
 Each(t,shift,(y,src)=>Buffer.BlockCopy(src,0,data,y*row,row));
 return data;
 }
 // BC7 takes one byte per pixel instead of four and the GPU samples it directly.
 // A small layer that would lose visible detail (under 40 dB) returns null so the caller keeps it uncompressed.
 public byte[] Compress(byte[] t,int shift){
 int wide=width>>shift;long total=0,seen=0;var data=new byte[wide*(height>>shift)];
 Each(t,shift,(y,src)=>{long sum=0,n=0;for(int x=0;x<wide;x+=4)sum+=Bc7.Encode(src,x,wide,data,y*wide*4+x*4);
 for(int i=0;i<wide*4;i++)if(src[i]!=0)n++;Interlocked.Add(ref total,sum);Interlocked.Add(ref seen,n);});
 return data.Length<2097152&&total>6.5*4*seen?null:data;
 }
}
