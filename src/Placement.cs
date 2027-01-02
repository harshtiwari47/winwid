using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace WinWid
{
    internal enum Grip { Move, Left, Right, Top, Bottom, TopLeft, TopRight, BottomLeft, BottomRight }

    internal static class Placement
    {
        internal const int MinWidth = 240, MaxWidth = 960, MinHeight = 100, MaxHeight = 960;
        internal static Rectangle Default
        {
            get
            {
                Rectangle area = Screen.PrimaryScreen.WorkingArea;
                return Fit(new Rectangle(area.Right - 404, area.Top + 44, 360, 180), area);
            }
        }

        static int Clamp(int n, int min, int max) { return Math.Min(Math.Max(n, min), max); }

        internal static Rectangle Fit(Rectangle r, Rectangle area)
        {
            int width = Clamp(r.Width, MinWidth, Math.Min(MaxWidth, area.Width));
            int height = Clamp(r.Height, MinHeight, Math.Min(MaxHeight, area.Height));
            return new Rectangle(Clamp(r.X, area.Left, area.Right - width),
                Clamp(r.Y, area.Top, area.Bottom - height), width, height);
        }

        internal static Rectangle OnScreen(Rectangle r)
        {
            return Fit(r, Screen.FromRectangle(r).WorkingArea);
        }

        // Coordinates in the position dialog are distances from the work area's top left.
        internal static Rectangle At(Rectangle area, Size size, int left, int top)
        {
            return Fit(new Rectangle(area.Left + left, area.Top + top, size.Width, size.Height), area);
        }

        internal static Rectangle Preset(Rectangle area, Size size, int index)
        {
            var fitted = At(area, size, 0, 0);
            int x = (area.Width - fitted.Width) * (index % 3) / 2;
            int y = (area.Height - fitted.Height) * (index / 3) / 2;
            return At(area, fitted.Size, x, y);
        }

        internal static Rectangle Drag(Rectangle start, Grip grip, int dx, int dy)
        {
            if (grip == Grip.Move) { start.Offset(dx, dy); return start; }
            if (grip==Grip.Top || grip==Grip.Bottom) dx=0;
            if (grip==Grip.Left || grip==Grip.Right) dy=0;
            bool left = grip==Grip.Left || grip == Grip.TopLeft || grip == Grip.BottomLeft;
            bool top = grip==Grip.Top || grip == Grip.TopLeft || grip == Grip.TopRight;
            int width = Clamp(start.Width + (left ? -dx : dx), MinWidth, MaxWidth);
            int height = Clamp(start.Height + (top ? -dy : dy), MinHeight, MaxHeight);
            return new Rectangle(left ? start.Right - width : start.X,
                top ? start.Bottom - height : start.Y, width, height);
        }
    }

    // One versioned record. Keep disk coordinates independent of any HWND.
    internal sealed class LayoutStore
    {
        readonly string file;
        internal LayoutStore(string path) { file = path; }

        internal Rectangle Read(Rectangle fallback)
        {
            if (!File.Exists(file)) return fallback;
            string[] fields = File.ReadAllText(file).Trim().Split(' ');
            int x, y, width;
            if (fields.Length != 4 || fields[0] != "v1" ||
                !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) ||
                !int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out y) ||
                !int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out width)
                || x < -100000 || x > 100000 || y < -100000 || y > 100000
                || width < Placement.MinWidth || width > Placement.MaxWidth || width % 2 != 0)
                return fallback;
            return new Rectangle(x, y, width, width / 2);
        }

        internal void Save(Rectangle r)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp = file + ".tmp";
            File.WriteAllText(tmp, string.Format(CultureInfo.InvariantCulture, "v1 {0} {1} {2}", r.X, r.Y, r.Width));
            if (File.Exists(file)) File.Replace(tmp, file, null);
            else File.Move(tmp, file);
        }
    }
}
