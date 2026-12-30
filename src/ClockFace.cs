using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace Still
{
    internal static class ClockFace
    {
        static readonly Color Peach = Color.FromArgb(255, 170, 119);
        static readonly Color White = Color.FromArgb(249, 247, 242);

        internal static GraphicsPath Rounded(RectangleF box, float r)
        {
            var path = new GraphicsPath();
            float d = r * 2;
            path.AddArc(box.X, box.Y, d, d, 180, 90);
            path.AddArc(box.Right - d, box.Y, d, d, 270, 90);
            path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            path.AddArc(box.X, box.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void Text(Graphics g, string value, string family, float size, Color color,
            float x, float y, float w, float h, StringAlignment align)
        {
            using (var f = new Font(family, size, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.Alignment = align;
                format.LineAlignment = StringAlignment.Center;
                format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                float anchor = align == StringAlignment.Near ? x : align == StringAlignment.Far ? x + w : x + w / 2;
                g.DrawString(value, f, brush, new PointF(anchor, y + h / 2), format);
            }
        }

        static void DayMark(Graphics g, bool day)
        {
            using (var ink = new Pen(Peach, 2))
            {
                ink.StartCap = ink.EndCap = LineCap.Round;
                if (day)
                {
                    g.DrawEllipse(ink, 33, 32, 11, 11);
                    for (int i = 0; i < 8; ++i)
                    {
                        float x = (float)Math.Cos(i * Math.PI / 4), y = (float)Math.Sin(i * Math.PI / 4);
                        g.DrawLine(ink, 38.5f + 9*x, 37.5f + 9*y, 38.5f + 11*x, 37.5f + 11*y);
                    }
                }
                else
                {
                    g.DrawBezier(ink, 36, 27, 22, 33, 32, 54, 47, 43);
                    g.DrawBezier(ink, 36, 27, 34, 36, 40, 43, 47, 43);
                    g.DrawLine(ink, 45, 27, 45, 33);
                    g.DrawLine(ink, 42, 30, 48, 30);
                }
            }
        }

        internal static Bitmap Render(Size size, DateTime now)
        {
            var frame = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(frame))
            using (var panel = Rounded(new RectangleF(1, 1, size.Width-2, size.Height-2), Math.Min(22,size.Height/6f)))
            using (var fill = new SolidBrush(Color.FromArgb(218, 23, 26, 33)))
            using (var edge = new Pen(Color.FromArgb(45, 255, 255, 255), 1))
            {
                float scale = Math.Min(size.Width/360f,size.Height/180f);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.FillPath(fill, panel);
                g.DrawPath(edge, panel);
                g.TranslateTransform((size.Width-360*scale)/2,(size.Height-180*scale)/2);
                g.ScaleTransform(scale,scale);
                DayMark(g, now.Hour >= 6 && now.Hour < 18);
                var culture = CultureInfo.InvariantCulture;
                Text(g, now.ToString("dddd", culture), "Segoe UI Semibold", 18, White, 60, 20, 145, 34, StringAlignment.Near);
                Text(g, now.ToString("d MMM yyyy", culture), "Segoe UI", 17, Color.FromArgb(207, 210, 217),
                    188, 20, 142, 34, StringAlignment.Far);
                Text(g, now.ToString("HH:mm", culture), "Segoe UI Semilight", 100, White,
                    18, 43, 259, 120, StringAlignment.Center);
                Text(g, now.ToString("ss", culture), "Segoe UI Semibold", 37, Peach,
                    278, 106, 53, 48, StringAlignment.Center);
            }
            return frame;
        }

        internal static Icon TrayIcon()
        {
            using (var b = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(b))
            using (var face = new SolidBrush(Peach))
            using (var hands = new Pen(Color.FromArgb(26, 28, 34), 3))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillEllipse(face, 1, 1, 30, 30);
                hands.StartCap = hands.EndCap = LineCap.Round;
                g.DrawLines(hands, new[] { new Point(16, 8), new Point(16, 16), new Point(22, 19) });
                var h = b.GetHicon();
                try { return (Icon)Icon.FromHandle(h).Clone(); }
                finally { DestroyIcon(h); }
            }
        }

        [System.Runtime.InteropServices.DllImport("user32")] static extern bool DestroyIcon(IntPtr h);
    }
}
