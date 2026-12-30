using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Still
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (var instance = new Mutex(true, @"Local\Still.WidgetManager", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Still.ShowManager"))
            {
                if (!first) { show.Set(); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try
                {
                    using (var app = new WidgetHost(null, show))
                    {
                        app.OpenManager();
                        Application.Run(app);
                    }
                }
                catch (Exception e)
                {
                    MessageBox.Show("Could not open Still.\n" + e.Message, "Still", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }

    internal sealed class TileSession : IDisposable
    {
        internal Widget Item;
        internal Surface Surface;
        internal Rectangle Displayed;
        readonly int period;
        long last = -1;
        internal TileSession(Widget item) { Item = item; period = item.Period; }

        internal Bitmap Render(Size size, bool editing)
        {
            return Faces.Render(Item, size, DateTime.Now, editing);
        }

        internal void Refresh(Desktop desktop, bool check)
        {
            var bounds = Placement.OnScreen(Item.Bounds);
            if (Surface != null && (bounds != Displayed || Surface.Handle == IntPtr.Zero ||
                (check && !desktop.Contains(Surface.Handle)))) Detach();
            var now = DateTime.Now;
            long bucket = period == 0 ? 0 : now.Ticks / TimeSpan.TicksPerSecond / period;
            if (Surface != null && bucket == last) return;
            using (var image = Render(bounds.Size, false))
            {
                if (Surface == null)
                {
                    Surface = new Surface(desktop);
                    Surface.Present(desktop, bounds.Location, image);
                    Displayed = bounds;
                }
                else Surface.Draw(image);
            }
            last = bucket;
        }

        internal void Detach()
        {
            if (Surface != null) Surface.Dispose();
            Surface = null;
        }

        public void Dispose()
        {
            Detach();

        }
    }

    internal sealed class WidgetHost : ApplicationContext
    {
        readonly WidgetStore store;
        readonly EventWaitHandle show;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Icon icon = ClockFace.TrayIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly ToolStripMenuItem arrange = new ToolStripMenuItem("Move or resize");
        readonly ToolStripItem status;
        readonly Dictionary<string, TileSession> sessions = new Dictionary<string, TileSession>();
        internal List<Widget> Items { get; private set; }
        internal Editor ActiveEditor { get; private set; }
        internal Manager Manager { get; private set; }
        internal string Status { get { return status.Text; } }
        Desktop desktop;
        string editingId;
        DateTime nextRequest;
        int ticks;
        bool closing;

        internal WidgetHost(string directory = null, EventWaitHandle show = null)
        {
            this.show = show;
            directory = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Still");
            store = new WidgetStore(Path.Combine(directory, "widgets.json"));
            Items = store.Load(Path.Combine(directory, "clock.layout"));
            tray.Icon = icon;
            tray.Text = "Still • Manage widgets";
            menu.Items.Add("Open Still", null, delegate { OpenManager(); });
            menu.Items.Add(arrange);
            status = menu.Items.Add("Connecting to desktop");
            status.Enabled = false;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit Still", null, delegate { ExitThread(); });
            tray.ContextMenuStrip = menu;
            tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e) {
                if (e.Button == MouseButtons.Left) OpenManager();
            };
            tray.Visible = true;
            timer.Interval = 1000;
            timer.Tick += delegate {
                if (show != null && show.WaitOne(0)) OpenManager();
                RefreshDesktop();
            };
            Reconcile();
            timer.Start();
        }

        internal TileSession Session(Widget w) { return sessions[w.Id]; }

        internal void OpenManager()
        {
            if (Manager == null || Manager.IsDisposed) Manager = new Manager(this);
            if (!Manager.Enabled) return;
            if (ActiveEditor != null) { ActiveEditor.Activate(); return; }
            Manager.Show();
            if (Manager.WindowState == FormWindowState.Minimized) Manager.WindowState = FormWindowState.Normal;
            Manager.Activate();
        }

        void Reconcile()
        {
            foreach (var old in sessions.Values.Where(s => !Items.Contains(s.Item)).ToList())
            {
                sessions.Remove(old.Item.Id);
                old.Dispose();
            }
            while (arrange.DropDownItems.Count > 0) arrange.DropDownItems[0].Dispose();
            foreach (var w in Items)
            {
                if (!sessions.ContainsKey(w.Id)) sessions.Add(w.Id, new TileSession(w));
                var item = w;
                arrange.DropDownItems.Add(w.Name.Replace("&", "&&"), null, delegate { Arrange(item); });
            }
            arrange.Enabled = Items.Count > 0;
            RefreshDesktop();
            if (Manager != null && !Manager.IsDisposed) Manager.Rebuild();
        }

        internal bool Change(Widget original, Widget replacement, bool positioned = false)
        {
            var next = new List<Widget>(Items);
            if (original == null)
            {
                replacement.Id = Guid.NewGuid().ToString("N");
                replacement.Bounds = positioned ? Placement.OnScreen(replacement.Bounds) : Widget.OpenSpot(next, replacement.Bounds.Size);
                next.Add(replacement);
            }
            else if (replacement == null) next.Remove(original);
            else next[next.IndexOf(original)] = replacement;
            try { store.Save(next); }
            catch (Exception e)
            {
                MessageBox.Show("Could not save changes.\n" + e.Message, "Still", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            Items = next;
            Reconcile();
            return true;
        }

        internal void Arrange(Widget item)
        {
            if (ActiveEditor != null) { ActiveEditor.Activate(); return; }
            if (Manager != null && !Manager.IsDisposed && !Manager.Enabled) return;
            bool restore = Manager != null && Manager.Visible;
            if (restore) Manager.Hide();
            var session = sessions[item.Id];
            session.Detach();
            editingId = item.Id;
            ActiveEditor = new Editor(Placement.OnScreen(item.Bounds), delegate(Rectangle bounds) {
                var changed = item.Copy();
                changed.Bounds = bounds;
                return Change(item, changed);
            }, size => session.Render(size, true));
            ActiveEditor.FormClosed += delegate {
                ActiveEditor = null;
                editingId = null;
                if (closing) return;
                RefreshDesktop();
                if (restore) OpenManager();
            };
            ActiveEditor.Show();
        }

        void RefreshDesktop()
        {
            if (closing) return;
            if (ActiveEditor != null) ActiveEditor.RefreshClock();
            bool check = ++ticks % 4 == 0 || desktop == null;
            if (check)
            {
                var current = Desktop.Discover(false);
                if (current == null && Items.Count != 0 && DateTime.UtcNow >= nextRequest)
                {
                    nextRequest = DateTime.UtcNow.AddSeconds(30);
                    current = Desktop.Discover(true);
                }
                if (desktop != null && (current == null || current.Parent != desktop.Parent ||
                    current.View != desktop.View || current.Paper != desktop.Paper))
                    foreach (var s in sessions.Values) s.Detach();
                desktop = current;
            }
            string error = null;
            if (desktop != null)
                foreach (var s in sessions.Values)
                {
                    if (s.Item.Id == editingId) continue;
                    try
                    {
                        s.Refresh(desktop, check);

                    }
                    catch (Exception e) { s.Detach(); error = e.Message; }
                }
            status.Text = error != null ? "Widget unavailable" : desktop == null && Items.Count > 0 ?
                "Waiting for Explorer" : Items.Count + " on desktop";
            status.ToolTipText = error ?? "";
            if (Manager != null && Manager.Visible) Manager.Pulse();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !closing)
            {
                closing = true;
                timer.Dispose();
                if (ActiveEditor != null) ActiveEditor.Dispose();
                if (Manager != null) Manager.Dispose();
                foreach (var s in sessions.Values) s.Dispose();
                tray.Visible = false;
                tray.Dispose();
                menu.Dispose();
                icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
