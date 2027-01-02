using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WinWid
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct SpriteGeometry
    {
        internal int Kind,X,Y,Width,Height;
    }

    internal sealed class WallpaperLayer : IDisposable
    {
        [DllImport(Engine.Library,CallingConvention=CallingConvention.Cdecl)]
        static extern int winwid_transform(SpriteGeometry geo,int width,int height,int x,int y,[Out] float[] matrix);
        internal readonly SpriteGeometry Geometry;
        internal readonly Bitmap Pixels;
        readonly float[] m=new float[6];

        internal WallpaperLayer(int kind,Rectangle bounds,Action<Graphics> paint)
        {
            Geometry=new SpriteGeometry {Kind=kind,X=bounds.X,Y=bounds.Y,Width=bounds.Width,Height=bounds.Height};
            Pixels=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(Pixels)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                paint(g);
            }
        }

        internal void Preview(Graphics g,Size size,Point point)
        {
            Engine.EnsureLoaded();
            Marshal.ThrowExceptionForHR(winwid_transform(Geometry,size.Width,size.Height,point.X,point.Y,m));
            var state=g.Save();
            using(var matrix=new Matrix(m[0],m[1],m[2],m[3],m[4],m[5])) {
                g.MultiplyTransform(matrix);
                g.InterpolationMode=InterpolationMode.Bilinear;
                g.DrawImage(Pixels,new Rectangle(Point.Empty,Pixels.Size));
            }
            g.Restore(state);
        }
        public void Dispose() { Pixels.Dispose(); }
    }

    internal sealed partial class WallpaperArt
    {
        internal WallpaperLayer[] Layers {get; private set;}
        internal void ReleaseLayers()
        {
            foreach(var layer in Layers) layer.Dispose();
            Layers=new WallpaperLayer[0];
        }
        WallpaperLayer[] MakeLayers(Size size)
        {
            if(scene==1) {
                var orb=Dashboard.Orb;
                return new[]{new WallpaperLayer(1,orb,g=>Dashboard.Motion(g,new Point(orb.Right,orb.Y+orb.Height/2)))};
            }
            int diameter=Math.Max(32,(int)(d*(scene==2?.27f:.42f)));
            return new[]{
                new WallpaperLayer(scene,new Rectangle(Point.Empty,size),scene==2?(Action<Graphics>)Curtain:Glass),
                new WallpaperLayer(4,new Rectangle(0,0,diameter,diameter),g=>{
                    float r=diameter*.5f;
                    LoopArt.Glow(g,Color.FromArgb(scene==2?130:90,C(scene==2?"ABFFF8":"FFFAFB")),r,r,r);
                    if(scene==2) for(int i=0;i<26;i++) {
                        float span=r*(.16f+.75f*(i%9)/9);
                        LoopArt.Dot(g,Color.FromArgb(215,Color.White),r+span*Cos(i*2.4),r+.68f*span*Sin(i*2.4),d*(.001f+.002f*(i%4)/3));
                    }
                })
            };
        }

        void Curtain(Graphics g)
        {
            using(var pen=new Pen(Color.White,Math.Max(1,d*.004f))) {
                for(int i=0;i<64;i++) {
                    float u=i/63f;
                    pen.Color=Color.FromArgb((int)(18+118*Sin(Math.PI*u)),Faces.Mix(C("6EFFE5"),C("CC89FF"),u));
                    g.DrawBezier(pen,-5,h*(.25f+.34f*u),w*.29f,h*(.005f+u*.21f),
                        w*.66f,h*(.84f-u*.49f),w+5,h*(.09f+.32f*u));
                }
            }
        }

        // Soft fields are rasterized once at low resolution, then interpolated.
        // All material is local artwork. No desktop images are sampled.
        void Mist(Graphics g)
        {
            using(var small=new Bitmap(240,160,PixelFormat.Format32bppPArgb))
            using(var field=Graphics.FromImage(small)) {
                field.Clear(C("3541BC"));
                LoopArt.Glow(field,C("9AF9FF"),26,31,168);
                LoopArt.Glow(field,C("FFF0CA"),175,4,137);
                LoopArt.Glow(field,C("FF95BC"),222,76,121);
                LoopArt.Glow(field,C("80D6FF"),202,170,93);
                LoopArt.Glow(field,C("342291"),48,161,130);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(small,new RectangleF(-6,-6,w+12,h+12));
            }
        }

        void Glass(Graphics g)
        {
            // Overlapping sculpted sheets with frosted edges and a narrow specular rim.
            g.ScaleTransform(w/1600f,h/1000f);
            var palettes=new[]{
                new[]{"FBC5FF","8DD4FF","7997F8","32249C"},
                new[]{"FFB4AF","FF97D5","8B7AFF","4020B6"},
                new[]{"E2FFFA","60DAFF","1652E9","251394"},
                new[]{"FFFDF8","9ED7FF","326BEB","391095"}};
            for(int i=0;i<4;i++) {
                using(var path=new GraphicsPath()) {
                    if(i==0) path.AddBezier(-40,105,633,1059,754,-268,1640,165);
                    if(i==1) path.AddBezier(-40,530,920,1052,914,13,1640,252);
                    if(i==2) path.AddBezier(-40,364,600,1156,1095,152,1640,560);
                    if(i==3) path.AddBezier(-40,790,438,1190,1106,458,1640,734);
                    var end=path.GetLastPoint();
                    path.AddLine(end.X,end.Y,1640,1060);
                    path.AddLine(1640,1060,-40,1060);
                    path.CloseFigure();
                    var p=palettes[i];
                    using(var wash=new LinearGradientBrush(new RectangleF(0,0,1600,1000),Color.White,Color.Black,118f)) {
                        wash.InterpolationColors=new ColorBlend {
                            Positions=new[]{0f,.34f,.65f,1f},
                            Colors=new[]{Color.FromArgb(180,C(p[0])),Color.FromArgb(116,C(p[1])),Color.FromArgb(180,C(p[2])),Color.FromArgb(236,C(p[3]))}
                        };
                        g.FillPath(wash,path);
                    }
                    var state=g.Save();
                    g.SetClip(path);
                    using(var pen=new Pen(Color.FromArgb(8,Color.White))) {
                        for(int n=12;n>0;n--) { pen.Width=n*n*.95f; g.DrawPath(pen,path); }
                    }
                    g.Restore(state);
                    using(var rim=new LinearGradientBrush(new RectangleF(0,0,1600,1000),
                        Color.FromArgb(32,Color.White),Color.FromArgb(222,Color.White),-29f))
                    using(var line=new Pen(rim,1.8f)) g.DrawPath(line,path);
                }
            }
        }
    }
}
