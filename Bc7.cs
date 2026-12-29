using System;

// BC7 encoder. Most blocks fit one color line (mode 6). Harder ones also try separate alpha (mode 5)
// and two halves with their own lines (mode 1 when opaque, mode 7 otherwise). The halves match ETC2 sub-blocks.
unsafe struct Bc7{
 // One fitted line: endpoints as stored bits, low bits and an index for each of its pixels.
 struct Line{public fixed int a[4];public fixed int b[4];public int pa,pb,error;public fixed int index[16];}
 static readonly int[][] weights={null,null,new[]{0,21,43,64},new[]{0,9,18,27,37,46,55,64},new[]{0,4,9,13,17,21,26,30,34,38,43,47,51,55,60,64}};
 ulong low,high;int bit;
 void Put(int value,int count){
 if(bit<64){low|=(ulong)value<<bit;if(bit+count>64)high|=(ulong)value>>64-bit;}else high|=(ulong)value<<bit-64;
 bit+=count;
 }
 static int Grow(int v,int bits){return bits==8?v:(v<<8-bits)|(v>>2*bits-8);}
 // low: 0 has no extra bit, 1 shares it between both ends, 2 gives each end its own.
 static float Snap(float* v,int from,int to,int bits,int extra,int* q){
 float err=0;int total=bits+(extra<0?0:1),max=(1<<bits)-1;
 for(int c=from;c<to;c++){
 float want=v[c]*((1<<total)-1)/255f;int n=(int)(extra<0?want+.5f:(want-extra)*.5f+.5f);n=n<0?0:n>max?max:n;q[c]=n;
 float d=v[c]-Grow(extra<0?n:n*2+extra,total);err+=d*d;
 }
 return err;
 }
 static void Ends(float* lo,float* hi,int from,int to,int bits,int kind,bool opaque,Line* r){
 if(kind==0){r->pa=r->pb=-1;Snap(lo,from,to,bits,-1,r->a);Snap(hi,from,to,bits,-1,r->b);return;}
 if(kind==1){
 float zero=Snap(lo,from,to,bits,0,r->a)+Snap(hi,from,to,bits,0,r->b),one=Snap(lo,from,to,bits,1,r->a)+Snap(hi,from,to,bits,1,r->b);
 r->pa=r->pb=one<=zero?1:0;
 }else{
 r->pa=opaque||Snap(lo,from,to,bits,1,r->a)<=Snap(lo,from,to,bits,0,r->a)?1:0;
 r->pb=opaque||Snap(hi,from,to,bits,1,r->b)<=Snap(hi,from,to,bits,0,r->b)?1:0;
 }
 Snap(lo,from,to,bits,r->pa,r->a);Snap(hi,from,to,bits,r->pb,r->b);
 }
 static void Match(int* px,int* set,int count,int from,int to,int bits,int steps,Line* r){
 var weight=weights[steps];int top=weight.Length-1,total=bits+(r->pa<0?0:1);int* line=stackalloc int[64];
 for(int c=from;c<to;c++){
 int a=Grow(r->pa<0?r->a[c]:r->a[c]*2+r->pa,total),b=Grow(r->pb<0?r->b[c]:r->b[c]*2+r->pb,total);
 for(int i=0;i<=top;i++)line[i*4+c]=((64-weight[i])*a+weight[i]*b+32)>>6;
 }
 int len=0;for(int c=from;c<to;c++){int d=line[top*4+c]-line[c];len+=d*d;}
 float scale=len==0?0:top/(float)len;r->error=0;
 for(int i=0;i<count;i++){
 int* s=px+set[i]*4;int dot=0;for(int c=from;c<to;c++)dot+=(s[c]-line[c])*(line[top*4+c]-line[c]);
 int k=(int)(dot*scale+.5f);k=k<0?0:k>top?top:k;int best=int.MaxValue,pick=k;
 for(int j=Math.Max(0,k-1);j<=k+1&&j<=top;j++){
 int e=0;for(int c=from;c<to;c++){int d=s[c]-line[j*4+c];e+=d*d;}
 if(e<best){best=e;pick=j;}
 }
 r->index[i]=pick;r->error+=best;
 }}
 static Line Fit(int* px,int* set,int count,int from,int to,int bits,int kind,int steps,bool opaque){
 float* mean=stackalloc float[4];float* cov=stackalloc float[16];for(int i=0;i<16;i++)cov[i]=0;
 for(int c=from;c<to;c++){float sum=0;for(int i=0;i<count;i++)sum+=px[set[i]*4+c];mean[c]=sum/count;}
 for(int i=0;i<count;i++)for(int c=from;c<to;c++){float d=px[set[i]*4+c]-mean[c];for(int k=from;k<to;k++)cov[c*4+k]+=d*(px[set[i]*4+k]-mean[k]);}
 int main=from;for(int c=from;c<to;c++)if(cov[c*5]>cov[main*5])main=c;
 float* axis=stackalloc float[4];float* next=stackalloc float[4];for(int c=from;c<to;c++)axis[c]=cov[main*4+c];
 for(int turn=0;turn<5;turn++){
 float big=0;for(int c=from;c<to;c++){next[c]=0;for(int k=from;k<to;k++)next[c]+=cov[c*4+k]*axis[k];big=Math.Max(big,Math.Abs(next[c]));}
 if(big<=0)break;for(int c=from;c<to;c++)axis[c]=next[c]/big;
 }
 float len=0,min=0,max=0;for(int c=from;c<to;c++)len+=axis[c]*axis[c];
 if(len>0)for(int i=0;i<count;i++){float d=0;for(int c=from;c<to;c++)d+=(px[set[i]*4+c]-mean[c])*axis[c];d/=len;min=Math.Min(min,d);max=Math.Max(max,d);}
 float* lo=stackalloc float[4];float* hi=stackalloc float[4];for(int c=from;c<to;c++){lo[c]=mean[c]+axis[c]*min;hi[c]=mean[c]+axis[c]*max;}
 Line best;Ends(lo,hi,from,to,bits,kind,opaque,&best);Match(px,set,count,from,to,bits,steps,&best);
 // Refit the ends to the chosen steps by least squares and keep the result when it is closer.
 var weight=weights[steps];
 for(int turn=0;turn<2&&best.error>0;turn++){
 float aa=0,bb=0,ab=0;for(int c=from;c<to;c++)next[c]=axis[c]=0;
 for(int i=0;i<count;i++){float t=weight[best.index[i]]/64f,u=1-t;aa+=u*u;bb+=t*t;ab+=u*t;for(int c=from;c<to;c++){next[c]+=u*px[set[i]*4+c];axis[c]+=t*px[set[i]*4+c];}}
 float det=aa*bb-ab*ab;if(det<.0001f)break;
 for(int c=from;c<to;c++){lo[c]=(next[c]*bb-axis[c]*ab)/det;hi[c]=(axis[c]*aa-next[c]*ab)/det;}
 Line r;Ends(lo,hi,from,to,bits,kind,opaque,&r);Match(px,set,count,from,to,bits,steps,&r);
 if(r.error>=best.error)break;best=r;
 }
 // The first index of each line drops its top bit, so that bit must be zero.
 int top=weight.Length-1;
 if(set[count-1]==15&&set[0]!=0?best.index[count-1]*2>top:best.index[0]*2>top){
 for(int c=from;c<to;c++){int t=best.a[c];best.a[c]=best.b[c];best.b[c]=t;}
 int p=best.pa;best.pa=best.pb;best.pb=p;for(int i=0;i<count;i++)best.index[i]=top-best.index[i];
 }
 return best;
 }
 void Halves(int mode,int shape,int channels,int bits,int steps,Line one,Line two){
 Put(1<<mode,mode+1);Put(shape,6);
 for(int c=0;c<channels;c++){Put(one.a[c],bits);Put(one.b[c],bits);Put(two.a[c],bits);Put(two.b[c],bits);}
 if(mode==1){Put(one.pa,1);Put(two.pa,1);}else{Put(one.pa,1);Put(one.pb,1);Put(two.pa,1);Put(two.pb,1);}
 int i=0,j=0;for(int k=0;k<16;k++){bool second=shape==0?(k&3)>1:k>7;Put(second?two.index[j++]:one.index[i++],k==0||k==15?steps-1:steps);}
 }
 // Returns the squared error over all four channels.
 public static int Encode(int[] src,int x,int stride,byte[] dst,int at){
 int* px=stackalloc int[64];int* all=stackalloc int[16];int first=src[x];bool flat=true,opaque=true;
 for(int i=0;i<16;i++){
 int v=src[x+(i&3)+(i>>2)*stride];if(v!=first)flat=false;all[i]=i;
 int* s=px+i*4;s[0]=v>>16&255;s[1]=v>>8&255;s[2]=v&255;s[3]=(int)((uint)v>>24);if(s[3]!=255)opaque=false;
 }
 var o=new Bc7();int left=0;
 if(flat&&first==0)o.low=64;
 else{
 var full=Fit(px,all,16,0,4,7,2,4,opaque);int error=full.error,mode=6,shape=0;Line one=full,two=full;
 if(error>80){
 if(!opaque){
 var rgb=Fit(px,all,16,0,3,7,0,2,false);var alpha=Fit(px,all,16,3,4,8,0,2,false);
 if(rgb.error+alpha.error<error){error=rgb.error+alpha.error;mode=5;one=rgb;two=alpha;}
 }
 int* a=stackalloc int[8];int* b=stackalloc int[8];
 for(int s=0;s<2;s++){
 int i=0,j=0;for(int k=0;k<16;k++)if(s==0?(k&3)>1:k>7)b[j++]=k;else a[i++]=k;
 var p=Fit(px,a,8,0,opaque?3:4,opaque?6:5,opaque?1:2,opaque?3:2,false);if(p.error>=error)continue;
 var q=Fit(px,b,8,0,opaque?3:4,opaque?6:5,opaque?1:2,opaque?3:2,false);if(p.error+q.error>=error)continue;
 error=p.error+q.error;mode=opaque?1:7;shape=s==0?0:13;one=p;two=q;
 }}
 left=error;
 if(mode==1)o.Halves(1,shape,3,6,3,one,two);
 else if(mode==7)o.Halves(7,shape,4,5,2,one,two);
 else if(mode==5){
 o.Put(32,6);o.Put(0,2);for(int c=0;c<3;c++){o.Put(one.a[c],7);o.Put(one.b[c],7);}
 o.Put(two.a[3],8);o.Put(two.b[3],8);
 for(int i=0;i<16;i++)o.Put(one.index[i],i==0?1:2);for(int i=0;i<16;i++)o.Put(two.index[i],i==0?1:2);
 }else{
 o.Put(64,7);for(int c=0;c<4;c++){o.Put(full.a[c],7);o.Put(full.b[c],7);}
 o.Put(full.pa,1);o.Put(full.pb,1);for(int i=0;i<16;i++)o.Put(full.index[i],i==0?3:4);
 }}
 fixed(byte* d=&dst[at]){((ulong*)d)[0]=o.low;((ulong*)d)[1]=o.high;}
 return left;
 }
}
