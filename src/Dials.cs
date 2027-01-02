using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace WinWid
{
    internal static partial class Faces
    {
        sealed partial class Painter
        {
            static readonly byte[,] dots={
                {14,17,19,21,25,17,14},{4,12,20,4,4,4,31},{14,17,1,2,4,8,31},
                {30,1,1,14,1,1,30},{2,6,10,18,31,2,2},{31,16,16,30,1,1,30},
                {14,16,16,30,17,17,14},{31,1,2,4,8,8,8},{14,17,17,14,17,17,14},{14,17,17,15,1,1,14}
            };
            void FocusClock(long seconds,float progress,bool rest)
            {
                int current=w.RoundAt(w.Elapsed)+1,total=Math.Max(1,w.Rounds);
                string phase=rest?(current==total && !w.Classic?"Long break":"Short break"):"Focus";
                string digits=(seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
                if(w.CompactFocus) {
                    Label(phase+"   /   "+current+" of "+total,.07f,.05f,.86f,.17f,rest?Hex("95EACD"):Hex("A1D6FF"));
                    Label(digits,.08f,.20f,.84f,.36f,Color.White,factor:.77f);
                    Box(g,Hex("414249"),W*.11f,H*.585f,W*.78f,H*.034f,H*.017f);
                    if(progress>0) Box(g,w.Variant==3?Hex("75C7FF"):Hex("FF5036"),W*.11f,H*.585f,W*.78f*progress,H*.034f,H*.017f);
                    return;
                }
                if(w.Variant==3) {
                    using(var gradient=new LinearGradientBrush(new RectangleF(0,0,W,H),Color.Blue,Color.LightBlue,62f))
                    using(var outline=ClockFace.Rounded(new RectangleF(0,0,W,H),(w.Radius??AutoRadius(w))*unit)) {
                        gradient.InterpolationColors=new ColorBlend {Positions=new[]{0f,.35f,.54f,.79f,1f},Colors=new[]{Hex("6BC4FF"),Hex("1072C4"),Hex("FFF09A"),Hex("017AD6"),Hex("082CF4")}};
                        using(var edge=new Pen(gradient,shortSide*.047f)) g.DrawPath(edge,outline);
                    }
                    Disc(rest?Hex("95EACD"):Hex("75C7FF"),W*.094f,H*.104f,shortSide*.031f);
                    Label(phase+"   /   "+(w.Running?"Running":w.Elapsed==0?"Ready":"Paused"),.137f,.056f,.76f,.095f,Color.White,true,true);
                    Label(w.Name,.08f,.153f,.84f,.079f,Hex("BBBFCC"),false,true);
                    Box(g,Hex("09090B"),.067f*W,.265f*H,.866f*W,.348f*H,shortSide*.038f);
                    float pitch=Math.Min(H*.039f,W*.032f);
                    for(int i=0;i<5;i++) {
                        float x=W*.5f;
                        if(i==2) {
                            Disc(Color.White,x,H*.44f-pitch,pitch*.79f);
                            Disc(Color.White,x,H*.44f+pitch,pitch*.79f);
                            continue;
                        }
                        x=W*(i==0?.172f:i==1?.361f:i==3?.639f:.828f);
                        Box(g,Hex("2C2D31"),x-W*.086f,H*.283f,W*.172f,H*.311f,shortSide*.026f);
                        for(int row=0;row<7;row++) for(int col=0;col<5;col++) {
                            bool on=(dots[digits[i]-'0',row]&(16>>col))!=0;
                            Disc(on?Color.White:Hex("212227"),x+(col-2)*pitch,H*.438f+(row-3)*pitch,pitch*.765f);
                        }
                    }
                    Label("Session "+current+" / "+total,.085f,.645f,.405f,.087f,Hex("CEE7FF"),true,true);
                    Label(w.Work/60000*total+" min focus",.546f,.645f,.384f,.087f,Hex("CECED4"),false);
                    return;
                }
                float cx=W*.5f,cy=H*.394f,d=Math.Min(H*.635f,W*.77f);
                var accent=rest?Hex("62F2C4"):Hex("FF5036");
                using(var pen=new Pen(Color.FromArgb(26,Color.White),Math.Max(1,shortSide*.002f))) {
                    for(int i=0;i<3;i++) {
                        float r=d*(.565f+.09f*i);
                        g.DrawEllipse(pen,cx-r,cy-r,2*r,2*r);
                    }
                    pen.Color=Hex("303034");
                    pen.Width=d*.046f;
                    g.DrawEllipse(pen,cx-d/2,cy-d/2,d,d);
                    if(progress>0) {
                        pen.StartCap=pen.EndCap=LineCap.Round;
                        pen.Color=accent;
                        g.DrawArc(pen,cx-d/2,cy-d/2,d,d,-90,progress*360);
                        float a=(float)(Math.PI*2*progress);
                        Disc(Hex("FFDBA3"),cx+d*.5f*(float)Math.Sin(a),cy-d*.5f*(float)Math.Cos(a),d*.044f);
                    }
                }
                using(var pen=new Pen(Color.White,d*.009f)) {
                    g.DrawEllipse(pen,cx-.064f*d,cy-.26f*d,d*.128f,d*.076f);
                    Disc(accent,cx,cy-.222f*d,d*.038f);
                }
                Label(digits,(cx-d*.42f)/W,(cy-.18f*d)/H,d*.84f/W,d*.288f/H,Color.White);
                for(int i=0;i<total;i++)
                    Box(g,i<current?accent:Hex("36363B"),cx+(i-total*.5f)*d*.068f+d*.023f,cy+.142f*d,d*.021f,d*.04f,d*.01f);
                Label(phase.ToUpperInvariant(),(cx-.31f*d)/W,(cy+.20f*d)/H,.62f*d/W,.092f*d/H,Hex("BEBEC7"),false);
            }

            static readonly int[] segments={63,6,91,79,102,109,125,7,127,111};
            void Segment(int value,float x,float y,float len)
            {
                var state=g.Save();
                g.TranslateTransform(x,y);
                g.ScaleTransform(len,len);
                for(int i=0;i<7;i++) {
                    var inner=g.Save();
                    g.TranslateTransform(new[]{0f,1,1,0,0,0,0}[i],new[]{0f,0,1,2,1,0,1}[i]);
                    if(i!=0 && i!=3 && i!=6) g.RotateTransform(90);
                    using(var brush=new SolidBrush((segments[value]&(1<<i))==0?Hex("DADDE4"):w.Foreground.HasValue?Rgb(w.Foreground.Value):Hex("383C44")))
                        g.FillPolygon(brush,new[]{new PointF(.032f,0),new PointF(.15f,-.114f),new PointF(.85f,-.114f),new PointF(.968f,0),new PointF(.85f,.114f),new PointF(.15f,.114f)});
                    g.Restore(inner);
                }
                g.Restore(state);
            }

            void Dial()
            {
                float d=shortSide,cx=W/2,cy=H/2;
                if(w.Variant==1) {
                    string time=now.ToString("HHmm",CultureInfo.InvariantCulture);
                    bool wide=W>=1.48f*H;
                    float len=wide?Math.Min(W*.133f,H*.25f):Math.Min(W*.16f,H*.149f);
                    for(int i=0;i<4;i++) {
                        float x=wide?cx+len*(i*1.43f-2.65f+(i<2?-.23f:.23f)):cx+len*(i%2==0?-1.28f:.28f);
                        float y=wide?H*.39f-len:H*(i<2?.235f:.607f)-len;
                        Segment(time[i]-'0',x,y,len);
                    }
                    if(wide) foreach(int sign in new[]{-1,1}) Disc(Ink,cx,H*.39f+len*.4f*sign,len*.18f);
                    Box(g,Color.White,.07f*W,.819f*H,.86f*W,.127f*H,d*.055f);
                    Label(now.ToString("dddd",English),.095f,.824f,.46f,.116f,Hex("AD3A46"));
                    Label(now.ToString("dd MMM",English),.58f,.824f,.32f,.116f,Ink);
                    return;
                }
                d*=.92f;
                bool roman=w.Variant==2;
                var rim=new RectangleF(cx-d/2,cy-d/2,d,d);
                Disc(Color.FromArgb(29,Ink),cx,cy+d*.012f,d);
                using(var face=new LinearGradientBrush(rim,Hex("EBEDF4"),Color.White,68f))
                    g.FillEllipse(face,rim);
                for(int i=0;i<12;i++) {
                    float a=(float)(Math.PI*i/6),vx=(float)Math.Sin(a)*d,vy=-(float)Math.Cos(a)*d;
                    if(roman && i%3==0)
                        Label(new[]{"XII","III","VI","IX"}[i/3],(cx+vx*.399f-d*.09f)/W,(cy+vy*.399f-d*.067f)/H,d*.18f/W,d*.134f/H,Ink);
                    else if(roman || i%3==0) {
                        using(var p=new Pen(roman?Hex("B8BCC4"):Ink,d*.006f))
                            g.DrawLine(p,cx+vx*.413f,cy+vy*.413f,cx+vx*.462f,cy+vy*.462f);
                    }
                }
                if(!roman) {
                    // Corner readout stays beyond the ends of the hands.
                    Label(now.ToString("HH"),(cx+d*.225f)/W,(cy-d*.397f)/H,.20f*d/W,.181f*d/H,Ink);
                    Label(now.ToString("mm"),(cx+d*.225f)/W,(cy-d*.258f)/H,.20f*d/W,.181f*d/H,Ink,false);
                    Label(now.ToString("dddd",CultureInfo.InvariantCulture).ToUpperInvariant(),(cx-d*.273f)/W,(cy+d*.29f)/H,.546f*d/W,.094f*d/H,Hex("BB3545"));
                }
                Disc(Color.FromArgb(30,Ink),cx,cy+d*.012f,d*.25f);
                Disc(Color.White,cx,cy,d*.247f);
                for(int i=0;i<3;i++) {
                    float a=(float)((i==0?now.Hour+now.Minute/60f:i==1?(now.Minute+now.Second/60f)/5:now.Second/5f)*Math.PI/6);
                    float length=i==0?.27f:i==1?.366f:.424f;
                    if(!roman) {
                        float dx=(float)Math.Sin(a),dy=-(float)Math.Cos(a);
                        if(dx>.38f && dy<-.15f) length=Math.Min(length,.24f);
                        if(dy>.70f) length=Math.Min(length,.255f);
                    } else if(i==2) length=.35f;
                    using(var pen=new Pen(i==2?Hex("F64A57"):i==0?Hex("747D8C"):Hex("B7BDC8"),d*(i==2?.007f:i==1?.024f:.036f)) { StartCap=LineCap.Round,EndCap=LineCap.Round })
                        g.DrawLine(pen,cx,cy,cx+(float)Math.Sin(a)*d*length,cy-(float)Math.Cos(a)*d*length);
                }
                Disc(Hex("F64A57"),cx,cy,d*.031f);
            }
        }
    }
}
