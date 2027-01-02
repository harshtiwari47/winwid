using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed class Surface : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct Blend { public byte Operation, Flags, Alpha, Format; }
        [DllImport("user32", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr target, IntPtr destination, ref Size size,
            IntPtr source, ref Point origin, uint key, ref Blend blend, uint flags);
        [DllImport("user32", SetLastError = true)]
        static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
        [DllImport("user32")] static extern bool ScreenToClient(IntPtr h, ref Point p);
        [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr h);
        [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc, IntPtr bitmap);
        [DllImport("gdi32")] static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);

        Composition composition;
        internal Composition Presenter { get {return composition;} }
        internal Surface(Desktop desktop)
        {
            CreateHandle(new CreateParams {
                Parent = desktop.Parent,
                Style = 0x40000000, // WS_CHILD
                ExStyle = 0x08000020 | (desktop.Raised ? 0x00200000 : 0x80000)
            });
        }

        internal static void PaintBitmap(IntPtr h, Bitmap image)
        {
            var size = image.Size;
            var origin = Point.Empty;
            var blend = new Blend { Alpha = 255, Format = 1 };
            var bitmap = image.GetHbitmap(Color.FromArgb(0));
            var dc = CreateCompatibleDC(IntPtr.Zero);
            var old = SelectObject(dc, bitmap);
            try
            {
                if (old == IntPtr.Zero || !UpdateLayeredWindow(h, IntPtr.Zero, IntPtr.Zero, ref size,
                        dc, ref origin, 0, ref blend, 2))
                    throw new Win32Exception();
            }
            finally
            {
                SelectObject(dc, old);
                DeleteDC(dc);
                DeleteObject(bitmap);
            }
        }

        internal void Present(Desktop desktop, Point screen, Bitmap image, bool behindWidgets=false)
        {
            var after = desktop.Raised ? desktop.View : IntPtr.Zero;
            if(behindWidgets) {
                // The slot immediately above Explorer's wallpaper is below every widget.
                after=desktop.Raised?Desktop.GetWindow(desktop.Paper,3):new IntPtr(1);
                if(after==Handle) after=Desktop.GetWindow(Handle,3);
            }
            if (!ScreenToClient(desktop.Parent, ref screen) ||
                !SetWindowPos(Handle, after, screen.X, screen.Y, image.Width, image.Height, 0x50))
                throw new Win32Exception();
            if (desktop.Raised) composition = new Composition(Handle, image.Size);
            Draw(image);
            if (!desktop.Contains(Handle)) throw new InvalidOperationException("Desktop order check failed.");
        }

        internal void Draw(Bitmap image)
        {
            if (composition != null) composition.Draw(image);
            else PaintBitmap(Handle, image);
        }

        public void Dispose()
        {
            if (composition != null) composition.Dispose();
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
