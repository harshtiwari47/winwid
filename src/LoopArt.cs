using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WinWid
{
    // Resolution-independent artwork for the four original bundled loops.
    internal static class LoopArt
    {
        static Color C(string hex) { return Faces.Hex(hex); }
        static float Sin(double a) { return (float)Math.Sin(a); }
        static float Cos(double a) { return (float)Math.Cos(a); }

        internal static void Dot(Graphics g,Color color,float x,float y,float r)
        {
            using(var b=new SolidBrush(color)) g.FillEllipse(b,x-r,y-r,r*2,r*2);
        }
        internal static void Glow(Graphics g,Color color,float x,float y,float radius)
        {
            using(var path=new GraphicsPath()) {
                path.AddEllipse(x-radius,y-radius,2*radius,2*radius);
                using(var brush=new PathGradientBrush(path)) {
                    brush.CenterColor=color;
                    brush.SurroundColors=new[]{Color.FromArgb(0,color)};
                    g.FillPath(brush,path);
                }
            }
        }
        internal static void Draw(Graphics g,Size size,int id,int index)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(size.Width/640f,size.Height/360f);
            double t=Math.PI*2*index/100;
            string[] sky={"FC8368","100E36","FFE2D8","0A1336"};
            string[] horizon={"FFDB94","483786","FFBFC1","7064AF"};
            using(var wash=new LinearGradientBrush(new Rectangle(0,0,641,361),C(sky[id]),C(horizon[id]),90))
                g.FillRectangle(wash,0,0,640,360);
            if(id==1 || id==3) for(int i=0;i<94;i++)
                Dot(g,Color.FromArgb(132+(int)(98*Sin(i+t*2)),Color.White),i*239%640,i*i*41%360, .65f+i%4*.32f);
            if(id==1) {
                var s=g.Save();
                g.TranslateTransform(320,180);
                g.RotateTransform(-15);
                Glow(g,Color.FromArgb(125,C("A773FA")),0,0,180);
                using(var ring=new Pen(C("FFE4A1"),11)) {
                    g.DrawEllipse(ring,-196,-34,392,68);
                    using(var world=new LinearGradientBrush(new Rectangle(-103,-103,206,206),C("EEAEFF"),C("593ECF"),90))
                        g.FillEllipse(world,-102,-102,204,204);
                    using(var path=new GraphicsPath()) {
                        path.AddEllipse(-102,-102,204,204);
                        g.SetClip(path);
                        for(int i=0;i<5;i++) {
                            float y=-72+i*34+Sin(t+i)*5;
                            using(var stripe=new Pen(Color.FromArgb(60,Color.White),i%2==0?16:5))
                                g.DrawBezier(stripe,-120,y,0,y+20,56,y-20,130,y);
                        }
                        g.ResetClip();
                    }
                    g.DrawArc(ring,-196,-34,392,68,0,180);
                }
                g.Restore(s);
            } else if(id==2) {
                float y=178+12*Sin(t);
                for(int i=0;i<12;i++) {
                    var state=g.Save();
                    g.TranslateTransform(320,y);
                    g.RotateTransform(i*30+9*Sin(t));
                    using(var b=new SolidBrush(C("FF7168"))) g.FillEllipse(b,-25,-135,50,103);
                    using(var b=new SolidBrush(C("FFF8EF"))) g.FillEllipse(b,-18,-115,36,87);
                    g.Restore(state);
                }
                Dot(g,C("FFCA4E"),320,y,62);
                float h=Sin(t)>.98?2:9;
                foreach(int d in new[]{-1,1}) {
                    g.FillEllipse(Brushes.MidnightBlue,315+d*22,y-h-9,10,2*h);
                    Dot(g,C("FF9371"),320+d*38,y+9,8);
                }
                using(var p=new Pen(C("522349"),6){StartCap=LineCap.Round,EndCap=LineCap.Round})
                    g.DrawArc(p,299,y-10,42,38,28,124);
                for(int i=0;i<8;i++) {
                    float x=i%2==0?65+10*i:580-9*i,z=70+i/2*75;
                    float r=11+7*Sin(i+t*2);
                    using(var b=new SolidBrush(C("FC5581"))) g.FillPolygon(b,new[]{new PointF(x-r,z),new PointF(x-3,z-3),new PointF(x,z-r*1.3f),new PointF(x+3,z-3),new PointF(x+r,z),new PointF(x+3,z+3),new PointF(x,z+r*1.3f),new PointF(x-3,z+3)});
                }
            } else {
                bool night=id==3;
                float x=night?457:320,y=night?101:156+18*Sin(t);
                Glow(g,Color.FromArgb(130,Color.LightYellow),x,y,night?137:199);
                if(night) {
                    using(var path=new GraphicsPath()) {
                        path.AddArc(x-51,y-51,102,102,-68,277);
                        path.AddBezier(path.GetLastPoint(),new PointF(x+10,y+47),new PointF(x+49,y-25),new PointF(x+19,y-47));
                        g.FillPath(Brushes.LemonChiffon,path);
                    }
                } else {
                    Dot(g,C("FFF4B9"),x,y,76);
                    using(var p=new Pen(C("563146"),3)) for(int i=0;i<3;i++) {
                        float a=95+i*47+15*Sin(t),b=84-i*15,wing=6*Sin(3*t+i);
                        g.DrawBezier(p,a-13,b-wing,a-6,b-2,a-4,b-3,a,b+4);
                        g.DrawBezier(p,a,b+4,a+4,b-3,a+6,b-2,a+13,b-wing);
                    }
                }
                var tones=night?new[]{"454681","263A69","142D52","0A1A32"}:new[]{"F48D5E","D65A52","983D57","492343"};
                for(int i=0;i<4;i++) {
                    float a=198+i*43+Sin(t+i)*9;
                    using(var hill=new GraphicsPath())
                    using(var b=new SolidBrush(C(tones[i]))) {
                        hill.AddBezier(-10,a,180,a-165*Cos(t+i),298,a+144*Sin(t+i),660,a-38);
                        hill.AddLine(660,370,-10,370);
                        g.FillPath(b,hill);
                    }
                }
                if(night) {
                    for(int i=0;i<48;i++) {
                        float a=i*14,baseY=363,tree=33+34*Sin(i*4)+96*Math.Abs(a-320)/320;
                        for(int j=0;j<4;j++) {
                            float b=baseY-tree+tree*j*.19f,r=tree*(.072f+.031f*j);
                            g.FillPolygon(Brushes.MidnightBlue,new[]{new PointF(a,b),new PointF(a+r,b+tree*.46f),new PointF(a-r,b+tree*.46f)});
                        }
                    }
                }
            }
        }

        // Cache the planet, its glow and rings. Only the satellite and stars move.
        internal static void Orbit(Graphics g,Size size,int index)
        {
            double t=Math.PI*2*index/100;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(size.Width/640f,size.Height/360f);
            for(int i=0;i<24;i++) {
                int sx=i*239%640,sy=i*i*41%360;
                if(Math.Abs(sx-320)>205 || Math.Abs(sy-180)>122)
                    Dot(g,Color.FromArgb((int)(90+86*Sin(i+t*2)),Color.White),sx,sy,1.7f);
            }
            g.TranslateTransform(320,180);
            g.RotateTransform(-15);
            float x=213*Cos(t),v=89*Sin(t);
            Dot(g,C("F39561"),x,v,17);
            Dot(g,C("FFE9A2"),x-3,v-4,13);
        }

        // Reuse a small set of antialiased sprites rather than rasterizing 21
        // path gradients, the forest and the entire sky on each animation tick.
        static readonly Bitmap[] lights=new Bitmap[32];
        internal static void Fireflies(Graphics g,Size size,int index)
        {
            double t=Math.PI*2*index/100;
            for(int i=0;i<21;i++) {
                float x=(28+i*157%584+18*Sin(t+i))*size.Width/640;
                float y=(61+i*99%272+19*Cos(t*2+i))*size.Height/360;
                int r=Math.Max(2,Math.Min(31,(int)Math.Round((2.6+1.55*Cos(t*2+i*7))*size.Width/128)));
                if(lights[r]==null) {
                    var sprite=new Bitmap(2*r+2,2*r+2,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using(var layer=Graphics.FromImage(sprite)) {
                        layer.SmoothingMode=SmoothingMode.AntiAlias;
                        Glow(layer,Color.FromArgb(174,C("CBFF9A")),r+1,r+1,r);
                        Dot(layer,C("FFFEB3"),r+1,r+1,Math.Max(1,r*.20f));
                    }
                    lights[r]=sprite;
                }
                g.DrawImageUnscaled(lights[r],(int)Math.Round(x)-r-1,(int)Math.Round(y)-r-1);
            }
        }
    }
}
