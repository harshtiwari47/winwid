using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace WinWid
{
    internal static class Probe
    {
        [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr h, System.Text.StringBuilder buffer, int count);
        [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Edges rect);
        struct Edges { internal int Left, Top, Right, Bottom; }

        sealed class Cover : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
        }

        static void Settle()
        {
            for (int i = 0; i < 6; i++) { Application.DoEvents(); Thread.Sleep(20); }
        }

        [DllImport("user32")] static extern IntPtr GetDC(IntPtr w);
        [DllImport("user32")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
        [DllImport("gdi32", SetLastError = true)]
        static extern bool BitBlt(IntPtr dst, int x, int y, int width, int height, IntPtr src, int sx, int sy, uint rop);

        static Color Pixel(Point p)
        {
            using (var b = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(b))
            {
                var screen = GetDC(IntPtr.Zero);
                var target = g.GetHdc();
                try
                {
                    if (!BitBlt(target, 0, 0, 1, 1, screen, p.X, p.Y, 0x40CC0020)) // CAPTUREBLT | SRCCOPY
                        throw new System.ComponentModel.Win32Exception();
                }
                finally { g.ReleaseHdc(target); ReleaseDC(IntPtr.Zero, screen); }
                return b.GetPixel(0, 0);
            }
        }

        static bool Near(Color a, Color b)
        {
            return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < 12;
        }

        static Point? Exposed(Desktop d)
        {
            foreach (Screen screen in Screen.AllScreens)
            {
                var r = screen.WorkingArea;
                for (int x = r.Right - 328; x >= r.Left + 32; x -= 100)
                    for (int y = r.Top + 264; y < r.Bottom - 40; y += 72)
                    {
                        var p = new Point(x, y);
                        if (GetAncestor(WindowFromPoint(p), 2) == Desktop.GetParent(d.View)) return p;
                    }
            }
            var sample = WindowFromPoint(new Point(400, 400));
            var name = new System.Text.StringBuilder(256);
            GetClassName(sample, name, 256);
            Console.WriteLine("No exposed sample, hit {0} root {1}", name, GetAncestor(sample, 2));
            return null;
        }

        [STAThread]
        static int Main(string[] args)
        {
            try { return Run(args); }
            catch (Exception e) { Console.WriteLine(e); return 5; }
        }

        [DllImport("user32")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        static void Mouse(Editor editor, int msg, int x, int y)
        {
            SendMessage(editor.Handle, msg, new IntPtr(msg == 0x202 ? 0 : 1), new IntPtr((y << 16) | x));
        }

        static void TestEditor()
        {
            var initial = new Rectangle(180, 170, 360, 180);
            Rectangle committed = Rectangle.Empty;
            using (var editor = new Editor(initial, delegate(Rectangle r) { committed = r; return true; }))
            {
                editor.Show();
                Settle();
                Mouse(editor, 0x201, 100, 90);
                Mouse(editor, 0x200, 140, 120);
                Mouse(editor, 0x202, 100, 90);
                if (editor.Location != new Point(220, 200)) throw new Exception("Move failed " + editor.Bounds);
                Mouse(editor, 0x201, 344, 164);
                Mouse(editor, 0x200, 384, 184);
                Mouse(editor, 0x202, 384, 184);
                if (editor.Size != new Size(400, 200)) throw new Exception("Resize failed " + editor.Bounds);
                Mouse(editor, 0x201, 320, 40);
                Mouse(editor, 0x202, 320, 40);
                if (committed != new Rectangle(220, 200, 400, 200)) throw new Exception("Done failed " + committed);
                Console.WriteLine("PASS editor drag, resize and Done via WM_MOUSE messages");
            }
        }

        static int HostTest(bool write)
        {
            var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "probe-state");
            var path = Path.Combine(dir, "clock.layout");
            var store = new LayoutStore(path);
            if (write) store.Save(new Rectangle(180, 170, 360, 180));
            if (write) File.Delete(Path.Combine(dir, "widgets.json"));
            using (var host = new WidgetHost(dir))
            {
                if (host.Session(host.Items[0]).Surface == null) throw new Exception("Clock did not attach");
                if (write)
                {
                    host.Arrange(host.Items[0]);
                    Settle();
                    var editor = host.ActiveEditor;
                    Mouse(editor, 0x201, 100, 90);
                    Mouse(editor, 0x200, 140, 120);
                    Mouse(editor, 0x202, 100, 90);
                    Mouse(editor, 0x201, 344, 164);
                    Mouse(editor, 0x200, 384, 184);
                    Mouse(editor, 0x202, 384, 184);
                    Mouse(editor, 0x201, 320, 40);
                    Mouse(editor, 0x202, 320, 40);
                }
                var process = System.Diagnostics.Process.GetCurrentProcess();
                var cpu = process.TotalProcessorTime;
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (timer.ElapsedMilliseconds < 3200) Settle();
                Edges r;
                var hwnd = host.Session(host.Items[0]).Surface.Handle;
                if (!GetWindowRect(hwnd, out r) || r.Left != 220 || r.Top != 200 ||
                    r.Right != 620 || r.Bottom != 400 || !Desktop.Discover(false).Contains(hwnd))
                    throw new Exception("Unexpected host placement or ordering");
                process.Refresh();
                Console.WriteLine("PASS {0} at 220,200 400x200. WS {1:F1} MiB. CPU {2} ms in {3} ms",
                    write ? "commit" : "restore", process.WorkingSet64 / 1048576.0,
                    (process.TotalProcessorTime - cpu).TotalMilliseconds, timer.ElapsedMilliseconds);
            }
            if (!write) File.Delete(path);
            return 0;
        }

        static int Run(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 1 && args[0] == "--write") return HostTest(true);
            if (args.Length == 1 && args[0] == "--read") return HostTest(false);
            Console.WriteLine("OS {0}, virtual screen {1}", Environment.OSVersion, SystemInformation.VirtualScreen);
            var d = Desktop.Discover(false) ?? Desktop.Discover(true);
            if (d == null) { Console.WriteLine("No supported desktop hierarchy."); return 1; }
            Console.WriteLine("Raised={0} parent={1} view={2} paper={3}", d.Raised, d.Parent, d.View, d.Paper);
            var exposed = Exposed(d);
            if (args.Length == 1 && args[0] == "--inspect") return exposed.HasValue ? 0 : 6;
            Point center = exposed ?? new Point(172, 172);
            var clear = new Point(center.X + 52, center.Y);
            var original = WindowFromPoint(center);
            var before = Pixel(clear);
            Console.WriteLine("Before at center " + Pixel(center));
            using (var window = new Surface(d))
            using (var image = new Bitmap(96, 64))
            {
                using (var g = Graphics.FromImage(image))
                    g.FillEllipse(Brushes.MediumTurquoise, 4, 4, 56, 56);
                window.Present(d, new Point(center.X - 32, center.Y - 32), image);
                Settle();
                Edges rect;
                if (!GetWindowRect(window.Handle, out rect) || rect.Left != center.X - 32 ||
                    rect.Top != center.Y - 32 || rect.Right - rect.Left != 96 || rect.Bottom - rect.Top != 64)
                    return 2;
                Console.WriteLine("PASS desktop child {0}, visible and ordered behind icons", window.Handle);
                if (!exposed.HasValue)
                    Console.WriteLine("SKIP pixel check, desktop covered.");
                else
                {
                    if (WindowFromPoint(center) != original)
                    { Console.WriteLine("SKIP desktop covered during test."); return 6; }
                    Console.WriteLine("Test at {0}: center {1}, clear {2} -> {3}", center, Pixel(center), before, Pixel(clear));
                    if (!Near(Pixel(center), Color.MediumTurquoise) || !Near(Pixel(clear), before)) return 3;
                    using (var g = Graphics.FromImage(image))
                        g.FillEllipse(Brushes.Tomato, 4, 4, 56, 56);
                    window.Draw(image);
                    Settle();
                    if (!Near(Pixel(center), Color.Tomato) || WindowFromPoint(center) != original) return 3;
                    Console.WriteLine("PASS opaque and clear pixels, unchanged hit target");
                }
                using (var cover = new Cover { FormBorderStyle = FormBorderStyle.None,
                    StartPosition = FormStartPosition.Manual, ShowInTaskbar = false,
                    Bounds = new Rectangle(center.X - 40, center.Y - 40, 120, 80), BackColor = Color.SteelBlue })
                {
                    cover.Show();
                    Settle();
                    if (!Desktop.Above(cover.Handle, d.Parent) || !Near(Pixel(center), cover.BackColor))
                    { Console.WriteLine("Cover check failed: " + Pixel(center)); return 4; }
                    Console.WriteLine("PASS normal top-level form covers child");
                }
            }
            TestEditor();
            return exposed.HasValue ? 0 : 6;
        }
    }
}
