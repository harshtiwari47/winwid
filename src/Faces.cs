using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace Still
{
    internal static partial class Faces
    {
        internal static Color Hex(string s) { return ColorTranslator.FromHtml("#" + s); }
        static readonly Color Ink = Hex("242528");
        static readonly Color Coral = Hex("E65032");
        static readonly Color[] Papers = { Hex("F6F2EA"), Hex("FFF09C"), Hex("DAD1FE"),
            Hex("BDE4CE"), Hex("FFB998"), Hex("23252D") };
        internal static readonly string[] Themes = { "Ivory", "Butter", "Lilac", "Mint", "Apricot", "Ink" };

        internal static void Box(Graphics g, Color color, float x, float y, float w, float h, float radius)
        {
            using (var path = ClockFace.Rounded(new RectangleF(x,y,w,h), radius))
            using (var brush = new SolidBrush(color)) g.FillPath(brush, path);
        }

        static void Line(Graphics g, string s, float size, Color color, float x, float y, bool center = false, string font = "Segoe UI Semibold")
        {
            ClockFace.Text(g, s, font, size, color, x, y, 0, 0, center ? StringAlignment.Center : StringAlignment.Near);
        }

        static void Paragraph(Graphics g, string text, Rectangle rect, string family, float size, Color color, bool center)
        {
            using (var brush = new SolidBrush(color))
            using (var font = new Font(family, size, GraphicsUnit.Pixel))
            using (var format = new StringFormat {
                Trimming = StringTrimming.EllipsisCharacter,
                Alignment = center ? StringAlignment.Center : StringAlignment.Near,
                LineAlignment = center ? StringAlignment.Center : StringAlignment.Near })
                g.DrawString(text, font, brush, rect, format);
        }

        static void Calendar(Graphics g, DateTime day)
        {
            Box(g, Color.White, 2, 2, 356, 176, 20);
            Line(g, day.ToString("MMMM", CultureInfo.InvariantCulture), 19, Coral, 69, 30, true);
            Line(g, day.Day.ToString(), 64, Ink, 69, 86, true);
            Line(g, day.DayOfWeek.ToString(), 16, Ink, 69, 142, true, "Segoe UI");
            for (int i = 0; i < 7; i++) Line(g, "MTWTFSS"[i].ToString(), 12, Color.Gray, 146 + i * 30, 22, true);
            int offset = ((int)new DateTime(day.Year, day.Month, 1).DayOfWeek + 6) % 7;
            int count = DateTime.DaysInMonth(day.Year, day.Month);
            for (int i = 0; i < count; i++)
            {
                int index = i + offset;
                int x = 146 + index % 7 * 30, y = 45 + index / 7 * (count + offset > 35 ? 23 : 26);
                bool active = day.Day == i + 1;
                if (active) using (var brush = new SolidBrush(Coral)) g.FillEllipse(brush, x-11, y-11, 22, 22);
                Line(g, (i+1).ToString(), 14, active ? Color.White : Ink, x, y, true);
            }
        }

        static void Countdown(Graphics g, Widget widget, DateTime now)
        {
            Box(g, Hex("242146"), 2, 2, 356, 176, 20);
            using (var path = ClockFace.Rounded(new Rectangle(2, 2, 356, 176), 20))
            {
                g.SetClip(path);
                using (var sun = new SolidBrush(Hex("FFB892"))) g.FillEllipse(sun, 232, 51, 87, 87);
                using (var far = new SolidBrush(Hex("8470CE")))
                    g.FillPolygon(far, new[] { new Point(90,180), new Point(220,100), new Point(256,117), new Point(327,76), new Point(360,93), new Point(360,180) });
                using (var near = new SolidBrush(Hex("514395")))
                    g.FillPolygon(near, new[] { new Point(128,180),new Point(243,126),new Point(313,144),new Point(360,111), new Point(360,180) });
                g.ResetClip();
            }
            int left = (widget.Deadline - now.Date).Days;
            Paragraph(g, widget.Name, new Rectangle(21, 17, 311, 31), "Segoe UI Semibold", 20, Color.White, false);
            Line(g, Math.Abs(left).ToString(), Math.Abs(left) > 999 ? 40 : 64, Color.White, 24, 87);
            Line(g, left == 0 ? "Today" : (Math.Abs(left) == 1 ? "day" : "days") + (left < 0 ? " ago" : " left"),
                18, Hex("E1D9FF"), 27, 143);
        }

        static void Year(Graphics g, DateTime day)
        {
            var ink = Hex("E1FFB5");
            Box(g, Hex("153F36"), 2, 2, 356, 176, 20);
            double progress = (day.DayOfYear - 1.0) / (DateTime.IsLeapYear(day.Year) ? 366 : 365);
            int percent = (int)(progress * 100);
            using (var on = new Pen(ink, 3))
            using (var off = new Pen(Hex("467065"), 3))
                for (int i = 0; i < 60; i++)
                {
                    float x = (float)Math.Sin(Math.PI * i / 30), y = -(float)Math.Cos(Math.PI * i / 30);
                    g.DrawLine(i < 60 * progress ? on : off, 92+x*51, 90+y*51, 92+x*66, 90+y*66);
                }
            Line(g, percent + "%", 32, ink, 92, 90, true);
            Line(g, day.Year.ToString(), 49, Color.White, 185, 69);
            Line(g, "Day " + day.DayOfYear + " of " + (DateTime.IsLeapYear(day.Year) ? 366 : 365),
                18, ink, 188, 115, false, "Segoe UI");
        }

        internal static Rectangle Done(Size size) { return new Rectangle(size.Width-112,14,82,36); }

        internal static Bitmap Render(Widget w, Size size, DateTime now, bool editing)
        {
            Bitmap frame = new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(frame))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                float scale = Math.Min(size.Width/360f,size.Height/180f);
                float x = (size.Width-360*scale)/2, y = (size.Height-180*scale)/2;
                float radius = Math.Min(24, Math.Min(size.Width,size.Height)/7f);
                if (w.Kind == "photo") Photo(g,w,size,radius);
                else if (w.Kind == "analog") Analog(g,size,now);
                else if (w.Kind == "html") Markup(g,w,size,now);
                else if (w.Kind == "note" || w.Kind == "text") FlexiblePaper(g,w,now,size);
                else if (w.Kind == "clock")
                {
                    using (var clock = ClockFace.Render(size,now)) g.DrawImageUnscaled(clock,0,0);
                }
                else
                {
                    Color paper = Backdrop(w.Kind);
                    Box(g,paper,1,1,size.Width-2,size.Height-2,radius);
                    g.TranslateTransform(x,y);
                    g.ScaleTransform(scale,scale);
                    switch (w.Kind)
                    {
                        case "calendar": Calendar(g,now); break;
                        case "countdown": Countdown(g,w,now); break;
                        case "year": Year(g,now); break;
                        case "day": Day(g,now); break;
                        case "world": World(g,now); break;
                        case "week": Week(g,now); break;
                        case "memory": Memory(g,now); break;
                        default:
                            Line(g,"Template paused",24,Ink,180,73,true);
                            Line(g,"Open the editor to update it",16,Ink,180,113,true);
                            break;
                    }
                    g.ResetTransform();
                }
                if (editing)
                {
                    using (var wash = new SolidBrush(Color.FromArgb(38, 0, 0, 0))) g.FillRectangle(wash,0,0,size.Width,size.Height);
                    using (var pen = new Pen(Hex("FFA878"), 3)) g.DrawRectangle(pen,2,2,size.Width-4,size.Height-4);
                    var done = Done(size);
                    Box(g,Hex("FFB78C"),done.X,done.Y,done.Width,done.Height,12);
                    Line(g,"Done",16,Ink,done.X+done.Width/2,done.Y+done.Height/2,true);
                    foreach (int ax in new[]{9,size.Width-21}) foreach (int ay in new[]{9,size.Height-21})
                    {
                        g.FillEllipse(Brushes.Black,ax-1,ay-1,14,14);
                        g.FillEllipse(Brushes.White,ax,ay,12,12);
                    }
                }
            }
            return frame;
        }
    }
}
