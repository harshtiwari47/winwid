using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WinWid
{
    // Rust owns the per-window swap chain and the shared UI-thread graphics device.
    internal sealed class Composition : IDisposable
    {
        [DllImport(Engine.Library, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr winwid_attach(IntPtr window, int width, int height);
        [DllImport(Engine.Library, CallingConvention = CallingConvention.Cdecl)]
        static extern int winwid_draw(IntPtr layer, IntPtr pixels, int width, int height, int stride);
        [DllImport(Engine.Library, CallingConvention = CallingConvention.Cdecl)]
        static extern void winwid_detach(IntPtr layer);

        [DllImport(Engine.Library,CallingConvention=CallingConvention.Cdecl)]
        static extern int winwid_sprite(IntPtr handle, SpriteGeometry geo, IntPtr data,int stride);
        [DllImport(Engine.Library,CallingConvention=CallingConvention.Cdecl)]
        static extern int winwid_pointer(IntPtr handle,int x,int y);

        IntPtr handle;
        internal void Attach(SpriteGeometry geo,Bitmap pixels)
        {
            if(geo.Width!=pixels.Width || geo.Height!=pixels.Height) throw new ArgumentException("Sprite dimensions must match.");
            var data=pixels.LockBits(new Rectangle(Point.Empty,pixels.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try { Marshal.ThrowExceptionForHR(winwid_sprite(handle,geo,data.Scan0,data.Stride)); }
            finally { pixels.UnlockBits(data); }
        }
        internal void Move(Point p) { Marshal.ThrowExceptionForHR(winwid_pointer(handle,p.X,p.Y)); }

        internal Composition(IntPtr window, Size size)
        {
            Engine.EnsureLoaded();
            handle = winwid_attach(window, size.Width, size.Height);
            if (handle == IntPtr.Zero) throw new InvalidOperationException("Could not attach the graphics layer.");
        }

        internal void Draw(Bitmap frame)
        {
            var data = frame.LockBits(new Rectangle(Point.Empty,frame.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.ThrowExceptionForHR(winwid_draw(handle,data.Scan0,frame.Width,frame.Height,data.Stride)); }
            finally { frame.UnlockBits(data); }
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero) winwid_detach(handle);
            handle = IntPtr.Zero;
        }
    }
}
