using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

// Draws clock and text layers to a one-byte coverage mask. The scene's own fonts belong to Wallpaper Engine,
// so each clock style uses a Windows font with a similar character.
static class Words{
 public static readonly string[] styles={"Outline","Poster","Light","Digital","Script","Mono","Handwritten","Modern"};
 static readonly string[][] fonts={new[]{"Segoe UI Black","Arial Black"},new[]{"Impact","Arial Black"},new[]{"Segoe UI Light","Segoe UI"},new[]{"Consolas"},new[]{"Segoe Script","Comic Sans MS"},new[]{"Consolas","Courier New"},new[]{"Ink Free","Segoe Print"},new[]{"Bahnschrift","Segoe UI Semibold"}};
 static FontFamily Family(string[] names){foreach(string n in names)try{var f=new FontFamily(n);if(f.Name==n)return f;f.Dispose();}catch(ArgumentException){}return new FontFamily(System.Drawing.Text.GenericFontFamilies.SansSerif);}
 static void Segments(GraphicsPath path,string text,float em){
 string[] map={"1110111","0010010","1011101","1011011","0111010","1101011","1101111","1010010","1111111","1111011"};float x=0,w=em*.46f,h=em*.86f,t=em*.085f;
 Action<float,float,bool> bar=(cx,cy,flat)=>{
 float l=(flat?w:h/2)/2-t*.62f,k=t/2;
 path.AddPolygon(flat?new[]{new PointF(cx-l,cy),new PointF(cx-l+k,cy-k),new PointF(cx+l-k,cy-k),new PointF(cx+l,cy),new PointF(cx+l-k,cy+k),new PointF(cx-l+k,cy+k)}:new[]{new PointF(cx,cy-l),new PointF(cx+k,cy-l+k),new PointF(cx+k,cy+l-k),new PointF(cx,cy+l),new PointF(cx-k,cy+l-k),new PointF(cx-k,cy-l+k)});};
 foreach(char c in text){
 if(c==':'){path.AddRectangle(new RectangleF(x+t*.4f,h*.28f,t,t));path.AddRectangle(new RectangleF(x+t*.4f,h*.66f,t,t));x+=t*2.6f;continue;}
 if(c<'0'||c>'9'){x+=w*.6f;continue;}
 string s=map[c-'0'];if(s[0]=='1')bar(x+w/2,0,true);if(s[1]=='1')bar(x,h/4,false);if(s[2]=='1')bar(x+w,h/4,false);if(s[3]=='1')bar(x+w/2,h/2,true);if(s[4]=='1')bar(x,h*.75f,false);if(s[5]=='1')bar(x+w,h*.75f,false);if(s[6]=='1')bar(x+w/2,h,true);
 x+=w+t*2.2f;
 }}
 // Style 0 to 7 is a clock style and -1 is plain text.
 public static byte[] Draw(string text,int style,float em,out int wide,out int high){
 using(var path=new GraphicsPath(FillMode.Winding))using(var family=Family(style<0?new[]{"Segoe UI Semibold","Microsoft YaHei UI","Segoe UI"}:fonts[style])){
 if(style==3)Segments(path,text,em);
 else{var look=family.IsStyleAvailable(FontStyle.Regular)?FontStyle.Regular:FontStyle.Bold;if(style==4&&family.IsStyleAvailable(FontStyle.Bold))look=FontStyle.Bold;path.AddString(text,family,(int)look,em,PointF.Empty,StringFormat.GenericTypographic);}
 if(path.PointCount==0){wide=high=1;return new byte[1];}
 if(style==4)using(var lean=new Matrix(1,0,-.12f,1,0,0))path.Transform(lean);
 var box=path.GetBounds();float room=(float)Math.Ceiling(em*.12f)+2;
 wide=(int)Math.Min(4096,Math.Ceiling(box.Width+room*2));high=(int)Math.Min(1024,Math.Ceiling(box.Height+room*2));
 using(var move=new Matrix(1,0,0,1,room-box.X,room-box.Y))path.Transform(move);
 using(var bmp=new Bitmap(wide,high,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(bmp)){
 g.Clear(Color.Black);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
 if(style==0){
 // Outlined letters with a solid drop edge.
 float step=em*.035f;using(var pen=new Pen(Color.White,Math.Max(1.5f,em*.028f)){LineJoin=LineJoin.Round})using(var under=new SolidBrush(Color.FromArgb(150,150,150))){
 g.TranslateTransform(step,step);g.FillPath(under,path);g.ResetTransform();g.FillPath(Brushes.Black,path);g.DrawPath(pen,path);}
 }else if(style==4){
 for(int i=4;i>0;i--)using(var pen=new Pen(Color.FromArgb(26,255,255,255),em*.05f*i){LineJoin=LineJoin.Round})g.DrawPath(pen,path);g.FillPath(Brushes.White,path);
 }else g.FillPath(Brushes.White,path);
 var data=bmp.LockBits(new Rectangle(0,0,wide,high),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);var result=new byte[wide*high];
 try{var row=new byte[wide*4];for(int y=0;y<high;y++){System.Runtime.InteropServices.Marshal.Copy(new IntPtr(data.Scan0.ToInt64()+(long)y*data.Stride),row,0,row.Length);for(int x=0;x<wide;x++)result[y*wide+x]=row[x*4+1];}}finally{bmp.UnlockBits(data);}
 return result;
 }}}
}
