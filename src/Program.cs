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
        static void Main(string[] args)
        {
            bool startup = args.Length==1 && args[0]=="--startup";
            bool first;
            using (var instance = new Mutex(true, @"Local\WinWid.WidgetManager", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\WinWid.ShowManager"))
            {
                if (!first) { if (!startup) show.Set(); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try
                {
                    using (var app = new WidgetHost(null, show))
                    {
                        if (!startup) app.OpenManager();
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
        string lastCpu;
        internal DesktopButtons Controls;
        internal FileHolder Holder;
        readonly WidgetHost host;
        readonly Action<int> action;
        internal TileSession(Widget item,Action<int> interact,WidgetHost owner) { host=owner; Item = item; period = item.Period; action=interact; }
        internal void Invalidate() { last=-1; }

        internal Bitmap Render(Size size, bool editing)
        {
            return Faces.Render(Item, size, DateTime.Now, editing);
        }

        internal void ScrollTitle()
        {
            if(Surface==null || Surface.Handle==IntPtr.Zero) return;
            // The regular host tick owns placement, player queries and button updates.
            using(var frame=Faces.Render(Item,Displayed.Size,DateTime.Now,false))
                Surface.Draw(frame);
        }

        internal void Refresh(Desktop desktop, bool check)
        {
            var bounds = Surface==null || check ? Placement.OnScreen(Item.Bounds) : Displayed;
            if (Surface != null && (bounds != Displayed || Surface.Handle == IntPtr.Zero ||
                (check && !desktop.Contains(Surface.Handle)))) Detach();
            if(Item.Kind=="media") Playback.Update(0,Item.Variant==3);
            if(Item.TimerFace) Item.TickTimer(Widget.GetTickCount64());
            var now = DateTime.Now;
            long bucket = Item.Animated?Item.AnimationIndex:Item.Kind=="gallery"?Item.SlideIndex(now):
                Item.Kind=="stopwatch"?Item.Elapsed/100:
                Item.Kind=="pomodoro"?Item.Elapsed/1000:
                Item.Kind=="media" && Item.Marquee ? Widget.GetTickCount64()/33 :
                Item.Kind=="media" || period == 0 ? 0 : now.Ticks / TimeSpan.TicksPerSecond / period;
            if(check && Holder!=null) Holder.Place(desktop);
            if (check && Controls!=null) Controls.Place(desktop,bounds,false);
            if (Surface != null && bucket == last) return;
            if(Item.Kind=="cpu") {
                var reading=Engine.Expand("{cpu} {uptime}",now);
                if(Surface!=null && last!=-1 && reading==lastCpu) { last=bucket; return; }
                lastCpu=reading;
            }
            using (var image = Faces.Render(Item,bounds.Size,now,false))
            {
                if (Surface == null)
                {
                    Surface = new Surface(desktop);
                    Surface.Present(desktop, bounds.Location, image);
                    if(Item.Interactive) Controls=new DesktopButtons(desktop,bounds,Item,action);
                    if(Item.Kind=="folder") Holder=new FileHolder(desktop,bounds,Item,host,delegate {
                        if(Surface!=null) using(var frame=Render(bounds.Size,false)) Surface.Draw(frame);
                    });
                    Displayed = bounds;
                }
                else {
                    Surface.Draw(image);
                    if(Controls!=null && last==-1 && (Item.Kind=="media" || Item.Kind=="room" || Item.Kind=="note" || Item.TimerFace)) Controls.Paint(Item);
                }
            }
            last = bucket;
        }

        internal void Detach()
        {
            if(Holder!=null) Holder.Dispose();
            Holder=null;
            Item.Lift=0;
            if(Controls!=null) Controls.Dispose();
            Controls=null;
            if (Surface != null) Surface.Dispose();
            Surface = null;
        }

        public void Dispose()
        {
            Detach();
            Item.ReleaseAnimation();
        }
    }

    internal sealed partial class WidgetHost : ApplicationContext
    {
        readonly WidgetStore store;
        internal readonly DesktopPins Pins;
        internal readonly Updates Releases;
        readonly EventWaitHandle show;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Icon icon = ClockFace.TrayIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly System.Windows.Forms.Timer scroll=new System.Windows.Forms.Timer { Interval=33 };
        readonly System.Windows.Forms.Timer tenths=new System.Windows.Forms.Timer {Interval=100};
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly ToolStripMenuItem all = new ToolStripMenuItem("Arrange all widgets");
        readonly ToolStripMenuItem arrange = new ToolStripMenuItem("Move or resize");
        readonly ToolStripItem status;
        readonly Dictionary<string, TileSession> sessions = new Dictionary<string, TileSession>();
        internal List<Widget> Items { get; private set; }
        internal Editor ActiveEditor { get; private set; }
        internal Manager Manager { get; private set; }
        Desktop desktop;
        string editingId;
        DateTime nextRequest;
        int ticks;
        bool closing;
        bool countersDirty;
        long retrySave;
        string[] syncedFolders;
        long syncTime;

        [System.Runtime.InteropServices.DllImport("user32")] static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Rectangle edges);
        [System.Runtime.InteropServices.DllImport("user32")] static extern bool IsZoomed(IntPtr h);
        long nextCoverage;
        IntPtr previousForeground;
        bool covered;
        // A maximized app can hide the primary desktop while a second display is in use.
        // Keep timers and other monitors live. Only skip decorative animation.
        bool DesktopCovered {
            get {
                long now=Widget.GetTickCount64();
                var window=GetForegroundWindow();
                if(now<nextCoverage && window==previousForeground) return covered;
                nextCoverage=now+350;
                previousForeground=window;
                var area=Screen.PrimaryScreen.WorkingArea;
                Rectangle r;
                covered=window!=IntPtr.Zero && IsZoomed(window) && GetWindowRect(window,out r) &&
                    r.X<=area.Left && r.Y<=area.Top && r.Width>=area.Right && r.Height>=area.Bottom;
                return covered;
            }
        }

        internal WidgetHost(string directory = null, EventWaitHandle show = null)
        {
            this.show = show;
            var desktopPath=directory==null?Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory):null;
            if (directory == null)
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                directory = Path.Combine(root,"WinWid","Data");
                LocalFiles.Protect(directory);
                Diagnostics.Directory=directory;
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
            Pins=new DesktopPins(desktopPath,directory);
            tray.Icon = icon;
            tray.Text = "WinWid • Manage widgets";
            menu.Items.Add("Open WinWid", null, delegate { OpenManager(); });
            all.Click+=delegate { ArrangeAll(); };
            menu.Items.Add(all);
            menu.Items.Add(arrange);
            status = menu.Items.Add("Connecting to desktop");
            status.Enabled = false;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit WinWid", null, delegate { ExitThread(); });
            tray.ContextMenuStrip = menu;
            tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e) {
                if (e.Button == MouseButtons.Left) OpenManager();
            };
            Releases=new Updates(directory,show!=null);
            var update=new ToolStripMenuItem("View update on GitHub",null,delegate {Releases.View();}) {Visible=false};
            menu.Items.Insert(3,update);
            Releases.Changed+=delegate {
                if(closing) return;
                update.Visible=Releases.Available;
                if(Releases.Available) update.Text="View WinWid "+Releases.Latest+" on GitHub";
            };
            Releases.Notice+=delegate {
                if(!closing) tray.ShowBalloonTip(8000,"WinWid "+Releases.Latest+" is available",
                    "Open WinWid settings to see the release and download it.",ToolTipIcon.Info);
            };
            tray.Visible = true;
            QuickPanel.Changed+=ControlsChanged;
            Playback.Changed+=MediaChanged;
            scroll.Tick+=delegate {
                if(closing || ActiveLayout!=null) return;
                bool moving=false;
                foreach(var s in sessions.Values) {
                    if(editingId==s.Item.Id || desktop==null) continue;
                    if((s.Item.Animated || s.Item.Marquee) && DesktopCovered &&
                        Screen.PrimaryScreen.Bounds.Contains(s.Displayed)) {
                        moving=true;
                        continue;
                    }
                    if(s.Item.Animated) {
                        moving=true;
                        try { s.Refresh(desktop,false); } catch(Exception ex) { Diagnostics.Warn("frame",ex);s.Detach(); }
                        continue;
                    }
                    if(s.Item.Kind!="media" || !s.Item.Marquee) continue;
                    moving=true;
                    try {s.ScrollTitle();} catch(Exception ex) {Diagnostics.Warn("scroll",ex);s.Detach();}
                }
                if(Manager!=null && Manager.Visible) Manager.AnimateMedia();
                if(!moving && (Manager==null || !Manager.Visible || !Manager.HasMarquee)) scroll.Stop();
            };
            tenths.Tick+=delegate {
                if(desktop==null || closing || ActiveLayout!=null) return;
                foreach(var s in sessions.Values) {
                    if(s.Item.Kind!="stopwatch" || !s.Item.Running || s.Item.Id==editingId) continue;
                    try { s.Refresh(desktop,false); } catch(Exception ex) { Diagnostics.Warn("frame",ex);s.Detach(); }
                }
                AdjustTimer();
            };
            timer.Interval = 1000;
            timer.Tick += delegate {
                FlushCounters();
                Releases.Tick();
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
            if(ActiveLayout!=null || ActiveEditor!=null) throw new InvalidOperationException("Finish positioning your widget first.");
            string backup=Path.Combine(Path.GetDirectoryName(store.FileName),"Backups",
                "before-restore-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".winwid-backup");
            WidgetStore.ExportWorkspace(backup,Catalog);
            store.Save(state);
            Items=state.Items;
            Saved();
            Reconcile();
        }

        // Work on a snapshot so an invalid name or failed write leaves the gallery intact.
        internal void EditLibrary(string oldCategory, string category, Widget original, Widget design,int icon=-1)
        {
            var next = new Workspace { Wallpaper=Catalog.Wallpaper, FitNexus=Catalog.FitNexus, Items=Items, Categories=new List<string>(Catalog.Categories),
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
                if(copy.Kind=="folder") copy.Content="";
                copy.Pack=category;
                copy.X=copy.Y=0;
                next.Library.Add(copy);
            }
            store.Save(next); Saved();
        }

        internal void OpenManager()
        {
            if(ActiveLayout!=null) { ActiveLayout.ReturnToLayout(); return; }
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
                if (!sessions.ContainsKey(w.Id)) sessions.Add(w.Id, new TileSession(w,i=>Interact(item,i),this));
                arrange.DropDownItems.Add(w.Name.Replace("&", "&&"), null, delegate { Arrange(item); });
            }
            SyncPins();
            UpdateObstacles();
            AdjustTimer();
            all.Enabled = arrange.Enabled = Items.Count > 0;
            RefreshDesktop();
            if (Manager != null && !Manager.IsDisposed) Manager.Rebuild();
        }

        void AdjustTimer() { tenths.Enabled=Items.Any(w=>w.Kind=="stopwatch" && w.Running); }

        void FlushCounters()
        {
            if(!countersDirty || (!closing && retrySave>Widget.GetTickCount64())) return;
            try { store.Save(Items); Saved(); }
            catch(Exception e) {
                Diagnostics.Warn("save counters",e);
                bool first=retrySave==0;
                retrySave=Widget.GetTickCount64()+30000;
                if(first || closing) Ui.Alert(e);
            }
        }

        void Saved()
        {
            countersDirty=false;
            retrySave=0;
        }

        void ControlsChanged()
        {
            if(closing || ActiveLayout!=null) return;
            foreach(var item in Items.Where(w=>w.Kind=="controls")) Redraw(item);
        }
        void MediaChanged()
        {
            if(closing || ActiveLayout!=null) return;
            foreach(var item in Items.Where(w=>w.Kind=="media")) Redraw(item);
        }

        void Redraw(Widget item)
        {
            var session=Session(item);
            session.Invalidate();
            if(desktop!=null && editingId!=item.Id) {
                try {session.Refresh(desktop,false);}
                catch(Exception ex) {Diagnostics.Warn("redraw",ex);session.Detach();}
            }
            if(Manager!=null && Manager.Visible) Manager.RefreshPreview(item);
            if(item.Marquee) scroll.Start();
        }

        void SyncPins()
        {
            var folders=Items.Where(w=>w.Kind=="folder").Select(w=>w.Content).ToArray();
            long now=Widget.GetTickCount64();
            if(syncedFolders!=null && now-syncTime<30000 && syncedFolders.SequenceEqual(folders)) return;
            syncedFolders=null;
            if(Pins.Sync(Items)) {syncedFolders=folders;syncTime=now;}
            else tray.ShowBalloonTip(5000,"WinWid","Windows could not update the visibility of some desktop items.",ToolTipIcon.Warning);
        }
        internal void SavePins(Widget item,string content,string name)
        {
            if(closing || !Items.Contains(item) || ActiveLayout!=null || ActiveEditor!=null || (Manager!=null && !Manager.Enabled))
                throw new InvalidOperationException("Finish editing your desktop before changing pinned files.");
            string previous=item.Content,oldName=item.Name;
            item.Content=content;
            item.Name=name;
            try {store.Save(Items);Saved();}
            catch {item.Content=previous;item.Name=oldName;throw;}
            if(oldName!=name) Reconcile();
            else SyncPins();
            Redraw(item);
        }

        bool handlingNote;
        internal void Interact(Widget item,int button)
        {
            if(closing || ActiveLayout!=null || button<0 || !item.Interactive || !Items.Contains(item)) return;
            if(item.Kind=="controls" || item.Kind=="charge") {
                QuickPanel.Activate(item.Kind=="charge"?4:button);
                return;
            }
            if(item.Kind=="note") {
                if(handlingNote || ActiveEditor!=null || (Manager!=null && !Manager.Enabled)) return;
                if(button==Faces.PreviousPage || button==Faces.NextPage) {
                    item.NotePage=Math.Max(0,Math.Min(item.LastNotePage,item.NoteStart/Faces.Rows(item)+(button==Faces.NextPage?1:-1)));
                    Redraw(item);
                    return;
                }
                if(button>item.Lines.Length) return;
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
            if(ActiveLayout!=null) return false;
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
            try { store.Save(next); Saved(); }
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
            if(ActiveLayout!=null) { ActiveLayout.ReturnToLayout(); return; }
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
            if (closing || ActiveLayout!=null) return;
            if (ActiveEditor != null) ActiveEditor.RefreshClock();
            bool check = ++ticks % 4 == 0 || desktop == null;
            if (check)
            {
                var current = Desktop.Discover(false);
                if (current == null && (Items.Count != 0 || Catalog.Wallpaper!=0) && DateTime.UtcNow >= nextRequest)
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
            try { RefreshWallpaper(check); }
            catch(Exception ex) { Diagnostics.Warn("wallpaper",ex);StopWallpaper(); error=ex.Message; }
            if (desktop != null)
                foreach (var s in sessions.Values)
                {
                    if (s.Item.Id == editingId) continue;
                    try
                    {
                        s.Refresh(desktop, check);

                    }
                    catch (Exception e) { Diagnostics.Warn("surface",e);s.Detach(); error = e.Message; }
                }
            status.Text = error != null ? "Widget unavailable" : desktop == null && Items.Count > 0 ?
                "Waiting for Explorer" : Items.Count + " on desktop";
            status.ToolTipText = error ?? "";
            if (Manager != null && Manager.Visible) Manager.Pulse();
            scroll.Enabled=Items.Any(w=>w.Marquee || w.Animated) || (Manager!=null && Manager.Visible && Manager.HasMarquee);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !closing)
            {
                closing = true;
                QuickPanel.Changed-=ControlsChanged;
                Playback.Changed-=MediaChanged;
                foreach(var item in Items.Where(w=>w.TimerFace && w.Running)) {
                    item.TickTimer(Widget.GetTickCount64());
                    countersDirty=true;
                }
                FlushCounters();
                StopWallpaper();
                Pins.Dispose();
                scroll.Dispose();
                tenths.Dispose();
                timer.Dispose();
                if (ActiveLayout != null) ActiveLayout.Dispose();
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
