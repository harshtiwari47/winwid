using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Still
{
    // Rust owns the per-window swap chain and the shared UI-thread graphics device.
    internal sealed class Composition : IDisposable
    {
        [DllImport(Engine.Library, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr still_attach(IntPtr window, int width, int height);
        [DllImport(Engine.Library, CallingConvention = CallingConvention.Cdecl)]
        static extern int still_draw(IntPtr layer, IntPtr pixels, int width, int height, int stride);
        [DllImport(Engine.Library, CallingConvention = CallingConvention.Cdecl)]
        static extern void still_detach(IntPtr layer);

        IntPtr handle;

        internal Composition(IntPtr window, Size size)
        {
            handle = still_attach(window, size.Width, size.Height);
            if (handle == IntPtr.Zero) throw new InvalidOperationException("Could not attach the graphics layer.");
        }

        internal void Draw(Bitmap frame)
        {
            var data = frame.LockBits(new Rectangle(Point.Empty,frame.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.ThrowExceptionForHR(still_draw(handle,data.Scan0,frame.Width,frame.Height,data.Stride)); }
            finally { frame.UnlockBits(data); }
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero) still_detach(handle);
            handle = IntPtr.Zero;
        }
    }
}
