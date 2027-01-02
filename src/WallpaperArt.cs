using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace WinWid
{
    // Use the same scene in the picker and on the desktop. Keep expensive gradients
    // and scenery in one immutable backing bitmap for the lifetime of a display size.
    internal sealed partial class WallpaperArt : IDisposable
    {
        readonly Bitmap backdrop;
        readonly int scene;
        readonly float w,h,d;
        internal readonly Nexus Dashboard;
        static Color C(string value) { return Faces.Hex(value); }
        static float Sin(double a) { return (float)Math.Sin(a); }
        static float Cos(double a) { return (float)Math.Cos(a); }

        internal WallpaperArt(int id,Size size,Rectangle[] widgets=null)
        {
            scene=id;
            w=size.Width; h=size.Height; d=Math.Min(h,w);
            backdrop=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(backdrop)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var wash=new LinearGradientBrush(new RectangleF(0,0,w,h),C(id==1?"050C19":"100D39"),
                    C(id==1?"091F32":"8066AC"),90f)) g.FillRectangle(wash,0,0,w,h);
                if(id==1) {
                    Dashboard=new Nexus(size,widgets??new Rectangle[0]);
                    Dashboard.Backdrop(g,size);
                } else if(id==2) Valley(g);
                else Mist(g);
            }
            Layers=MakeLayers(size);
        }

        void Valley(Graphics g)
        {
            LoopArt.Glow(g,Color.FromArgb(126,C("53F0D9")),w*.34f,h*.47f,d*.6f);
            LoopArt.Glow(g,Color.FromArgb(142,C("FF80BC")),w*.76f,h*.59f,d*.59f);
            var rng=new Random(207);
            for(int i=0;i<260;i++)
                LoopArt.Dot(g,Color.FromArgb(rng.Next(60,228),Color.White),rng.Next((int)w),rng.Next((int)(h*.75f)),d*(float)(rng.NextDouble()*.0016+.0004));
            float x=w*.725f,y=h*.385f;
            LoopArt.Glow(g,Color.FromArgb(125,C("FFF2D1")),x,y,d*.18f);
            LoopArt.Dot(g,C("FFF2DA"),x,y,d*.066f);
            for(int i=0;i<4;i++) {
                using(var path=new GraphicsPath())
                using(var b=new SolidBrush(C(new[]{"48427E","2D3160","15204A","090F2A"}[i]))) {
                    path.AddLine(0,h,0,h*.74f);
                    for(int j=0;j<180;j++) {
                        float u=j/179f;
                        float level=.66f+.074f*i+.087f*Sin(6*u+i*.6f)+.037f*Cos(u*19+i*3)+.012f*Sin(u*72+i);
                        path.AddLine(path.GetLastPoint(),new PointF(w*u,h*level));
                    }
                    path.AddLine(w,h,w,h+1);
                    g.FillPath(b,path);
                }
            }
        }
        internal void Draw(Graphics g,Point cursor,long tick,DateTime now,bool includeMotion=true)
        {
            g.DrawImageUnscaled(backdrop,0,0);
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            if(scene==1) Dashboard.Data(g,tick,now);
            if(includeMotion) foreach(var layer in Layers) layer.Preview(g,backdrop.Size,cursor);
            g.Restore(state);
        }
        public void Dispose()
        {
            ReleaseLayers();
            backdrop.Dispose();
        }
    }
}
