using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed class Desktop
    {
        internal readonly IntPtr Parent, View, Paper;
        internal bool Raised { get { return Parent != Paper; } }
        private Desktop(IntPtr parent, IntPtr view, IntPtr paper)
        {
            Parent = parent;
            View = view;
            Paper = paper;
        }

        [DllImport("user32")] static extern IntPtr GetShellWindow();
        [DllImport("user32", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32")] static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg,
            IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        [DllImport("user32")] internal static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32")] internal static extern IntPtr GetParent(IntPtr h);
        [DllImport("user32")] internal static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32")] static extern bool GetClientRect(IntPtr h, out Rectangle client);

        static uint Pid(IntPtr h)
        {
            uint id;
            return GetWindowThreadProcessId(h, out id) == 0 ? 0 : id;
        }

        internal static bool Above(IntPtr first, IntPtr second)
        {
            // GW_HWNDNEXT walks siblings in descending Z order.
            for (int i = 0; i < 512 && first != IntPtr.Zero; i++)
            {
                first = GetWindow(first, 2);
                if (first == second && second != IntPtr.Zero) return true;
            }
            return false;
        }

        static bool CoversDesktop(IntPtr h)
        {
            Rectangle r;
            Size screen = SystemInformation.VirtualScreen.Size;
            return IsWindowVisible(h) && GetClientRect(h, out r)
                && r.Width >= screen.Width && r.Height >= screen.Height;
        }

        internal static Desktop Discover(bool request)
        {
            var progman = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
            uint pid = Pid(progman);
            if (pid == 0 || Pid(GetShellWindow()) != pid) return null;
            if (request)
            {
                // Explorer's undocumented "raise desktop" request. Bound the wait.
                IntPtr result;
                SendMessageTimeout(progman, 0x052C, new IntPtr(13), IntPtr.Zero, 2, 750, out result);
                SendMessageTimeout(progman, 0x052C, new IntPtr(13), new IntPtr(1), 2, 750, out result);
            }
            var view = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if ((GetWindowLong(progman, -20) & 0x00200000) != 0)
            {
                if (Pid(view) != pid || (GetWindowLong(view, -20) & 0x80000) == 0) return null;
                var paper = FindWindowEx(progman, view, "WorkerW", null);
                if (Pid(paper) == pid && CoversDesktop(paper) && Above(view, paper))
                    return new Desktop(progman, view, paper);
                return null;
            }

            // Legacy split desktop. Locate the top-level icon host before looking below it.
            var host = progman;
            while (view == IntPtr.Zero)
            {
                host = FindWindowEx(IntPtr.Zero, host == progman ? IntPtr.Zero : host, "WorkerW", null);
                if (host == IntPtr.Zero) return null;
                if (Pid(host) == pid) view = FindWindowEx(host, IntPtr.Zero, "SHELLDLL_DefView", null);
            }
            var worker = FindWindowEx(IntPtr.Zero, host, "WorkerW", null);
            if (Pid(view) == pid && Pid(worker) == pid && CoversDesktop(worker) && Above(host, worker)
                && FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero)
                return new Desktop(worker, view, worker);
            return null;
        }

        internal bool Contains(IntPtr h)
        {
            return h != IntPtr.Zero && IsWindowVisible(h) && GetParent(h) == Parent &&
                (Raised ? Above(View, h) && Above(h, Paper) : Above(GetParent(View), Paper));
        }
    }
}
