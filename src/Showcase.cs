using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace WinWid
{
    internal static partial class Faces
    {
        // Music text keeps a fixed readable type size. Pause at either end so
        // listeners can read the first and last words without waiting a full lap.
        internal static float Travel(float overflow,long elapsed,float pixelsPerSecond)
        {
            if(overflow<=0) return 0;
            float seconds=overflow/pixelsPerSecond;
            float t=(Math.Max(0,elapsed)/1000f)%(2*seconds+3);
            if(t<1.5f) return 0;
            if(t<seconds+1.5f) return (t-1.5f)*pixelsPerSecond;
            return Math.Min(overflow,Math.Max(0,(2*seconds+3-t)*pixelsPerSecond));
        }

        sealed partial class Painter
        {
            void Track(string text,float x,float y,float width,float height,Color color,bool bold,bool left)
            {
                if(string.IsNullOrWhiteSpace(text)) return;
                float size=Math.Min(Math.Min(H*height*.67f,W*(bold?.078f:.06f)),shortSide*(bold?.116f:.09f));
                size=Math.Max(1,Math.Min(H*height*.77f,size*(w.Scale==0?1:w.Scale/100f)));
                var rect=new RectangleF(x*W,y*H,width*W,height*H);
                using(var type=new Font(Ui.Typeface,size,w.Style==0?(bold?FontStyle.Bold:FontStyle.Regular):(FontStyle)(w.Style-1),GraphicsUnit.Pixel))
                using(var format=new StringFormat(StringFormat.GenericTypographic) {
                    LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.NoClip })
                using(var brush=new SolidBrush(w.Foreground.HasValue?Rgb(w.Foreground.Value):color)) {
                    float length=g.MeasureString(text,type,PointF.Empty,format).Width+2;
                    float overflow=Math.Max(0,length-rect.Width);
                    if(overflow>0) w.Marquee=true;
                    var state=g.Save();
                    g.SetClip(rect,CombineMode.Intersect);
                    float offset=Travel(overflow,Widget.GetTickCount64()-Playback.ScrollStart,Math.Max(12,1.45f*size));
                    float origin=rect.X+(left || overflow>0?0:(rect.Width-length)/2)-offset;
                    g.DrawString(text,type,brush,new RectangleF(origin,rect.Y,length+size,rect.Height),format);
                    g.Restore(state);
                }
            }

            void CoverPlayer()
            {
                var song=Playback.Info;
                bool idle=song[0]=="idle";
                if(Playback.Artwork!=null && !idle) {
                    var art=Playback.Artwork;
                    float ratio=Math.Max(W/art.Width,H/art.Height);
                    g.DrawImage(art,(W-art.Width*ratio)/2,(H-art.Height*ratio)/2,art.Width*ratio,art.Height*ratio);
                } else {
                    float d=shortSide*.78f;
                    Disc(Color.FromArgb(60,Hex("89D5EB")),W*.28f,H*.16f,d);
                    Disc(Color.FromArgb(84,Hex("F88166")),W*.58f,H*.31f,d*.72f);
                    Disc(Color.FromArgb(65,Hex("DDAFF7")),W*.73f,H*.13f,d*.48f);
                }
                using(var shade=new LinearGradientBrush(new RectangleF(0,0,W,H),Color.FromArgb(14,Color.Black),Color.FromArgb(242,Color.Black),90f))
                    g.FillRectangle(shade,0,0,W,H);
                for(int i=0;i<19;i++) {
                    float h=shortSide*(.017f+.08f*(float)Math.Abs(Math.Cos(i*2.78)*Math.Sin(i*.71)));
                    Box(g,Color.White,W*(.71f+i*.011f),H*.129f-h/2,W*.006f,h,W*.004f);
                }
                if(idle) {
                    Label(song[1],.09f,.49f,.82f,.18f,Color.White,true,true);
                    Label(song[2],.09f,.69f,.82f,.128f,Hex("D5D7DE"),false,true);
                    return;
                }
                Track(song[2],.092f,.413f,.82f,.085f,Hex("D5D7DE"),false,true);
                Track(string.IsNullOrWhiteSpace(song[1])?"Unknown track":song[1],.09f,.497f,.82f,.105f,Color.White,true,true);
                int pos,total;
                if(song.Length>=6 && int.TryParse(song[4],out pos) && int.TryParse(song[5],out total) && total>0) {
                    Box(g,Color.FromArgb(86,Color.White),W*.09f,H*.649f,W*.82f,H*.011f,H*.006f);
                    if(pos>0) Box(g,Color.White,W*.09f,H*.649f,W*.82f*pos/total,H*.011f,H*.006f);
                    Label(Widget.Duration(pos),.09f,.673f,.31f,.064f,Color.White,false,true);
                    Label(Widget.Duration(total),.704f,.673f,.25f,.064f,Color.White,false);
                }
            }

            void Pet()
            {
                long minutes=Math.Max(0,Widget.UnixNow-w.FedAt)/60;
                string since=w.FedAt==0?"No meals logged":minutes==0?"Just fed":minutes/60+"h "+minutes%60+"m since last meal";
                Label(since,.092f,.066f,.82f,.092f,Color.White,false,true);
                Label(w.FedAt==0?"Feed me!":minutes<60?"Thank you!":"Meal time?",.088f,.158f,.85f,.15f,Color.White,true,true);
                float cx=W*.5f,cy=H*.532f,d=Math.Min(W*.4f,H*.397f);
                var fur=Hex("211F27");
                for(int i=-1;i<=1;i+=2) {
                    using(var ear=new GraphicsPath())
                    using(var b=new SolidBrush(fur)) {
                        ear.AddBezier(cx+i*.39f*d,cy-.07f*d,cx+i*.6f*d,cy-.62f*d,cx+i*.4f*d,cy-.67f*d,cx+i*.04f*d,cy-.37f*d);
                        g.FillPath(b,ear);
                    }
                    Disc(Color.White,cx+i*.32f*d,cy-.354f*d,d*.17f);
                }
                using(var b=new SolidBrush(fur)) g.FillEllipse(b,cx-d*.45f,cy-d*.406f,d*.90f,d*.792f);
                for(int i=-1;i<=1;i+=2) {
                    Disc(Color.White,cx+i*d*.21f,cy,d*.195f);
                    Disc(fur,cx+i*d*.21f+d*.019f,cy+d*.008f,d*.09f);
                    using(var pen=new Pen(Color.White,Math.Max(1,d*.024f)){StartCap=LineCap.Round,EndCap=LineCap.Round}) {
                        g.DrawLine(pen,cx+i*d*.36f,cy,cx+i*d*.55f,cy-.018f*d);
                        g.DrawLine(pen,cx+i*d*.332f,cy+.084f*d,cx+i*d*.53f,cy+.174f*d);
                    }
                }
                Disc(Hex("FFA5DA"),cx,cy+.109f*d,d*.085f);
                Label(w.Name,.09f,.785f,.443f,.118f,Color.White,true,true);
            }

            void Room()
            {
                string temp=w.Theme==0?w.Count+"°F":((w.Count-32)*5/9.0).ToString("0.#")+"°C";
                Label(temp,.075f,.045f,.70f,.232f,Color.White,false,true);
                Label(w.Name,.084f,.276f,.81f,.08f,Color.White,false,true);
                float cx=W*.5f,cy=H*1.13f,r=H*.62f;
                using(var pen=new Pen(Color.FromArgb(67,Color.White),.147f*shortSide)) {
                    g.DrawEllipse(pen,cx-r,cy-r,2*r,2*r);
                    pen.Width=shortSide*.019f;
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    for(int i=-6;i<=6;i++) {
                        float angle=i*.122f;
                        float a=(float)Math.Sin(angle),b=(float)Math.Cos(angle),delta=.053f*shortSide;
                        g.DrawLine(pen,cx+a*(r-delta),cy-b*(r-delta),cx+a*(r+delta),cy-b*(r+delta));
                    }
                }
                float alpha=(w.Count-70)*.028f*Math.Min(1,W/H);
                float x=cx+r*(float)Math.Sin(alpha),y=cy-r*(float)Math.Cos(alpha);
                float diameter=shortSide*.13f;
                using(var br=new LinearGradientBrush(new RectangleF(x-diameter/2,y-diameter/2,diameter,diameter),Color.White,Hex("AFD4FF"),80))
                    g.FillEllipse(br,x-diameter/2,y-diameter/2,diameter,diameter);
                Label("Temperature target",.12f,.665f,.76f,.077f,Color.White);
                x=.821f*W; y=.156f*H;
                Disc(Color.FromArgb(48,Color.White),x,y,.155f*shortSide);
                Disc(Color.White,x,y,.054f*shortSide);
                using(var p=new Pen(Color.White,.006f*shortSide))
                    for(int i=0;i<10;i++) {
                        float a=(float)Math.Cos(i*.6283)*shortSide,b=(float)Math.Sin(i*.6283)*shortSide;
                        g.DrawLine(p,x+.036f*a,y+.036f*b,x+.05f*a,y+.05f*b);
                    }
            }

            void MemoryLane(Graphics canvas,int index,int n)
            {
                var ink=w.Variant==3?Ink:Color.White;
                bool wide=W>1.55f*H;
                float d=wide?H*.68f:Math.Min(H*.485f,W*.594f);
                int cards=w.Variant==3?2:1;
                for(int i=0;i<cards;i++) {
                    var state=canvas.Save();
                    canvas.TranslateTransform(W*(wide?.26f:.5f)+(cards==1?0:(i==0?-.125f:.125f))*d,H*.478f+(cards==1?0:(i==0?.046f:-.025f))*d);
                    canvas.RotateTransform(cards==1?6:i==0?-12:10);
                    for(int j=7;j>0;j--) {
                        float s=d*(1+j*.018f);
                        Box(canvas,Color.FromArgb(8,Color.Black),-s/2,-s/2+d*.04f,s,s,d*.063f);
                    }
                    Box(canvas,ink,-d/2,-d/2,d,d,.045f*d);
                    var box=new RectangleF(-d*.454f,-d*.454f,d*.908f,d*.908f);
                    using(var clip=ClockFace.Rounded(box,d*.029f)) canvas.SetClip(clip);
                    Slide(canvas,box,index+(cards-1-i));
                    canvas.Restore(state);
                }
                using(var fmt=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
                using(var brush=new SolidBrush(ink))
                using(var header=Ui.Font(Math.Max(3,(int)(shortSide*(wide?.15f:.067f))),true))
                using(var small=Ui.Font(Math.Max(3,(int)(shortSide*(wide?.113f:.052f))))) {
                    if(wide) {
                        fmt.Alignment=StringAlignment.Near;
                        canvas.DrawString(w.Name,header,brush,new RectangleF(.48f*W,.24f*H,.45f*W,.25f*H),fmt);
                        canvas.DrawString(n==0?"Choose photos":(index+1)+"  /  "+n,small,brush,new RectangleF(.48f*W,.52f*H,.44f*W,.19f*H),fmt);
                        return;
                    }
                    canvas.DrawString(w.Name,header,brush,new RectangleF(.08f*W,.033f*H,W*.84f,H*.101f),fmt);
                    canvas.DrawString(n==0?"Choose photos":(index+1)+"  /  "+n,small,brush,new RectangleF(0,H*.81f,W,H*.075f),fmt);
                }
                using(var p=new Pen(Color.FromArgb(76,ink),Math.Max(1,shortSide*.003f)))
                    for(int i=-16;i<=16;i++) {
                        float tx=W*(.5f+i*.025f);
                        p.Color=i==0?ink:Color.FromArgb(72,ink);
                        canvas.DrawLine(p,tx,H*(i==0?.887f:.91f),tx,H*.935f);
                    }
            }
        }
    }
}
