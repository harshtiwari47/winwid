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
            static readonly CultureInfo English=CultureInfo.InvariantCulture;

            void Mountains(Color back, Color front,float start)
            {
                float x=W*start, span=W-x, rise=tall?.32f:.57f;
                using(var b=new SolidBrush(back))
                    g.FillPolygon(b,new[]{ new PointF(x,H), new PointF(x+.42f*span,H*(1-rise*.8f)),
                        new PointF(x+.58f*span,H*(1-rise*.62f)),new PointF(x+.84f*span,H*(1-rise)),
                        new PointF(W,H*(1-rise*.80f)),new PointF(W,H)});
                using(var b=new SolidBrush(front))
                    g.FillPolygon(b,new[]{new PointF(x+.11f*span,H),new PointF(x+.51f*span,H*(1-rise*.55f)),
                        new PointF(x+.80f*span,H*(1-rise*.37f)),new PointF(W,H*(1-rise*.74f)),new PointF(W,H)});
            }

            void Countdown()
            {
                int days=(w.Deadline-now.Date).Days;
                float d=shortSide*(tall?.41f:.48f);
                using(var b=new SolidBrush(Hex("FFB892")))
                    g.FillEllipse(b,W*(tall?.61f:.76f)-d/2,H*(tall?.76f:.52f)-d/2,d,d);
                Mountains(Hex("8470CE"),Hex("514395"),tall?0:.31f);
                string caption=days==0?"Today":(Math.Abs(days)==1?"day":"days")+(days<0?" ago":" left");
                Label(w.Name,.075f,.07f,.85f,tall?.13f:.20f,Color.White,true,true);
                Label(Math.Abs(days).ToString(),.07f,tall?.21f:.26f,tall?.84f:.49f,tall?.23f:.46f,Color.White,true,true,false,.76f);
                Label(caption,.078f,tall?.45f:.72f,tall?.85f:.34f,tall?.11f:.19f,Hex("E1D9FF"),false,true);
            }

            void Clock()
            {
                Label(now.ToString("dddd",English),.07f,.08f,tall?.86f:.42f,tall?.14f:.18f,Color.White,true,!tall);
                Label(now.ToString("d MMM yyyy",English),tall?.07f:.53f,tall?.76f:.08f,tall?.86f:.42f,tall?.14f:.18f,Hex("CCD1DC"),false);
                Label(now.ToString("HH:mm",English),.045f,tall?.24f:.257f,tall?.91f:.705f,tall?.30f:.67f,Color.White,false,false,false,.81f);
                Label(now.ToString("ss",English),tall?.1f:.76f,tall?.55f:.54f,tall?.8f:.19f,tall?.16f:.31f,Hex("FFA977"));
            }

            void Calendar()
            {
                float start=tall?.06f:.39f, col=(.95f-start)/7, top=tall?.32f:.07f;
                int offset=((int)new DateTime(now.Year,now.Month,1).DayOfWeek+6)%7;
                int days=DateTime.DaysInMonth(now.Year,now.Month);
                float row=(.93f-top)/(1+(days+offset+6)/7);
                Label(now.ToString("MMMM",English),.04f,tall?.045f:.08f,tall?.47f:.31f,tall?.12f:.19f,Coral);
                Label(now.Day.ToString(),tall?.54f:.04f,tall?.04f:.27f,tall?.38f:.31f,tall?.23f:.42f,Ink,true,false,false,.76f);
                Label(now.ToString("dddd",English),.04f,tall?.16f:.70f,tall?.47f:.31f,tall?.10f:.18f,Ink,false);
                for(int i=0;i<7;i++) Label("MTWTFSS"[i].ToString(),start+i*col,top,col,row,Color.Gray);
                for(int i=0;i<days;i++){
                    int index=offset+i;
                    float x=start+(index%7)*col, y=top+(1+index/7)*row;
                    bool today=now.Day==i+1;
                    if(today) {
                        float d=Math.Min(col*W,row*H);
                        Box(g,Coral,(x+col/2)*W-d/2,(y+row/2)*H-d/2,d,d,d/2);
                    }
                    Label((i+1).ToString(),x,y,col,row,today?Color.White:Ink,fixedColor:today);
                }
            }

            void Week()
            {
                int index=((int)now.DayOfWeek+6)%7;
                Label(now.ToString("MMMM yyyy",English),.06f,.075f,.58f,.22f,Ink,true,true);
                Label(Engine.Expand("Week {week}",now),.67f,.09f,.27f,.18f,Color.SeaGreen);
                float col=.90f/7;
                for(int i=0;i<7;i++) {
                    float x=.05f+i*col;
                    bool active=i==index;
                    if(active) Box(g,Hex("245F49"),(x+.006f)*W,.34f*H,(col-.012f)*W,.54f*H,shortSide*.11f);
                    Color c=active?Color.White:Ink;
                    Label("MTWTFSS"[i].ToString(),x,.39f,col,.18f,c,fixedColor:active);
                    Label(now.AddDays(i-index).Day.ToString(),x+col*.11f,.58f,col*.78f,.23f,c,fixedColor:active);
                }
            }

            void Meter()
            {
                bool cpu=w.Kind=="cpu", power=w.Kind=="battery";
                string value=Engine.Expand(cpu?"{cpu}":power?"{battery}":"{ram}",now);
                string detail=Engine.Expand(cpu?"Up {uptime}":power?"{power}":"{ramUsed} / {ramTotal}",now);
                Color accent=Hex(cpu?"84DAFF":power?"F9DF8E":"9CEAAA");
                Label(cpu?"CPU USAGE":power?"BATTERY":"MEMORY",.075f,.09f,.85f,.17f,accent,true,true);
                Label(value,.07f,.26f,tall?.86f:.39f,tall?.25f:.35f,Color.White,true,true,false,.74f);
                Label(detail,tall?.075f:.47f,tall?.53f:.36f,tall?.85f:.46f,.17f,Color.White,false,tall);
                int percent;
                bool available=int.TryParse(value.TrimEnd('%'),out percent);
                int bars=Math.Max(12,Math.Min(72,w.Width/11));
                float step=.86f*W/bars;
                for(int i=0;i<bars;i++)
                    Box(g,available && i*100<percent*bars ? accent : Color.FromArgb(45,Color.White),
                        W*.07f+i*step,H*(tall?.75f:.675f),step*.68f,H*(tall?.13f:.195f),step*.34f);
            }

            void World()
            {
                for(int i=0;i<2;i++) {
                    DateTime t=TimeZoneInfo.ConvertTime(now,TimeZoneInfo.FindSystemTimeZoneById(i==0?"GMT Standard Time":"Tokyo Standard Time"));
                    float x=tall?.07f:.04f+.5f*i,y=tall?.5f*i:0,b=tall?.86f:.42f,a=tall?.5f:1;
                    var c=i==0?Color.White:Hex("FFE2A9");
                    Label(i==0?"London":"Tokyo",x,y+.1f*a,b,.19f*a,c);
                    Label(t.ToString("HH:mm",English),x,y+.30f*a,b,.36f*a,c);
                    Label(t.ToString("ddd, d MMM",English),x,y+.68f*a,b,.17f*a,c,false);
                }
                if(tall) g.DrawLine(Pens.SlateGray,.15f*W,H/2,.85f*W,H/2);
                else g.DrawLine(Pens.SlateGray,W/2,.15f*H,W/2,.85f*H);
            }

            void Year()
            {
                int days=DateTime.IsLeapYear(now.Year)?366:365;
                float p=(now.DayOfYear-1f)/days;
                Color mint=Hex("E1FFB5");
                float cx=tall?.5f:.26f,cy=tall?.31f:.5f,r=.38f*Math.Min(tall?W:.5f*W,tall?.53f*H:H);
                using(var on=new Pen(mint,r*.05f))
                using(var off=new Pen(Hex("467065"),r*.05f))
                    for(int i=0;i<60;i++) {
                        float x=(float)Math.Sin(Math.PI*i/30)*r,y=-(float)Math.Cos(Math.PI*i/30)*r;
                        g.DrawLine(i<60*p?on:off,cx*W+x*.77f,cy*H+y*.77f,cx*W+x,cy*H+y);
                    }
                Label((int)(100*p)+"%",cx-r*.67f/W,cy-r*.42f/H,1.34f*r/W,.84f*r/H,mint);
                Label(now.Year.ToString(),tall?.05f:.50f,tall?.57f:.19f,tall?.9f:.44f,tall?.18f:.38f,Color.White);
                Label("Day "+now.DayOfYear+" of "+days,tall?.05f:.50f,tall?.76f:.58f,tall?.9f:.44f,tall?.12f:.20f,mint,false);
            }

            void Day()
            {
                float p=(float)now.TimeOfDay.TotalDays,rx=.39f*W,ry=.69f*H;
                float x=W/2,y=.855f*H;
                using(var rail=new Pen(Hex("F5BA8C"),shortSide*.041f))
                using(var progress=new Pen(Hex("DA5827"),shortSide*.041f)){
                    g.DrawArc(rail,x-rx,y-ry,2*rx,2*ry,180,180);
                    // GDI+ reports OutOfMemory for tiny nonzero sweeps at midnight.
                    // A segment under 0.05 degrees is covered by the leading dot.
                    float sweep=180*p;
                    if(sweep>=.05f) g.DrawArc(progress,x-rx,y-ry,2*rx,2*ry,180,sweep);
                }
                double a=Math.Atan2(rx*Math.Sin(Math.PI*p),ry*Math.Cos(Math.PI*p));
                float d=shortSide*.11f;
                g.FillEllipse(Brushes.OrangeRed,x-rx*(float)Math.Cos(a)-d/2,y-ry*(float)Math.Sin(a)-d/2,d,d);
                Label(Engine.Expand("{dayProgress}",now),.23f,.40f,.54f,.29f,Ink);
                Label("of today",.25f,.69f,.5f,.17f,Ink,false);
            }

            void Analog()
            {
                float radius=shortSide*.45f;
                var saved=g.Save();
                g.TranslateTransform(W/2,H/2);
                for(int i=0;i<60;i++) {
                    using(var p=new Pen(i%5==0?Ink:Color.Tan,radius*(i%5==0?.027f:.012f)))
                        g.DrawLine(p,0,-radius,0,-radius*(i%5==0?.88f:.94f));
                    g.RotateTransform(6);
                }
                Hand(now.Hour*30+now.Minute/2f,radius,.48f,.07f,Ink);
                Hand(now.Minute*6+now.Second/10f,radius,.79f,.045f,Ink);
                Hand(now.Second*6,radius,.9f,.018f,Coral);
                g.Restore(saved);
                foreach(int n in new[]{3,6,9,12}){
                    double a=Math.PI*n/6;
                    Label(n.ToString(),.5f+((float)Math.Sin(a)*.70f-.17f)*radius/W,
                        .5f-((float)Math.Cos(a)*.70f+.13f)*radius/H,.34f*radius/W,.26f*radius/H,Ink);
                }
            }
            void Hand(float angle,float radius,float length,float thickness,Color color)
            {
                var saved=g.Save();
                g.RotateTransform(angle);
                using(var p=new Pen(color,thickness*radius){StartCap=LineCap.Round,EndCap=LineCap.Round})
                    g.DrawLine(p,0,radius*.09f,0,-length*radius);
                g.Restore(saved);
            }
        }
    }
}
