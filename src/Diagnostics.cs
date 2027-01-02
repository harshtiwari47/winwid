using System;
using System.IO;
using System.Text;

namespace WinWid
{
    internal static class Diagnostics
    {
        internal static string Directory;
        static long retry;
        // Keep only the last failure and omit messages that may include paths or widget text.
        internal static void Warn(string operation,Exception error)
        {
            string details=DateTime.UtcNow.ToString("o")+" "+operation+" "+error.GetType().Name+" "+error.HResult.ToString("X8");
            System.Diagnostics.Trace.WriteLine(details);
            long now=Widget.GetTickCount64();
            if(Directory==null || retry>now) return;
            retry=now+60000;
            try {
                var bytes=Encoding.UTF8.GetBytes(details);
                LocalFiles.Write(Path.Combine(Directory,"last-error.log"),s=>s.Write(bytes,0,bytes.Length));
            } catch(Exception e) { System.Diagnostics.Trace.WriteLine(e.GetType().Name); }
        }
    }
}
