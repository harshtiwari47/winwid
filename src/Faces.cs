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

        internal static Rectangle Done(Size size) { return new Rectangle(size.Width-112,14,82,36); }

        internal static Bitmap Render(Widget w, Size size, DateTime now, bool editing)
        {
            var frame = new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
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
            return frame;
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
                    case "note": case "text": return Papers[w.Theme];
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
                    case "photo": return Color.Black;
                    default: return Hex("EFE8DC");
                }
            }

            internal void Draw()
            {
                if (w.Kind=="html") {
                    try { layout=w.Template; } catch(System.IO.InvalidDataException) { layout=null; }
                }
                float radius=w.Radius.HasValue ? w.Radius.Value*unit :
                    layout!=null ? layout.radius*unit : w.Kind=="note" ? 7*unit :
                    w.Kind=="analog" ? shortSide/2 : Math.Min(24*unit,shortSide/7);
                float edge=Math.Min(shortSide/5,w.Border*unit);
                float pad=1+edge/2;
                var rect=new RectangleF(pad,pad,W-2*pad,H-2*pad);
                using(var path=ClockFace.Rounded(rect,Math.Max(0,radius-edge/2)))
                {
                    using(var brush=new SolidBrush(Paper())) g.FillPath(brush,path);
                    var state=g.Save();
                    g.SetClip(path);
                    switch(w.Kind)
                    {
                        case "clock": Clock(); break;
                        case "analog": Analog(); break;
                        case "calendar": Calendar(); break;
                        case "countdown": Countdown(); break;
                        case "year": Year(); break;
                        case "week": Week(); break;
                        case "world": World(); break;
                        case "day": Day(); break;
                        case "cpu": case "memory": case "battery": Meter(); break;
                        case "photo": Photo(); break;
                        case "html": Markup(); break;
                        case "text": case "note": Text(); break;
                        default: Label("Template paused",.06f,.28f,.88f,.44f,Ink); break;
                    }
                    g.Restore(state);
                    if(edge>0) using(var pen=new Pen(Rgb(w.BorderColor),edge)) g.DrawPath(pen,path);
                }
            }

            // Fit the font to the current text box, including substituted values and selected family.
            void Label(string value,float x,float y,float width,float height,Color color,
                string face="Segoe UI Semibold",bool left=false,bool wrap=false,float factor=.62f,bool fixedColor=false)
            {
                if (string.IsNullOrEmpty(value)) return;
                RectangleF r=new RectangleF(x*W,y*H,width*W,height*H);
                if (w.Family>0) face=Widget.Families[w.Family];
                var style=w.Style==0 ? FontStyle.Regular : (FontStyle)(w.Style-1);
                if (w.Style>0 && (face=="Segoe UI Semibold" || face=="Segoe UI Semilight")) face="Segoe UI";
                float size=Math.Max(1,r.Height*factor*(w.Scale==0 ? 1 : w.Scale/100f));
                if (!fixedColor && w.Foreground.HasValue) color=Rgb(w.Foreground.Value);
                using (var format=new StringFormat(StringFormat.GenericTypographic) {
                    Alignment=left ? StringAlignment.Near : StringAlignment.Center,
                    LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,
                    FormatFlags=wrap ? 0 : StringFormatFlags.NoWrap })
                using (var brush=new SolidBrush(color))
                {
                    for (int pass=0;pass<6;pass++) {
                        using(var font=new Font(face,size,style,GraphicsUnit.Pixel)) {
                            SizeF measured=g.MeasureString(value,font,new SizeF(wrap?r.Width:100000,100000),format);
                            float fit=Math.Min(r.Width/Math.Max(1,measured.Width),r.Height/Math.Max(1,measured.Height));
                            if(fit>=.995f || size<=1 || pass==5) {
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
                if (w.Kind=="note") {
                    Label(w.Name,.07f,.055f,.86f,.20f,ink,"Segoe UI Semibold",true);
                    using (var pen=new Pen(Color.FromArgb(60,ink))) g.DrawLine(pen,.07f*W,.28f*H,.93f*W,.28f*H);
                    Label(w.Content,.07f,.30f,.86f,.63f,ink,"Segoe Print",true,true,.19f);
                } else {
                    string value=w.Expand(now);
                    Label(value,.07f,.085f,.86f,.83f,ink,"Georgia",false,true,
                        value.Length<9 ? .54f : value.Length<26 ? .29f : .20f);
                }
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
                        row.bold?"Segoe UI Semibold":"Segoe UI",false,false,.75f*row.size/(row.size+9));
                    y+=h;
                }
            }

            void Photo()
            {
                if(string.IsNullOrEmpty(w.Content)) {
                    g.FillRectangle(Brushes.PeachPuff,0,0,W,H);
                    g.FillEllipse(Brushes.Coral,.63f*W,.14f*H,shortSide*.28f,shortSide*.28f);
                    Mountains(Hex("63918A"),Hex("205651"),0);
                    Label("Choose a photo",.10f,.73f,.8f,.22f,Color.White);
                    return;
                }
                var image=Images.GetValue(w.Content,Engine.Decode);
                float x=W/image.Width,y=H/image.Height,scale=w.Theme==1 ? Math.Min(x,y) : Math.Max(x,y);
                float width=image.Width*scale,height=image.Height*scale;
                g.DrawImage(image,(W-width)/2,(H-height)/2,width,height);
            }
        }
    }
}
