using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace WinWid
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (var instance = new Mutex(true, @"Local\WinWid.WidgetManager", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\WinWid.ShowManager"))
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
                    MessageBox.Show("Could not open WinWid.\n" + e.Message, "WinWid", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
        internal DesktopButtons Controls;
        readonly Action<int> action;
        internal TileSession(Widget item,Action<int> interact) { Item = item; period = item.Period; action=interact; }
        internal void Invalidate() { last=-1; }

        internal Bitmap Render(Size size, bool editing)
        {
            return Faces.Render(Item, size, DateTime.Now, editing);
        }

        internal void ScrollTitle()
        {
            if(Surface==null || Surface.Handle==IntPtr.Zero) return;
            // The regular host tick owns placement, player queries and button updates.
            using(var frame=Faces.Render(Item,Displayed.Size,DateTime.Now,false,true))
                Surface.Draw(frame);
        }

        internal void Refresh(Desktop desktop, bool check)
        {
            var bounds = Placement.OnScreen(Item.Bounds);
            if (Surface != null && (bounds != Displayed || Surface.Handle == IntPtr.Zero ||
                (check && !desktop.Contains(Surface.Handle)))) Detach();
            if(Item.Kind=="media") Playback.Update(0,Item.Variant==3);
            if(Item.TimerFace) Item.TickTimer(Widget.GetTickCount64());
            var now = DateTime.Now;
            long bucket = Item.Kind=="gallery"?Item.SlideIndex(now):
                Item.Kind=="stopwatch"?Item.Elapsed/100:
                Item.Kind=="pomodoro"?Item.Elapsed/1000:
                Item.Kind=="media" && Item.Marquee ? Widget.GetTickCount64()/33 :
                Item.Kind=="media" || period == 0 ? 0 : now.Ticks / TimeSpan.TicksPerSecond / period;
            if (Surface != null && bucket == last) return;
            using (var image = Faces.Render(Item,bounds.Size,now,false,Item.Interactive))
            {
                if (Surface == null)
                {
                    Surface = new Surface(desktop);
                    Surface.Present(desktop, bounds.Location, image);
                    if(Item.Interactive) Controls=new DesktopButtons(desktop,bounds,Item,action);
                    Displayed = bounds;
                }
                else {
                    Surface.Draw(image);
                    if(Controls!=null && last==-1 && (Item.Kind=="media" || Item.Kind=="room" || Item.TimerFace)) Controls.Paint(Item);
                }
            }
            last = bucket;
        }

        internal void Detach()
        {
            if(Controls!=null) Controls.Dispose();
            Controls=null;
            if (Surface != null) Surface.Dispose();
            Surface = null;
        }

        public void Dispose()
        {
            Detach();

        }
    }

    internal sealed partial class WidgetHost : ApplicationContext
    {
        readonly WidgetStore store;
        readonly EventWaitHandle show;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Icon icon = ClockFace.TrayIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly System.Windows.Forms.Timer scroll=new System.Windows.Forms.Timer { Interval=33 };
        readonly System.Windows.Forms.Timer tenths=new System.Windows.Forms.Timer {Interval=100};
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
        bool countersDirty;

        internal WidgetHost(string directory = null, EventWaitHandle show = null)
        {
            this.show = show;
            if (directory == null)
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                directory = Path.Combine(root,"WinWid","Data");
                string old = Path.Combine(root,"Still");
                if (!File.Exists(Path.Combine(directory,"widgets.json")) &&
                    (File.Exists(Path.Combine(old,"widgets.json")) || File.Exists(Path.Combine(old,"clock.layout"))))
                {
                    var previous = new WidgetStore(Path.Combine(old,"widgets.json"));
                    previous.Load(Path.Combine(old,"clock.layout"));
                    new WidgetStore(Path.Combine(directory,"widgets.json")).Save(previous.State);
                }
            }
            store = new WidgetStore(Path.Combine(directory, "widgets.json"));
            Items = store.Load(Path.Combine(directory, "clock.layout"));
            tray.Icon = icon;
            tray.Text = "WinWid • Manage widgets";
            menu.Items.Add("Open WinWid", null, delegate { OpenManager(); });
            menu.Items.Add(arrange);
            status = menu.Items.Add("Connecting to desktop");
            status.Enabled = false;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit WinWid", null, delegate { ExitThread(); });
            tray.ContextMenuStrip = menu;
            tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e) {
                if (e.Button == MouseButtons.Left) OpenManager();
            };
            tray.Visible = true;
            Playback.Changed+=MediaChanged;
            scroll.Tick+=delegate {
                if(closing) return;
                bool moving=false;
                foreach(var s in sessions.Values) {
                    if(s.Item.Kind!="media" || !s.Item.Marquee || editingId==s.Item.Id || desktop==null) continue;
                    moving=true;
                    try {s.ScrollTitle();} catch(Exception) {s.Detach();}
                }
                if(Manager!=null && Manager.Visible) Manager.AnimateMedia();
                if(!moving && (Manager==null || !Manager.Visible)) scroll.Stop();
            };
            tenths.Tick+=delegate {
                if(desktop==null || closing) return;
                foreach(var s in sessions.Values) {
                    if(s.Item.Kind!="stopwatch" || !s.Item.Running || s.Item.Id==editingId) continue;
                    try { s.Refresh(desktop,false); } catch(Exception) { s.Detach(); }
                }
                AdjustTimer();
            };
            timer.Interval = 1000;
            timer.Tick += delegate {
                FlushCounters();
                if (show != null && show.WaitOne(0)) OpenManager();
                RefreshDesktop();
            };
            Reconcile();
            timer.Start();
        }

        internal TileSession Session(Widget w) { return sessions[w.Id]; }
        internal Workspace Catalog { get { return store.State; } }

        internal void RestoreWorkspace(Workspace state)
        {
            if(ActiveEditor!=null) throw new InvalidOperationException("Finish positioning your widget first.");
            string backup=Path.Combine(Path.GetDirectoryName(store.FileName),"Backups",
                "before-restore-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".winwid-backup");
            WidgetStore.ExportWorkspace(backup,Catalog);
            store.Save(state);
            Items=state.Items;
            countersDirty=false;
            Reconcile();
        }

        // Work on a snapshot so an invalid name or failed write leaves the gallery intact.
        internal void EditLibrary(string oldCategory, string category, Widget original, Widget design,int icon=-1)
        {
            var next = new Workspace { Items=Items, Categories=new List<string>(Catalog.Categories),
                CategoryIcons=new List<int>(Catalog.CategoryIcons),
                Library=Catalog.Library.Select(w=>w.Copy()).ToList() };
            if (oldCategory!=null)
            {
                int i=next.Categories.IndexOf(oldCategory);
                if (i<0) throw new InvalidDataException("Category no longer exists.");
                if (category==null) {
                    next.Categories.RemoveAt(i);
                    next.CategoryIcons.RemoveAt(i);
                    next.Library.RemoveAll(w=>w.Pack==oldCategory);
                } else {
                    next.Categories[i]=category;
                    foreach (var w in next.Library.Where(w=>w.Pack==oldCategory)) w.Pack=category;
                }
            }
            else if (category!=null && !next.Categories.Contains(category)) {
                next.Categories.Add(category);
                next.CategoryIcons.Add(0);
            }
            if(category!=null && icon>=0) next.CategoryIcons[next.Categories.IndexOf(category)]=icon;
            if (original!=null) next.Library.RemoveAll(w=>w.Id==original.Id);
            if (design!=null)
            {
                var copy=design.Copy();
                copy.Id=Guid.NewGuid().ToString("N");
                copy.Pack=category;
                copy.X=copy.Y=0;
                next.Library.Add(copy);
            }
            store.Save(next);
        }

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
                var item = w;
                if (!sessions.ContainsKey(w.Id)) sessions.Add(w.Id, new TileSession(w,i=>Interact(item,i)));
                arrange.DropDownItems.Add(w.Name.Replace("&", "&&"), null, delegate { Arrange(item); });
            }
            AdjustTimer();
            arrange.Enabled = Items.Count > 0;
            RefreshDesktop();
            if (Manager != null && !Manager.IsDisposed) Manager.Rebuild();
        }

        void AdjustTimer() { tenths.Enabled=Items.Any(w=>w.Kind=="stopwatch" && w.Running); }

        void FlushCounters()
        {
            if(!countersDirty) return;
            countersDirty=false;
            try { store.Save(Items); }
            catch(Exception e) { Ui.Alert(e); }
        }

        void MediaChanged()
        {
            if(closing) return;
            foreach(var item in Items.Where(w=>w.Kind=="media")) Redraw(item);
        }

        void Redraw(Widget item)
        {
            var session=Session(item);
            session.Invalidate();
            if(desktop!=null && editingId!=item.Id) {
                try {session.Refresh(desktop,false);}
                catch(Exception) {session.Detach();}
            }
            if(Manager!=null && Manager.Visible) Manager.RefreshPreview(item);
            if(item.Marquee) scroll.Start();
        }

        bool handlingNote;
        internal void Interact(Widget item,int button)
        {
            if(closing || button<0 || !item.Interactive || !Items.Contains(item)) return;
            if(item.Kind=="note") {
                if(handlingNote || button>item.Lines.Length || ActiveEditor!=null || (Manager!=null && !Manager.Enabled)) return;
                var draft=item.Copy();
                handlingNote=true;
                try {
                    using(var dialog=new NoteItems(draft,button-1))
                        if(dialog.ShowDialog()==DialogResult.OK && Items.Contains(item)) Change(item,draft);
                } finally { handlingNote=false; }
                return;
            }
            if(button>2) return;
            if(item.Kind=="media") {
                byte command=Playback.Command(button);
                if(command!=0) Playback.Update(command);
                return;
            }
            if(item.Kind=="pet" || item.Kind=="room") item.PersonalAction(button);
            else if(item.TimerFace) { item.TimerAction(button,Widget.GetTickCount64()); AdjustTimer(); }
            else {
                int value=button==1?0:item.Count+button-1;
                item.Count=item.Kind=="water"?Math.Max(0,Math.Min(8,value)):Math.Max(-999999,Math.Min(999999,value));
            }
            countersDirty=true;
            Redraw(item);
        }

        internal bool Change(Widget original, Widget replacement, bool positioned = false)
        {
            var next = new List<Widget>(Items);
            if (original == null)
            {
                replacement.Pack="";
                replacement.SlideStart=default(DateTime);
                replacement.Id = Guid.NewGuid().ToString("N");
                replacement.Bounds = positioned ? Placement.OnScreen(replacement.Bounds) : Widget.OpenSpot(next, replacement.Bounds.Size);
                next.Add(replacement);
            }
            else if (replacement == null) next.Remove(original);
            else next[next.IndexOf(original)] = replacement;
            try { store.Save(next); }
            catch (Exception e)
            {
                MessageBox.Show("Could not save changes.\n" + e.Message, "WinWid", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            scroll.Enabled=Items.Any(w=>w.Marquee) || (Manager!=null && Manager.Visible && Manager.HasMarquee);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !closing)
            {
                closing = true;
                Playback.Changed-=MediaChanged;
                foreach(var item in Items.Where(w=>w.TimerFace && w.Running)) {
                    item.TickTimer(Widget.GetTickCount64());
                    countersDirty=true;
                }
                FlushCounters();
                scroll.Dispose();
                tenths.Dispose();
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
