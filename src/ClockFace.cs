using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace WinWid
{
    internal static class ClockFace
    {
        static readonly Color Peach = Color.FromArgb(255, 170, 119);

        internal static GraphicsPath Rounded(RectangleF box, float r)
        {
            var path = new GraphicsPath();
            float d = Math.Min(Math.Min(box.Width,box.Height),r*2);
            if (d<=0) { path.AddRectangle(box); return path; }
            path.AddArc(box.X, box.Y, d, d, 180, 90);
            path.AddArc(box.Right - d, box.Y, d, d, 270, 90);
            path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            path.AddArc(box.X, box.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static Bitmap Render(Size size, DateTime now)
        {
            return Faces.Render(new Widget("clock","Clock"),size,now,false);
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
