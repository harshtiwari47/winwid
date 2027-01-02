using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace WinWid
{
    internal static partial class Faces
    {
        internal static Color Mix(Color a,Color b,float ratio)
        {
            return Color.FromArgb((int)(a.R+(b.R-a.R)*ratio),(int)(a.G+(b.G-a.G)*ratio),(int)(a.B+(b.B-a.B)*ratio));
        }

        // Only the static artwork is reusable. Limit the UI-thread cache to 16 small tiles (~4.5 MiB).
        sealed class Tile
        {
            internal int Effect,Fill,Tint;
            internal Bitmap Image;
        }
        static readonly List<Tile> tiles=new List<Tile>();

        static Bitmap SurfaceTile(int effect,Color fill,Color tint)
        {
            int i=tiles.FindIndex(t=>t.Effect==effect && t.Fill==fill.ToArgb() && t.Tint==tint.ToArgb());
            if(i>=0) {
                var tile=tiles[i];
                tiles.RemoveAt(i);
                tiles.Add(tile);
                return tile.Image;
            }
            var image=new Bitmap(360,204,PixelFormat.Format32bppPArgb);
            try {
                using(var canvas=Graphics.FromImage(image)) {
                    canvas.SmoothingMode=SmoothingMode.AntiAlias;
                    Texture(canvas,effect,fill,tint);
                }
            } catch { image.Dispose(); throw; }
            if(tiles.Count==16) { tiles[0].Image.Dispose(); tiles.RemoveAt(0); }
            tiles.Add(new Tile{Effect=effect,Fill=fill.ToArgb(),Tint=tint.ToArgb(),Image=image});
            return image;
        }

        static readonly Bitmap Grain=MakeGrain();
        static Bitmap MakeGrain()
        {
            // Repeat a small, deterministic leather texture instead of drawing thousands of strokes.
            var image=new Bitmap(64,64,PixelFormat.Format32bppPArgb);
            var grain=new Random(7);
            using(var canvas=Graphics.FromImage(image))
            using(var dark=new Pen(Color.FromArgb(21,Color.Black)))
            using(var light=new Pen(Color.FromArgb(18,Color.White)))
                for(int j=0;j<250;j++) {
                    int x=grain.Next(64),y=grain.Next(64);
                    canvas.DrawLine(j%2==0?light:dark,x,y,x+1,y+1);
                }
            return image;
        }

        static void Texture(Graphics canvas,int effect,Color fill,Color tint)
        {
            var r=new Rectangle(0,0,360,204);
            Color top=Mix(fill,Color.White,effect==3?.36f:.12f);
            Color bottom=Mix(fill,effect==4?tint:Color.Black,effect==3?.08f:effect==4?.56f:.24f);
            using(var wash=new LinearGradientBrush(r,top,bottom,48f)) canvas.FillRectangle(wash,r);
            if(effect==3) return;
            if(effect==5) {
                using(var grain=new TextureBrush(Grain)) canvas.FillRectangle(grain,r);
                return;
            }
            if(effect==4) {
                using(var orb=new LinearGradientBrush(r,Mix(tint,Color.White,.4f),Color.FromArgb(0,tint),84f)) {
                    canvas.FillEllipse(orb,202,-80,244,220);
                    canvas.FillEllipse(orb,-92,101,274,249);
                }
                using(var mist=new SolidBrush(Color.FromArgb(30,Color.White)))
                    canvas.FillEllipse(mist,114,102,260,240);
                using(var veil=new SolidBrush(Color.FromArgb(68,Mix(fill,Color.Black,.36f))))
                    canvas.FillRectangle(veil,r);
                return;
            }
            // Overlapping curved lenses with bright rims and a darker valley below each crest.
            for(int j=0;j<3;j++) {
                int y=50+j*56;
                using(var wave=new GraphicsPath())
                using(var sheen=new LinearGradientBrush(r,tint,fill,68f))
                using(var edge=new Pen(Color.FromArgb(95,Color.White),1.3f)) {
                    wave.AddBezier(-6,y+47,120,y-136,220,y+139,366,y-62);
                    wave.AddLine(366,220,-6,220);
                    wave.CloseFigure();
                    sheen.InterpolationColors=new ColorBlend {
                        Positions=new[]{0f,.28f,.5f,.77f,1f},
                        Colors=new[]{fill,Mix(tint,Color.White,.25f),Mix(fill,tint,.25f),Mix(fill,Color.Black,.29f),tint}
                    };
                    canvas.FillPath(sheen,wave);
                    canvas.DrawPath(edge,wave);
                }
            }
            using(var gleam=new LinearGradientBrush(r,Color.FromArgb(62,Color.White),Color.Transparent,90))
                canvas.FillEllipse(gleam,-54,-115,500,176);
            using(var shade=new LinearGradientBrush(r,Color.FromArgb(0,fill),Color.FromArgb(116,Mix(fill,Color.Black,.55f)),0f))
                canvas.FillRectangle(shade,r);
        }

        sealed partial class Painter
        {
            Color Accent { get { return Rgb(w.Gradient??0x7958ED); } }
            Color MaterialInk { get { return w.Foreground.HasValue?Rgb(w.Foreground.Value):Paper().GetBrightness()>.64f?Ink:Color.White; } }

            Brush MaterialBrush(float opacity)
            {
                var tile=SurfaceTile(w.Effect,Paper(),Accent);
                using(var attrs=new ImageAttributes()) {
                    attrs.SetWrapMode(WrapMode.TileFlipXY);
                    attrs.SetColorMatrix(new ColorMatrix{Matrix33=opacity});
                    var brush=new TextureBrush(tile,new Rectangle(0,0,tile.Width,tile.Height),attrs);
                    brush.ScaleTransform(W/tile.Width,H/tile.Height);
                    return brush;
                }
            }

            void Stitching()
            {
                float opacity=(w.Opacity??100)/100f;
                if(opacity>0 && shortSide>=40) {
                    float d=shortSide*.036f;
                    using(var seam=ClockFace.Rounded(new RectangleF(d,d,W-d*2,H-d*2),
                        Math.Max(0,(w.Radius??AutoRadius(w))*unit-d)))
                    using(var pen=new Pen(Color.FromArgb((int)(155*opacity),Accent),Math.Max(1,shortSide*.006f))) {
                        pen.DashPattern=new[]{3f,2.5f};
                        g.DrawPath(pen,seam);
                    }
                }
            }

            void Pane(float x,float y,float width,float height,float radius)
            {
                var r=new RectangleF(x*W,y*H,width*W,height*H);
                float s=shortSide;
                if(w.Effect==3) {
                    for(int i=6;i>0;i--) {
                        float d=s*i*.006f;
                        Box(g,Color.FromArgb(32,Color.White),r.X-d,r.Y-d,r.Width,r.Height,radius);
                        Box(g,Color.FromArgb(18,24,37,74),r.X+d,r.Y+d,r.Width,r.Height,radius);
                    }
                    Box(g,Paper(),r.X,r.Y,r.Width,r.Height,radius);
                    return;
                }
                bool leather=w.Effect==5;
                var hue=leather?Color.Black:Paper();
                using(var shape=ClockFace.Rounded(r,radius))
                using(var sheen=new LinearGradientBrush(r,leather?Hex("393533"):Color.FromArgb(42,Color.White),
                    Color.FromArgb(leather?211:106,hue),74f))
                using(var pen=new Pen(Color.FromArgb(leather?166:125,leather?Accent:Color.White),Math.Max(1,s*.006f))) {
                    g.FillPath(sheen,shape);
                    g.DrawPath(pen,shape);
                }
            }

            bool MaterialFace()
            {
                switch(w.Kind) {
                    case "clock": PanelClock(); return true;
                    case "week": Planner(); return true;
                    case "cpu": case "memory": case "year": case "day": Instrument(); return true;
                    default: return false;
                }
            }

            void PanelClock()
            {
                var ink=MaterialInk;
                bool flip=w.Effect==5;
                Label(now.ToString("dddd",English),.09f,.05f,.44f,.18f,ink,true,true);
                Label(now.ToString("dd MMM",English),.61f,.05f,.28f,.18f,ink,false);
                for(int i=0;i<2;i++) {
                    float x=i==0?.084f:.543f;
                    Pane(x,.26f,.373f,.51f,shortSide*(flip?.04f:.11f));
                    Label(now.ToString(i==0?"HH":"mm",English),x+.036f,.26f,.301f,.48f,ink,factor:.77f);
                    if(flip) Box(g,Color.FromArgb(195,Color.Black),x*W,H*.51f,.373f*W,H*.013f,0);
                }
                Disc(Accent,W*.5f,H*.44f,shortSide*.041f);
                Disc(Accent,W*.5f,H*.57f,shortSide*.041f);
                for(int j=0;j<60;j++) {
                    float d=shortSide*(j%5==0?.016f:.010f);
                    Disc(j<=now.Second?Accent:Color.FromArgb(67,ink),W*(.1f+j*.8f/59),H*.885f,Math.Min(W*.01f,d));
                }
            }

            void Planner()
            {
                int day=((int)now.DayOfWeek+6)%7;
                var ink=MaterialInk;
                Label(now.ToString("MMMM",English),.075f,.07f,.55f,.245f,ink,true,true,factor:.78f);
                Label(now.ToString("yyyy",English),.69f,.108f,.23f,.18f,ink,false);
                Pane(.067f,.36f,.866f,.5f,shortSide*.10f);
                for(int i=0;i<7;i++) {
                    float x=.08f+.12f*i;
                    bool active=day==i;
                    Color highlight=Accent.GetBrightness()<.56f?Color.White:Ink;
                    if(active) Box(g,Accent,(x+.003f)*W,.396f*H,.114f*W,.425f*H,shortSide*.075f);
                    var color=active?highlight:ink;
                    Label("MTWTFSS"[i].ToString(),x,.418f,.12f,.14f,color,false,fixedColor:active);
                    Label(now.AddDays(i-day).Day.ToString(),x+.014f,.545f,.092f,.24f,color,fixedColor:active);
                }
            }

            void Instrument()
            {
                string title,detail,value;
                float progress;
                if(w.Kind=="day" || w.Kind=="year") {
                    bool day=w.Kind=="day";
                    title=day?"DAY PROGRESS":"YEAR PROGRESS";
                    detail=day?now.ToString("dddd, d MMM",English):now.ToString("MMMM yyyy",English);
                    progress=day?(float)now.TimeOfDay.TotalDays:(now.DayOfYear-1)/(DateTime.IsLeapYear(now.Year)?366f:365f);
                    value=(int)(progress*100)+"%";
                } else {
                    bool cpu=w.Kind=="cpu";
                    title=cpu?"PROCESSOR":"MEMORY";
                    detail=Engine.Expand(cpu?"Up {uptime}":"{ramUsed} / {ramTotal}",now);
                    value=Engine.Expand(cpu?"{cpu}":"{ram}",now);
                    int percent;
                    progress=int.TryParse(value.TrimEnd('%'),out percent)?Math.Min(100,Math.Max(0,percent))/100f:-1;
                }
                var ink=MaterialInk;
                if(w.Effect==5) {
                    Needle(title,value,progress);
                    return;
                }
                float d=Math.Min(W*(tall?.66f:.36f),H*(tall?.37f:.64f));
                float cx=W*(tall?.5f:.278f),cy=H*(tall?.275f:.5f);
                Pane((cx-d*.56f)/W,(cy-d*.56f)/H,d*1.12f/W,d*1.12f/H,d*.56f);
                Ring(cx,cy,d*.81f,Math.Max(0,progress),Accent);
                Label(value,(cx-d*.34f)/W,(cy-d*.17f)/H,d*.68f/W,d*.34f/H,ink);
                float x=tall?.08f:.524f,y=tall?.51f:.214f,width=tall?.84f:.406f;
                Label(title,x,y,width,.158f,ink,true,!tall);
                Label(detail,x,y+.175f,width,.158f,ink,false,!tall);
                for(int i=0;i<18;i++)
                    Box(g,i<18*progress?Accent:Color.FromArgb(64,ink),W*(x+i*width/18),H*(y+(tall?.333f:.402f)),
                        W*width*.031f,H*(tall?.072f:.105f),shortSide*.009f);
            }

            void Needle(string title,string value,float progress)
            {
                float s=shortSide;
                var r=new RectangleF(.09f*W,.113f*H,.82f*W,.56f*H);
                using(var panel=ClockFace.Rounded(r,.06f*s))
                using(var enamel=new LinearGradientBrush(r,Hex("FFFAE3"),Mix(Accent,Color.White,.55f),92f))
                using(var trim=new Pen(Hex("251F19"),s*.033f)) {
                    g.DrawPath(trim,panel);
                    g.FillPath(enamel,panel);
                }
                float x=W*.5f,y=H*.593f;
                for(int i=0;i<=20;i++) {
                    double a=(i-10)*Math.PI/32;
                    float dx=(float)Math.Sin(a)*W*.382f,dy=-(float)Math.Cos(a)*H*.391f;
                    float k=i%5==0?.77f:.88f;
                    using(var tick=new Pen(i>=16?Hex("AF3C25"):Ink,s*(i%5==0?.016f:.007f)))
                        g.DrawLine(tick,x+dx*k,y+dy*k,x+dx,y+dy);
                }
                if(progress>=0) {
                    double angle=(progress-.5f)*Math.PI*20/32;
                    using(var needle=new Pen(Hex("D04226"),s*.016f))
                        g.DrawLine(needle,x,y,x+(float)Math.Sin(angle)*W*.35f,y-(float)Math.Cos(angle)*H*.37f);
                }
                Disc(Ink,x,y,s*.09f);
                Disc(Accent,x,y,s*.045f);
                Label(title=="PROCESSOR"?"CPU USAGE":title,.103f,.71f,.44f,.169f,MaterialInk,true,true);
                Label(progress<0?"Sampling":value,.608f,.69f,.29f,.221f,MaterialInk);
            }
        }
    }
}
