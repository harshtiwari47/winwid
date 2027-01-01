using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed partial class Manager : Form
    {
        readonly WidgetHost host;
        readonly GalleryPanel grid = new GalleryPanel();
        readonly ActionButton galleryTab, desktopTab, create, import, categoryMenu, addCategory, settings;
        readonly Label heading, hint, status;
        readonly TextBox search;
        bool onDesktop;
        static readonly string[] KindOrder=new[]{"media","counter","water","stopwatch","pomodoro","gallery","room","pet","dial","clock","calendar","countdown","analog","week","world","note","photo","day","year","text","cpu","memory","battery"};
        readonly Widget[] gallery=Widget.Gallery().OrderBy(w=>Array.IndexOf(Widget.Packs,w.Label))
            .ThenBy(w=>Array.IndexOf(KindOrder,w.Kind)).ToArray();
        readonly Icon brand = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? ClockFace.TrayIcon();

        internal Manager(WidgetHost host)
        {
            this.host = host;
            Text = "WinWid   •   Widget manager";
            Icon = brand;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Ui.Canvas;
            StartPosition = FormStartPosition.CenterScreen;
            Font = Ui.Font(14);
            ClientSize = new Size(1190, Math.Min(804, Screen.PrimaryScreen.WorkingArea.Height - 56));
            MinimumSize = new Size(850, 580);
            Ui.Label(this, "WinWid", 74, 13, 128, 45, 25, true);
            galleryTab = Ui.Button(this, "Gallery", 222, 0, 92, 73, delegate { ShowPage(false); });
            desktopTab = Ui.Button(this, "On desktop", 322, 0, 145, 73, delegate { ShowPage(true); });
            galleryTab.Tab = desktopTab.Tab = true;
            create = Ui.Button(this, "Create widget", 0, 16, 155, 41, delegate { Configure(null, null); });
            create.Filled = true;
            create.Glyph="plus";
            import = Ui.Button(this, "Import", 0, 16, 107, 41, Import);
            import.Glyph="import";
            settings=Ui.Button(this,"Settings",0,16,117,41,OpenSettings);
            settings.Glyph="settings";
            settings.AccessibleName="Settings";
            galleryTab.Glyph="gallery";
            desktopTab.Glyph="move";
            Controls.Add(collections);
            addCategory=Ui.Button(this,"New category",0,98,151,39,delegate { CategoryDialog(null,null,null,this); });
            addCategory.AccessibleName="＋  New category";
            addCategory.Glyph="folder";
            categoryMenu=Ui.Button(this,"•••",0,98,42,39,CategoryOptions);
            categoryMenu.AccessibleName="Category options";
            heading = Ui.Label(this, "", 33, 91, 390, 50, 30, true);
            search = new TextBox { BorderStyle = BorderStyle.None, Font = Ui.Font(14),
                BackColor = Ui.Canvas, Width = 175, AccessibleName = "Search widgets" };
            search.HandleCreated += delegate { SendMessage(search.Handle, 0x1501, new IntPtr(1), "Search widgets"); };
            search.TextChanged += delegate { BindItems(); };
            grid.Activate+=ActivateCard;
            Controls.Add(search);
            Controls.Add(grid);
            hint = Ui.Label(this, "", 34, 0, 560, 32, 13);
            hint.ForeColor = Ui.Muted;
            status = Ui.Label(this, "", 0, 0, 185, 32, 13, true);
            status.TextAlign = ContentAlignment.MiddleRight;
            Resize += delegate { LayoutContent(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            };
            ShowPage(false);
        }

        [System.Runtime.InteropServices.DllImport("user32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, string l);

        protected override void Dispose(bool disposing)
        {
            if (disposing) brand.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Icons.Draw(g,"gallery",33,18,36,Ui.Ink);
            using (var pen = new Pen(Ui.Border)) {
                g.DrawLine(pen,0,73,Width,73);
                g.DrawLine(pen,0,ClientSize.Height-45,Width,ClientSize.Height-45);
                using (var outline = ClockFace.Rounded(new Rectangle(search.Left-38,98,225,39),10)) g.DrawPath(pen,outline);
            }
            using (var pen = new Pen(Ui.Muted, 1.6f)) {
                g.DrawEllipse(pen,search.Left-25,110,11,11);
                g.DrawLine(pen,search.Left-15,120,search.Left-10,125);
            }
        }

        void LayoutContent()
        {
            if (ClientSize.Width < 100 || ClientSize.Height < 200) return;
            int inset=ClientSize.Width<902?18:0;
            galleryTab.Left=222-inset; desktopTab.Left=322-inset;
            create.Left = ClientSize.Width - create.Width - (inset>0?10:36);
            settings.Width=ClientSize.Width<925?44:117;
            settings.Text=settings.Width==44?"":"Settings";
            settings.Left=create.Left-settings.Width-10;
            import.Width=ClientSize.Width<855?44:107;
            import.Text=import.Width==44?"":"Import";
            import.AccessibleName="Import";
            import.Left=settings.Left-import.Width-10;
            search.Location = new Point(ClientSize.Width - 223, 108);
            int left=34;
            collections.Visible=addCategory.Visible=!onDesktop;
            collections.Bounds=new Rectangle(left,151,ClientSize.Width-2*left,46);
            heading.Left=left-4;
            addCategory.Left=search.Left-202;
            categoryMenu.Left=addCategory.Left-52;
            heading.Width=categoryMenu.Left-left-8;
            int top=onDesktop?155:217;
            grid.Bounds = new Rectangle(left,top,ClientSize.Width-left-30,ClientSize.Height-top-51);
            status.Location = new Point(ClientSize.Width-221,ClientSize.Height-39);
            hint.Left=left-2;
            hint.Width = ClientSize.Width-left-230;
            hint.Top = status.Top;
            Rebuild();
            Invalidate();
        }

        internal void RefreshPreview(Widget item)
        {
            if(onDesktop) grid.RefreshItem(item);
        }

        internal void ShowPage(bool desktop)
        {
            onDesktop = desktop;
            search.Clear();
            galleryTab.Selected = !desktop;
            desktopTab.Selected = desktop;
            heading.Text = desktop ? "On desktop" : "Widget gallery";
            galleryTab.Invalidate();
            desktopTab.Invalidate();
            LayoutContent();
        }

        internal bool HasMarquee { get {return WindowState!=FormWindowState.Minimized && grid.HasMarquee;} }
        internal void AnimateMedia()
        {
            if(WindowState!=FormWindowState.Minimized) grid.Pulse(true);
        }

        internal void Pulse()
        {
            if(WindowState==FormWindowState.Minimized) return;
            status.Text=host.Status;
            grid.Pulse(false);
        }

        internal static Color Tint(string kind)
        {
            switch (kind) {
                case "stopwatch": return Faces.Hex("DADFF6");
                case "pomodoro": return Faces.Hex("F6DBD2");
                case "gallery": return Faces.Hex("E8E3D7");
                case "dial": return Faces.Hex("C9CFDD");
                case "room": return Faces.Hex("D2E6FA");
                case "pet": return Faces.Hex("F7D8EE");
                case "media": return Faces.Hex("CADDE1");
                case "counter": return Faces.Hex("E1D9FC");
                case "water": return Faces.Hex("CFEBF7");
                case "cpu": return Faces.Hex("CBDFF0");
                case "battery": return Faces.Hex("D4E9DB");
                case "photo": return Faces.Hex("D1E5EE");
                case "world": return Faces.Hex("D8DCE6");
                case "analog": return Faces.Hex("E8DFD5");
                case "day": return Faces.Hex("F6DFCF");
                case "week": return Faces.Hex("DFEAE3");
                case "clock": return Faces.Hex("D8DEEB");
                case "calendar": return Faces.Hex("F0DCD2");
                case "note": return Faces.Hex("EBE6D7");
                case "countdown": return Faces.Hex("DEDAEF");
                case "year": return Faces.Hex("D1E4DC");
                default: return Faces.Hex("E9DDE7");
            }
        }

        internal void Rebuild()
        {
            if (grid.Width < 100 || IsDisposed) return;
            desktopTab.Text = "On desktop   " + host.Items.Count;
            if(!onDesktop) CollectionStrip();
            categoryMenu.Visible=!onDesktop && custom;
            heading.Text=onDesktop?"On desktop":selected==Widget.Packs[0]?"Widget gallery":selected;
            BindItems();
        }

        void BindItems()
        {
            if(grid.Width<100 || IsDisposed) return;
            grid.SuspendLayout();
            while(grid.Controls.Count>0) grid.Controls[0].Dispose();
            var catalog=gallery.Concat(host.Catalog.Library);
            var source = onDesktop ? host.Items.ToArray() :
                catalog.Where(w=>selected==Widget.Packs[0] || (w.Label==selected && custom==!string.IsNullOrEmpty(w.Pack))).ToArray();
            string query=search.Text.Trim();
            var items=query.Length==0?source:source.Where(w=>
                (w.Name+" "+w.Category+" "+w.Label).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();
            grid.Bind(items,onDesktop);
            if (items.Length == 0)
            {
                bool empty=source.Length==0;
                Ui.Label(grid,!empty?"No matching widgets.":onDesktop?"Your desktop is clear.":"No designs saved here yet.",0,35,grid.Width,45,22,true);
                if(empty && !onDesktop)
                    Ui.Label(grid,"Create a widget and choose Save to category to keep it here.",0,80,grid.Width,32,14).ForeColor=Ui.Muted;
                Ui.Button(grid,!empty?"Clear search":onDesktop?"Browse gallery":"Create widget",0,128,165,42,
                    delegate { if(!empty) search.Clear(); else if(onDesktop) SelectPack(Widget.Packs[0]); else Configure(null,null); });
            }
            hint.Text = onDesktop ? "Select the monitor icon to move a widget, or its preview to edit." :
                "Select a preview to customize, or use + to add a widget.";
            status.Text = host.Status;
            grid.ResumeLayout(true);
        }

        void ActivateCard(Widget item,CardAction action,Point anchor,int button)
        {
            bool saved=!onDesktop && !string.IsNullOrEmpty(item.Pack);
            switch(action) {
                case CardAction.Add:
                    if(!saved && !item.Minimal && item.Collection==null && (item.Kind=="gallery" || item.Kind=="photo" ||
                        item.Kind=="note" || item.Kind=="countdown" || item.Kind=="text")) Configure(null,item.Copy());
                    else Add(item.Copy());
                    break;
                case CardAction.Position: PositionWidget(item);break;
                case CardAction.Options:
                    if(saved) SavedOptions(item,anchor);
                    else Options(item,anchor);
                    break;
                case CardAction.Edit:
                    if(button>=0) host.Interact(item,button);
                    else Configure(onDesktop?item:null,item.Copy(),saved?item:null);
                    break;
            }
        }

        void PositionWidget(Widget item)
        {
            using (var dialog = new PositionDialog(item,host.Items,true))
            {
                var answer = dialog.ShowDialog(this);
                if (answer == DialogResult.Retry) { host.Arrange(item); return; }
                if (answer != DialogResult.OK) return;
                var changed = item.Copy();
                changed.Bounds = dialog.Result;
                host.Change(item, changed);
            }
        }

        void Options(Widget item, Point anchor)
        {
            var options = new ContextMenuStrip { Font = Font };
            if(item.Interactive) {
                var actions=item.Actions;
                for(int i=0;i<actions.Length;i++) {
                    if(item.Kind=="media" && !Playback.Available(i)) continue;
                    int index=i;
                    byte intent=item.Kind=="media"?Playback.Command(index):(byte)0;
                    options.Items.Add(actions[i],null,delegate {
                        if(item.Kind!="media" || intent==Playback.Command(index)) host.Interact(item,index);
                    });
                }
                if(options.Items.Count>0) options.Items.Add(new ToolStripSeparator());
            }
            options.Items.Add("Edit widget", null, delegate { Configure(item, item.Copy()); });
            options.Items.Add("Drag or resize on desktop", null, delegate { host.Arrange(item); });
            options.Items.Add("Duplicate", null, delegate { Add(item.Copy()); });
            options.Items.Add("Export widget…", null, delegate {
                using (var save = new SaveFileDialog { Filter = "WinWid widget|*.winwid", FileName = "widget.winwid" })
                {
                    if (save.ShowDialog(this) != DialogResult.OK) return;
                    try { WidgetStore.Export(save.FileName, item); } catch (Exception e) { Ui.Alert(e); }
                }
            });
            options.Items.Add(new ToolStripSeparator());
            options.Items.Add("Remove", null, delegate {
                if (MessageBox.Show(this, "Remove “" + item.Name + "” and its contents from your desktop?", "Remove widget",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                    host.Change(item,null);
            }).ForeColor = Color.Firebrick;
            options.Closed += delegate { BeginInvoke(new Action(options.Dispose)); };
            options.Show(grid,anchor);
        }

        internal void Add(Widget widget, bool positioned = false)
        {
            if (host.Change(null,widget,positioned)) ShowPage(true);
        }

        void Configure(Widget original, Widget draft, Widget saved=null)
        {
            using (var studio = new Studio(draft, original != null, host.Items,
                s=>CategoryDialog(null,saved,s.Result,s),saved!=null))
            {
                var result=studio.ShowDialog(this);
                if(result==DialogResult.Retry) { SelectPack(selected,true); return; }
                if(result!=DialogResult.OK) return;
                if (original == null) Add(studio.Result,studio.Positioned);
                else host.Change(original,studio.Result);
            }
        }

        void Import()
        {
            using (var dialog = new OpenFileDialog { Multiselect=true, RestoreDirectory=true, Filter = "Widgets and photos|*.winwid;*.still;*.html;*.htm;*.jpg;*.jpeg;*.png|WinWid widgets|*.winwid;*.still|WinWid HTML templates|*.html;*.htm|Photos|*.jpg;*.jpeg;*.png" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try {
                    if(dialog.FileNames.Length>1) {
                        var slide=Widget.Gallery().First(w=>w.Kind=="gallery");
                        slide.Content=PhotoSet.Collect(new string[0],dialog.FileNames);
                        Configure(null,slide);
                    } else Configure(null,WidgetStore.Import(dialog.FileName));
                }
                catch (Exception e) { Ui.Alert(e); }
            }
        }
    }
}
