using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Still
{
    internal static partial class Faces
    {
        static Color Backdrop(string kind)
        {
            switch(kind)
            {
                case "calendar": return Color.White;
                case "year": return Hex("153F36");
                case "countdown": return Hex("242146");
                case "memory": return Hex("24252A");
                case "day": return Hex("FFE3C2");
                case "week": return Hex("FAFCF6");
                case "world": return Hex("183953");
                default: return Hex("EFE8DC");
            }
        }

        static void FlexiblePaper(Graphics g, Widget w, DateTime now, Size size)
        {
            int width = size.Width, height = size.Height;
            bool note = w.Kind=="note";
            float scale = Math.Min(width/360f,height/180f);
            var ink = w.Theme == 5 ? Color.White : Ink;
            Box(g,Papers[w.Theme],1,1,width-2,height-2,note ? 7 : Math.Min(22,height/7f));
            int margin = Math.Max(8,(int)(18*scale));
            if (note)
            {
                int line = (int)(41*scale);
                Paragraph(g,w.Name,new Rectangle(margin,margin/2,width-2*margin,line),"Segoe UI Semibold",20*scale,ink,false);
                int y = margin/2 + line;
                using (var pen = new Pen(Color.FromArgb(55,ink))) g.DrawLine(pen,margin,y,width-margin,y);
                Paragraph(g,w.Content,new Rectangle(margin,y+5,width-2*margin,height-y-9),"Segoe Print",19*scale,ink,false);
            }
            else
            {
                string value=w.Expand(now);
                float fontSize = (value.Length<16 ? 37 : value.Length<44 ? 27 : 20) * scale;
                Paragraph(g,value,new Rectangle(margin,margin/2,width-margin*2,height-margin),"Georgia",fontSize,ink,true);
            }
        }

        static void Markup(Graphics g, Widget w, Size s, DateTime now)
        {
            NativeLayout layout;
            try { layout = w.Template; }
            catch (System.IO.InvalidDataException)
            {
                Box(g,Ink,1,1,s.Width-2,s.Height-2,14);
                Paragraph(g,"Check your template",new Rectangle(0,0,s.Width,s.Height),"Segoe UI",15,Color.White,true);
                return;
            }
            int total = 0;
            foreach (var row in layout.lines) total += row.size+9;
            float scale = Math.Min(s.Width/360f,s.Height/(float)Math.Max(180,total+20));
            float radius = Math.Max(1,layout.radius*scale);
            Box(g,ColorTranslator.FromHtml(layout.background),1,1,s.Width-2,s.Height-2,radius);
            float y = (s.Height-total*scale)/2;
            foreach (var line in layout.lines)
            {
                int h = Math.Max(1,(int)Math.Ceiling((line.size+9)*scale));
                Paragraph(g,Engine.Expand(line.text,now),new Rectangle(8,(int)y,s.Width-16,h),
                    line.bold ? "Segoe UI Semibold" : "Segoe UI",line.size*scale,
                    ColorTranslator.FromHtml(line.color),true);
                y += h;
            }
        }

        static readonly ConditionalWeakTable<string,Bitmap> Images = new ConditionalWeakTable<string,Bitmap>();
        static void Photo(Graphics g, Widget w, Size s, float radius)
        {
            using (var path = ClockFace.Rounded(new Rectangle(1,1,s.Width-2,s.Height-2),radius))
            {
                g.SetClip(path);
                if (string.IsNullOrEmpty(w.Content))
                {
                    g.ScaleTransform(s.Width/360f,s.Height/240f);
                    g.FillRectangle(Brushes.PeachPuff,0,0,360,240);
                    g.FillEllipse(Brushes.Coral,232,38,70,70);
                    using (var far = new SolidBrush(Hex("63918A")))
                        g.FillPolygon(far,new[]{new Point(0,136),new Point(101,60),new Point(221,169),new Point(307,103),new Point(360,139),new Point(360,240),new Point(0,240)});
                    using (var near = new SolidBrush(Hex("205651")))
                        g.FillPolygon(near,new[]{new Point(0,139),new Point(128,181),new Point(360,120),new Point(360,240),new Point(0,240)});
                    Line(g,"Choose a photo",18,Color.White,180,204,true);
                }
                else
                {
                    var image = Images.GetValue(w.Content, Engine.Decode);
                    float x = s.Width/(float)image.Width, y = s.Height/(float)image.Height;
                    float scale = w.Theme==1 ? Math.Min(x,y) : Math.Max(x,y);
                    float width = image.Width*scale, height = image.Height*scale;
                    if (w.Theme==1) g.FillRectangle(Brushes.Black,0,0,s.Width,s.Height);
                    g.DrawImage(image,(s.Width-width)/2,(s.Height-height)/2,width,height);
                }
                g.ResetTransform();
                g.ResetClip();
            }
        }

        static void Analog(Graphics g, Size s, DateTime now)
        {
            float d = Math.Min(s.Width,s.Height)-4;
            g.TranslateTransform(s.Width/2f,s.Height/2f);
            g.ScaleTransform(d/200,d/200);
            using (var face = new SolidBrush(Hex("FFF9EA"))) g.FillEllipse(face,-100,-100,200,200);
            for (int i=0; i<60; i++)
            {
                using (var pen = new Pen(i%5==0 ? Ink : Color.Tan,i%5==0 ? 3 : 1))
                    g.DrawLine(pen,0,-93,0,i%5==0 ? -82 : -88);
                g.RotateTransform(6);
            }
            foreach (int number in new[]{3,6,9,12})
            {
                double a = number*Math.PI/6;
                Line(g,number.ToString(),17,Ink,(float)Math.Sin(a)*67,-(float)Math.Cos(a)*67,true);
            }
            Hand(g,now.Hour*30 + now.Minute/2f,43,7,Ink);
            Hand(g,now.Minute*6+now.Second/10f,74,4,Ink);
            Hand(g,now.Second*6,85,1.8f,Coral);
            g.FillEllipse(Brushes.Coral,-5,-5,10,10);
            g.ResetTransform();
        }

        static void Hand(Graphics g, float angle, int length, float thickness, Color color)
        {
            var saved=g.Save();
            g.RotateTransform(angle);
            using (var p=new Pen(color,thickness) { StartCap=LineCap.Round,EndCap=LineCap.Round })
                g.DrawLine(p,0,9,0,-length);
            g.Restore(saved);
        }

        static void Day(Graphics g,DateTime now)
        {
            float fraction=(float)now.TimeOfDay.TotalDays;
            using(var rail=new Pen(Hex("F5BA8C"),7))
            using(var progress=new Pen(Hex("DA5827"),7))
            {
                g.DrawArc(rail,44,44,272,231,180,180);
                g.DrawArc(progress,44,44,272,231,180,180*fraction);
            }
            float a = (float)(Math.PI*fraction);
            g.FillEllipse(Brushes.OrangeRed,134*(float)-Math.Cos(a)+168,147-115*(float)Math.Sin(a),24,24);
            Line(g,Engine.Expand("{dayProgress}",now),39,Ink,180,108,true);
            Line(g,"of today",16,Ink,180,141,true);
        }

        static void Memory(Graphics g,DateTime now)
        {
            string used = Engine.Expand("{ram}",now);
            int percent;
            int.TryParse(used.TrimEnd('%'),out percent);
            Line(g,"MEMORY",16,Hex("A1E0B1"),25,31);
            Line(g,used,44,Color.White,22,76);
            Line(g,Engine.Expand("{ramUsed} / {ramTotal}",now),16,Color.White,158,85);
            for(int i=0;i<31;i++) Box(g,i*100<percent*31 ? Hex("9CEAAA") : Hex("515659"),25+i*10,119,6,34,3);
        }

        static void Week(Graphics g,DateTime now)
        {
            int index = ((int)now.DayOfWeek+6)%7;
            Line(g,now.ToString("MMMM yyyy",CultureInfo.InvariantCulture),22,Ink,23,34);
            Line(g,Engine.Expand("Week {week}",now),15,Color.SeaGreen,268,35);
            for(int i=0;i<7;i++)
            {
                int x=42+i*46;
                if (i==index) Box(g,Hex("245F49"),x-20,62,40,96,19);
                var c=i==index ? Color.White : Ink;
                Line(g,"MTWTFSS"[i].ToString(),14,c,x,87,true);
                Line(g,now.AddDays(i-index).Day.ToString(),21,c,x,127,true);
            }
        }

        static void World(Graphics g,DateTime now)
        {
            int i=0;
            foreach(string zone in new[]{"GMT Standard Time","Tokyo Standard Time"})
            {
                var t=TimeZoneInfo.ConvertTime(now,TimeZoneInfo.FindSystemTimeZoneById(zone));
                int x=92+176*i;
                var color=i==0 ? Color.White : Hex("FFE2A9");
                Line(g,i==0?"London":"Tokyo",18,color,x,40,true);
                Line(g,t.ToString("HH:mm",CultureInfo.InvariantCulture),44,color,x,87,true);
                Line(g,t.ToString("ddd, d MMM",CultureInfo.InvariantCulture),15,color,x,137,true);
                i++;
            }
            g.DrawLine(Pens.SlateGray,180,32,180,148);
        }
    }
}
