using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace WinWid
{
    internal static partial class Faces
    {
        internal static Color Hex(string s) { return ColorTranslator.FromHtml("#"+s); }
        internal static Color Rgb(int rgb) { return Color.FromArgb(255,Color.FromArgb(rgb)); }
        static readonly Color Ink = Hex("242528"), Coral = Hex("E65032");
        static readonly Color[] Papers = { Hex("F6F2EA"), Hex("FFF09C"), Hex("DAD1FE"),
            Hex("BDE4CE"), Hex("FFB998"), Hex("23252D") };
        internal static readonly string[] Themes = { "Ivory", "Butter", "Lilac", "Mint", "Apricot", "Ink" };
        static readonly ConditionalWeakTable<string,Bitmap> Images = new ConditionalWeakTable<string,Bitmap>();

        internal static void Box(Graphics g, Color color, float x, float y, float w, float h, float radius)
        {
            using (var path = ClockFace.Rounded(new RectangleF(x,y,w,h), radius))
            using (var brush = new SolidBrush(color)) g.FillPath(brush, path);
        }

        internal static int AutoRadius(Widget widget)
        {
            int side=Math.Min(widget.Width,widget.Height);
            if(widget.Kind=="analog") return side/2;
            if(widget.Kind=="note") return 7;
            if(widget.Kind=="html") {
                try { return widget.Template.radius; }
                catch(System.IO.InvalidDataException) { return 0; }
            }
            return Math.Min(24,side/7);
        }

        internal static Rectangle Done(Size size) { return new Rectangle(size.Width-112,14,82,36); }

        internal static Bitmap Render(Widget w, Size size, DateTime now, bool editing)
        {
            var frame = new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            try {
                PaintFrame(frame,w,size,now,editing);
                if(w.Interactive) using(var g=Graphics.FromImage(frame)) Buttons(g,w,size);
            }
            catch { frame.Dispose(); throw; }
            return frame;
        }

        static void PaintFrame(Bitmap frame,Widget w,Size size,DateTime now,bool editing)
        {
            using (var g=Graphics.FromImage(frame))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                new Painter(g,w,size,now).Draw();
                if (editing)
                {
                    using (var wash = new SolidBrush(Color.FromArgb(38,0,0,0))) g.FillRectangle(wash,0,0,size.Width,size.Height);
                    using (var pen = new Pen(Hex("FFA878"),3)) g.DrawRectangle(pen,2,2,size.Width-4,size.Height-4);
                    var done=Done(size);
                    Box(g,Hex("FFB78C"),done.X,done.Y,done.Width,done.Height,12);
                    using (var f=Ui.Font(16,true))
                    using (var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                        g.DrawString("Done",f,Brushes.Black,done,fmt);
                    foreach (int ax in new[]{9,size.Width-21}) foreach (int ay in new[]{9,size.Height-21})
                    {
                        g.FillEllipse(Brushes.Black,ax-1,ay-1,14,14);
                        g.FillEllipse(Brushes.White,ax,ay,12,12);
                    }
                }
            }
        }

        // Layout in the actual frame. Fractions describe regions, never a stretched font or circle.
        sealed partial class Painter
        {
            readonly Graphics g;
            readonly Widget w;
            readonly DateTime now;
            readonly float W,H,unit,shortSide;
            readonly bool tall;
            NativeLayout layout;
            internal Painter(Graphics graphics,Widget item,Size size,DateTime date)
            {
                g=graphics; w=item; now=date;
                W=size.Width; H=size.Height;
                shortSide=Math.Min(W,H);
                unit=Math.Min(W/w.Width,H/w.Height);
                tall=W<1.28f*H;
            }

            Color Paper()
            {
                if (w.Background.HasValue) return Rgb(w.Background.Value);
                switch (w.Kind)
                {
                    case "html": return layout==null?Ink:ColorTranslator.FromHtml(layout.background);
                    case "quote": case "note": case "text": return Papers[w.Theme];
                    case "clock": return Color.FromArgb(218,23,26,33);
                    case "calendar": return Color.White;
                    case "year": return Hex("153F36");
                    case "countdown": return Hex("242146");
                    case "cpu": return Hex("132E44");
                    case "memory": return Hex("24252A");
                    case "battery": return Hex("174238");
                    case "day": return Hex("FFE3C2");
                    case "week": return Hex("FAFCF6");
                    case "world": return Hex("183953");
                    case "analog": return Hex("FFF9EA");
                    case "gallery": return Hex("FFF9EF");
                    case "water": case "media": case "counter": case "pomodoro": case "stopwatch": return Hex("202940");
                    case "photo": return Color.Black;
                    default: return Hex("EFE8DC");
                }
            }

            Brush BackgroundBrush(bool opaque=false)
            {
                Color fill=Paper();
                int alpha=opaque?255:w.Opacity.HasValue?(w.Opacity.Value*255+50)/100:fill.A;
                if(w.Effect>=Widget.FirstMaterial) return MaterialBrush(opaque?1f:(w.Opacity??100)/100f);
                if(w.Effect==0) return new SolidBrush(Color.FromArgb(alpha,fill));
                if(w.Effect==1)
                    return new LinearGradientBrush(new RectangleF(0,0,W,H),Color.FromArgb(alpha,fill),
                        Color.FromArgb(alpha,Rgb(w.Gradient??0x7958ED)),40f);
                // Translucent tint and a soft highlight without sampling the desktop.
                var highlight=Color.FromArgb(alpha,(fill.R+255)/2,(fill.G+255)/2,(fill.B+255)/2);
                return new LinearGradientBrush(new RectangleF(0,0,W,H),highlight,Color.FromArgb(alpha,fill),72f);
            }

            internal void Draw()
            {
                if (w.Kind=="folder") { FileFolder(); return; }
                if (w.Kind=="html") {
                    try { layout=w.Template; } catch(System.IO.InvalidDataException) { layout=null; }
                }
                float radius=(w.Radius??AutoRadius(w))*unit;
                float edge=Math.Min(shortSide/5,w.Border*unit);
                float pad=edge/2;
                var rect=new RectangleF(pad,pad,W-2*pad,H-2*pad);
                using(var path=ClockFace.Rounded(rect,Math.Max(0,radius-edge/2)))
                {
                    var state=g.Save();
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    if(w.Kind=="gallery") {
                        Slideshow(path);
                    } else if((w.Kind=="photo" || w.Kind=="gif") && !string.IsNullOrEmpty(w.Content)) {
                        Photo(path);
                    } else {
                        using(var brush=BackgroundBrush()) g.FillPath(brush,path);
                        if(w.Effect==5) Stitching();
                        g.SetClip(path);
                        if(w.Effect<Widget.FirstMaterial || !MaterialFace()) switch(w.Kind)
                        {
                            case "controls": case "charge": QuickPanel.Paint(g,w,new Size((int)W,(int)H)); break;
                            case "dial": Dial(); break;
                            case "pet": case "room": case "media": case "counter": case "water": case "stopwatch": case "pomodoro": case "note": InteractiveFace(); break;
                            case "clock": Clock(); break;
                            case "analog": Analog(); break;
                            case "calendar": Calendar(); break;
                            case "countdown": Countdown(); break;
                            case "year": Year(); break;
                            case "week": Week(); break;
                            case "world": World(); break;
                            case "day": Day(); break;
                            case "cpu": case "memory": case "battery": Meter(); break;
                            case "gif": case "photo": PhotoPlaceholder(); break;
                            case "quote": Poster(); break;
                            case "html": Markup(); break;
                            case "text": Text(); break;
                            default: Label("Template paused",.06f,.28f,.88f,.44f,Ink); break;
                        }
                    }
                    g.Restore(state);
                    if(edge>0) {
                        g.PixelOffsetMode=PixelOffsetMode.Half;
                        using(var pen=new Pen(Rgb(w.BorderColor),edge)) g.DrawPath(pen,path);
                        g.PixelOffsetMode=PixelOffsetMode.Default;
                    }
                }
            }

            // Fit text inside its own box, keeping short live values intact.
            void Label(string value,float x,float y,float width,float height,Color color,
                bool strong=true,bool left=false,bool wrap=false,float factor=.62f,bool fixedColor=false)
            {
                if (string.IsNullOrEmpty(value)) return;
                RectangleF r=new RectangleF(x*W,y*H,width*W,height*H);
                var style=w.Style==0 ? (strong?FontStyle.Bold:FontStyle.Regular) : (FontStyle)(w.Style-1);
                float size=Math.Max(1,r.Height*factor*(w.Scale==0 ? 1 : w.Scale/100f));
                if (!fixedColor && w.Foreground.HasValue) color=Rgb(w.Foreground.Value);
                using (var format=new StringFormat(StringFormat.GenericTypographic) {
                    Alignment=left || (w.Kind=="text" && w.Variant==1) ? StringAlignment.Near :
                        w.Kind=="text" && w.Variant==2 ? StringAlignment.Far : StringAlignment.Center,
                    LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,
                    FormatFlags=wrap ? 0 : StringFormatFlags.NoWrap })
                using (var brush=new SolidBrush(color))
                {
                    for (int pass=0;pass<6;pass++) {
                        using(var font=new Font(w.Kind=="text"?Widget.Fonts[w.Family]:Ui.Typeface,size,style,GraphicsUnit.Pixel)) {
                            SizeF measured=g.MeasureString(value,font,new SizeF(wrap?r.Width:100000,100000),format);
                            float fit=Math.Min(r.Width/Math.Max(1,measured.Width),r.Height/Math.Max(1,measured.Height));
                            if(wrap && pass==0) {
                                foreach(string word in value.Split(' ','\t','\n','\r')) {
                                    if(word.Length==0 || word.Length>30) continue;
                                    float widthNeeded=g.MeasureString(word,font,PointF.Empty,format).Width;
                                    fit=Math.Min(fit,r.Width/Math.Max(1,widthNeeded));
                                }
                                if(fit<.995f && measured.Height<=r.Height) { size=Math.Max(1,size*fit*.96f); continue; }
                            }
                            if(fit>=.995f || size<=1 || pass==5) {
                                if(w.Kind=="text" && w.Opacity==0) {
                                    var shadow=r;
                                    shadow.Offset(0,Math.Max(1,size*.045f));
                                    using(var shade=new SolidBrush(Color.FromArgb(115,color.GetBrightness()>.5f?Color.Black:Color.White)))
                                        g.DrawString(value,font,shade,shadow,format);
                                }
                                g.DrawString(value,font,brush,r,format);
                                return;
                            }
                            size=Math.Max(1,size*(wrap ? Math.Min(.92f,(float)Math.Sqrt(fit)) : fit)*.98f);
                        }
                    }
                }
            }

            void Text()
            {
                Color ink=w.Theme==5 ? Color.White : Ink;
                string value=w.Expand(now);
                if(w.GlassInk) { GlassLettering(value); return; }
                bool wrap=value.Length>24 || value.IndexOf('\n')>=0;
                Label(value,.05f,.06f,.90f,.88f,ink,false,false,wrap,
                    value.Length<9 ? .54f : value.Length<26 ? .29f : .20f);
            }

            void Markup()
            {
                if(layout==null) { Label("Check your template",.05f,.35f,.90f,.30f,Color.White); return; }
                float total=0;
                foreach(var row in layout.lines) total+=row.size+9;
                float y=.08f;
                foreach(var row in layout.lines) {
                    float h=.84f*(row.size+9)/total;
                    Label(Engine.Expand(row.text,now),.055f,y,.89f,h,ColorTranslator.FromHtml(row.color),
                        row.bold,false,false,.75f*row.size/(row.size+9));
                    y+=h;
                }
            }

            void PhotoPlaceholder()
            {
                if(w.Kind=="gif") {
                    using(var wash=new LinearGradientBrush(new RectangleF(0,0,W,H),Hex("292353"),Hex("7758E9"),45f))
                        g.FillRectangle(wash,0,0,W,H);
                    float d=shortSide*.34f;
                    Disc(Color.FromArgb(44,Color.White),W/2,H*.37f,d);
                    using(var pen=new Pen(Color.White,d*.055f){StartCap=LineCap.Round,EndCap=LineCap.Round}) {
                        g.DrawLine(pen,W/2-d*.18f,H*.37f,W/2+d*.18f,H*.37f);
                        g.DrawLine(pen,W/2,H*.37f-d*.18f,W/2,H*.37f+d*.18f);
                    }
                    Label("Choose a GIF",.08f,.60f,.84f,.21f,Color.White);
                    return;
                }
                g.FillRectangle(Brushes.PeachPuff,0,0,W,H);
                g.FillEllipse(Brushes.Coral,.63f*W,.14f*H,shortSide*.28f,shortSide*.28f);
                Mountains(Hex("63918A"),Hex("205651"),0);
                Label("Choose a photo",.10f,.73f,.8f,.22f,Color.White);
            }

            void Slideshow(GraphicsPath path)
            {
                int n=w.Slides.Length;
                int index=n==0?0:(int)(w.SlideIndex(now)%n);
                using(var buffer=new Bitmap((int)W,(int)H,PixelFormat.Format32bppPArgb))
                using(var canvas=Graphics.FromImage(buffer))
                using(var paper=BackgroundBrush(true))
                using(var fade=new ImageAttributes()) {
                    canvas.SmoothingMode=SmoothingMode.AntiAlias;
                    canvas.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    canvas.PixelOffsetMode=PixelOffsetMode.Half;
                    canvas.FillRectangle(paper,0,0,W,H);
                    if(w.Variant>=3) MemoryLane(canvas,index,n);
                    else if(w.Variant==2) {
                        float gap=shortSide*.022f,half=(W-gap)/2;
                        Slide(canvas,new RectangleF(0,0,half,H),index);
                        Slide(canvas,new RectangleF(half+gap,0,half,H),index+1);
                    } else if(w.Variant==1) {
                        float m=shortSide*.052f;
                        Slide(canvas,new RectangleF(m,m,W-2*m,H-m-H*.152f),index);
                    } else Slide(canvas,new RectangleF(0,0,W,H),index);
                    if(w.Variant<2) {
                        int count=n==0?4:n;
                        float d=shortSide*.024f;
                        if(w.Variant==0) Box(canvas,Color.FromArgb(110,Ink),(W-(count*2+2)*d)/2,H*.92f-d*1.5f,(count*2+2)*d,3*d,1.5f*d);
                        for(int i=0;i<count;i++) {
                            var color=w.Variant==0?Color.White:Ink;
                            Box(canvas,Color.FromArgb(i==index?255:93,color),W/2+(i*2-count+.5f)*d,H*.92f-d*.5f,d,d,d*.5f);
                        }
                    }
                    canvas.Flush();
                    fade.SetColorMatrix(new ColorMatrix {Matrix33=(w.Opacity??100)/100f});
                    using(var texture=new TextureBrush(buffer,new Rectangle(0,0,buffer.Width,buffer.Height),fade)) g.FillPath(texture,path);
                }
            }

            // A workspace can contain hundreds of slides. Bound decoded image memory
            // independently of the number of encoded pictures in the workspace.
            static readonly System.Collections.Generic.Queue<string> recent=new System.Collections.Generic.Queue<string>();
            static readonly System.Collections.Generic.Dictionary<string,Bitmap> decoded=new System.Collections.Generic.Dictionary<string,Bitmap>();
            static Bitmap SlideImage(string data)
            {
                Bitmap bitmap;
                if(decoded.TryGetValue(data,out bitmap)) return bitmap;
                bitmap=Engine.Decode(data);
                if(recent.Count==12) {
                    var old=recent.Dequeue();
                    decoded[old].Dispose();
                    decoded.Remove(old);
                }
                recent.Enqueue(data);
                decoded.Add(data,bitmap);
                return bitmap;
            }

            void Slide(Graphics canvas,RectangleF rect,int index)
            {
                var state=canvas.Save();
                canvas.SetClip(rect,CombineMode.Intersect);
                if(w.Slides.Length==0) {
                    // Illustrate each empty gallery with an original landscape.
                    canvas.TranslateTransform(rect.X,rect.Y);
                    float a=rect.Width,b=rect.Height,d=Math.Min(a,b)*.34f;
                    bool dusk=(index+w.Variant)%2==1;
                    using(var sky=new LinearGradientBrush(new RectangleF(0,0,a,b),Hex(dusk?"71558E":"60B7D0"),Hex(dusk?"FFB790":"FFE0AC"),90f))
                        canvas.FillRectangle(sky,0,0,a,b);
                    canvas.FillEllipse(Brushes.LemonChiffon,.68f*a-d/2,.36f*b-d/2,d,d);
                    using(var ridge=new SolidBrush(Hex(dusk?"734572":"297F87")))
                        canvas.FillPolygon(ridge,new[]{new PointF(0,.75f*b),new PointF(.32f*a,.32f*b),new PointF(.62f*a,.73f*b),new PointF(a,.44f*b),new PointF(a,b),new PointF(0,b)});
                    using(var lake=new SolidBrush(Hex(dusk?"412B59":"124556")))
                        canvas.FillPolygon(lake,new[]{new PointF(0,.55f*b),new PointF(.48f*a,.8f*b),new PointF(a,.59f*b),new PointF(a,b),new PointF(0,b)});
                } else {
                    var image=SlideImage(w.Slides[index%w.Slides.Length]);
                    float sx=rect.Width/image.Width,sy=rect.Height/image.Height;
                    float scale=w.Theme==1?Math.Min(sx,sy):Math.Max(sx,sy);
                    float width=image.Width*scale,height=image.Height*scale;
                    float x=rect.X+(rect.Width-width)/2,y=rect.Y+(rect.Height-height)/2;
                    using(var attr=new ImageAttributes()) {
                        attr.SetWrapMode(WrapMode.TileFlipXY);
                        canvas.DrawImage(image,new[]{new PointF(x,y),new PointF(x+width,y),new PointF(x,y+height)},
                            new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel,attr);
                    }
                }
                canvas.Restore(state);
            }

            void Photo(GraphicsPath path)
            {
                var image=w.Animated?w.AnimationClip.CoverFrame(w.AnimationIndex,(int)W,(int)H):Images.GetValue(w.Content,Engine.Decode);
                float x=W/image.Width,y=H/image.Height,scale=w.Theme==1 ? Math.Min(x,y) : Math.Max(x,y);
                float width=image.Width*scale,height=image.Height*scale;
                if(w.Animated && w.Theme==0 && !w.Background.HasValue && (w.Opacity??100)==100) {
                    // A transformed TextureBrush resamples the whole image through
                    // GDI+'s path rasterizer. Blit once, then cut only the corners.
                    if(Math.Abs(width-image.Width)<.01f && Math.Abs(height-image.Height)<.01f)
                        g.DrawImageUnscaled(image,(int)Math.Floor((W-width)/2),(int)Math.Floor((H-height)/2));
                    else {
                        g.InterpolationMode=InterpolationMode.Bilinear;
                        g.DrawImage(image,(W-width)/2,(H-height)/2,width,height);
                    }
                    using(var outside=new GraphicsPath()) {
                        outside.AddRectangle(new RectangleF(-1,-1,W+2,H+2));
                        outside.AddPath(path,false);
                        g.CompositingMode=CompositingMode.SourceCopy;
                        g.FillPath(Brushes.Transparent,outside);
                        g.CompositingMode=CompositingMode.SourceOver;
                    }
                    return;
                }
                // Sample mirrored edge pixels, then antialias the silhouette once. A black
                // backing path plus a hard clip leaves a dark fringe at rounded corners.
                using(var buffer=new Bitmap((int)W,(int)H,PixelFormat.Format32bppPArgb))
                using(var attrs=new ImageAttributes())
                {
                    using(var target=Graphics.FromImage(buffer)) {
                        if(w.Theme==1 || w.Background.HasValue) {
                            using(var paper=BackgroundBrush(true)) target.FillRectangle(paper,0,0,W,H);
                        }
                        target.PixelOffsetMode=PixelOffsetMode.Half;
                        target.InterpolationMode=w.Animated?InterpolationMode.Bilinear:InterpolationMode.HighQualityBicubic;
                        attrs.SetWrapMode(WrapMode.TileFlipXY);
                        float left=(W-width)/2,top=(H-height)/2;
                        target.DrawImage(image,new[]{new PointF(left,top),new PointF(left+width,top),new PointF(left,top+height)},
                            new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel,attrs);
                    }
                    using(var fade=new ImageAttributes()) {
                        fade.SetColorMatrix(new ColorMatrix { Matrix33=(w.Opacity??100)/100f });
                        using(var texture=new TextureBrush(buffer,new Rectangle(0,0,buffer.Width,buffer.Height),fade))
                            g.FillPath(texture,path);
                    }
                }
            }
        }
    }
}
