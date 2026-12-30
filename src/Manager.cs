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
        readonly Panel grid = new Panel { AutoScroll = true };
        readonly ActionButton galleryTab, desktopTab, create, import, categoryMenu;
        readonly Label heading, hint, status;
        readonly TextBox search;
        bool onDesktop;
        readonly Widget[] gallery = Widget.Gallery();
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
            create = Ui.Button(this, "＋  Create widget", 0, 16, 155, 41, delegate { Configure(null, null); });
            create.Filled = true;
            import = Ui.Button(this, "Import", 0, 16, 90, 41, Import);
            Controls.Add(rail);
            categoryMenu=Ui.Button(this,"•••",0,98,42,39,CategoryOptions);
            categoryMenu.AccessibleName="Category options";
            heading = Ui.Label(this, "", 33, 91, 390, 50, 30, true);
            search = new TextBox { BorderStyle = BorderStyle.None, Font = Ui.Font(14),
                BackColor = Ui.Canvas, Width = 175, AccessibleName = "Search widgets" };
            search.HandleCreated += delegate { SendMessage(search.Handle, 0x1501, new IntPtr(1), "Search widgets"); };
            search.TextChanged += delegate { Rebuild(); };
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
            LayoutContent();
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
            for (int i = 0; i < 4; i++)
                Faces.Box(g, i == 1 ? Ui.Orange : Ui.Ink, 36+(i%2)*16, 21+(i/2)*16, 13, 13, i == 1 ? 6.4f : 3);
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
            create.Left = ClientSize.Width - create.Width - 36;
            import.Left = create.Left - import.Width - 10;
            search.Location = new Point(ClientSize.Width - 223, 108);
            int left=onDesktop?34:239;
            rail.Visible=!onDesktop;
            rail.Bounds=new Rectangle(0,74,210,ClientSize.Height-119);
            heading.Left=left-4;
            categoryMenu.Left=search.Left-94;
            heading.Width=categoryMenu.Left-left-8;
            grid.Bounds = new Rectangle(left, 155, ClientSize.Width-left-30, ClientSize.Height-206);
            status.Location = new Point(ClientSize.Width-221,ClientSize.Height-39);
            hint.Left=left-2;
            hint.Width = ClientSize.Width-left-230;
            hint.Top = status.Top;
            Rebuild();
            Invalidate();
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

        internal void Pulse()
        {
            status.Text = host.Status;
            foreach (Control tile in grid.Controls)
                foreach (Control p in tile.Controls)
                    if (p is Preview && p.Visible) ((Preview)p).Pulse();
        }

        static Color Tint(string kind)
        {
            switch (kind) {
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
            grid.SuspendLayout();
            grid.AutoScrollPosition = Point.Empty;
            while (grid.Controls.Count > 0) grid.Controls[0].Dispose();
            desktopTab.Text = "On desktop   " + host.Items.Count;
            if(!onDesktop) Sidebar();
            categoryMenu.Visible=!onDesktop && host.Catalog.Categories.Contains(selected);
            heading.Text=onDesktop?"On desktop":selected;
            var catalog=gallery.OrderBy(w=>Array.IndexOf(new[]{"clock","calendar","countdown","analog","week","world","note","photo","day","year","text","cpu","memory","battery"},w.Kind))
                .OrderBy(w=>Array.IndexOf(Widget.Packs,w.Label)).Concat(host.Catalog.Library);
            var source = onDesktop ? host.Items.ToArray() :
                catalog.Where(w=>selected==Widget.Packs[0] || w.Label==selected).ToArray();
            var items = source.Where(w => (w.Name+" "+w.Category+" "+w.Label).IndexOf(search.Text.Trim(),
                StringComparison.CurrentCultureIgnoreCase) >= 0).ToArray();
            int columns = Math.Max(2, Math.Min(4, (grid.Width+20)/287));
            int height = Math.Max(157, Math.Min(204, (grid.Height - 154)/2));
            int row = height + 74;
            int available = grid.Width - ((items.Length+columns-1)/columns*row > grid.Height ? SystemInformation.VerticalScrollBarWidth+4 : 0);
            int width = (available - 20*(columns-1))/columns;
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                bool active = onDesktop;
                bool saved=!active && !string.IsNullOrEmpty(item.Pack);
                var tile = new Panel { Bounds = new Rectangle((i%columns)*(width+20), i/columns*row, width, row-7) };
                grid.Controls.Add(tile);
                var preview = new Preview { Size = new Size(width,height), BackColor = item.Minimal ? Faces.Hex("E6E6E0") : Tint(item.Kind),
                    Cursor = Cursors.Hand, AccessibleName = item.Name, Design = item.Bounds.Size, Period = item.Period, Draw = px => active ?
                        host.Session(item).Render(px,false) : Faces.Render(item,px,DateTime.Now,false) };
                tile.Controls.Add(preview);
                preview.Click += delegate { Configure(active ? item : null, item.Copy(),saved ? item : null); };
                if (!active)
                {
                    int room=width-(saved?96:50);
                    Ui.Label(tile,item.Name,1,height+5,room,27,16,true);
                    Ui.Label(tile,item.Label+"   /   "+item.Category,1,height+30,room,22,13).ForeColor=Ui.Muted;
                    if(saved) {
                        var actions=Ui.Button(tile,"•••",width-85,height+12,38,39,delegate{});
                        actions.AccessibleName="Options for "+item.Name;
                        actions.Click+=delegate { SavedOptions(item,actions); };
                    }
                    var add = Ui.Button(tile,"＋",width-40,height+12,40,39,delegate {
                        if (!saved && !item.Minimal && (item.Kind == "photo" || item.Kind == "note" || item.Kind == "countdown" || item.Kind == "text"))
                            Configure(null,item.Copy());
                        else Add(item.Copy());
                    });
                    add.Font = Ui.Font(20);
                    add.AccessibleName = "Add " + item.Name;
                }
                else
                {
                    Ui.Label(tile,item.Name,0,height+5,width-139,27,16,true);
                    Ui.Label(tile,item.Width+" × "+item.Height,0,height+31,width-139,23,13).ForeColor = Ui.Muted;
                    Ui.Button(tile,"Position",width-134,height+11,87,38,delegate { PositionWidget(item); });
                    var more = Ui.Button(tile,"•••",width-40,height+11,40,38,delegate {});
                    more.AccessibleName = "Options for " + item.Name;
                    more.Click += delegate { Options(item, more); };
                }
            }
            if (items.Length == 0)
            {
                bool empty=source.Length==0;
                Ui.Label(grid,!empty?"No matching widgets.":onDesktop?"Your desktop is clear.":"No designs saved here yet.",0,35,grid.Width,45,22,true);
                if(empty && !onDesktop)
                    Ui.Label(grid,"Create a widget and choose Save to category to keep it here.",0,80,grid.Width,32,14).ForeColor=Ui.Muted;
                Ui.Button(grid,!empty?"Clear search":onDesktop?"Browse gallery":"Create widget",0,128,165,42,
                    delegate { if(!empty) search.Clear(); else if(onDesktop) SelectPack(Widget.Packs[0]); else Configure(null,null); });
            }
            hint.Text = onDesktop ? "Choose Position to move a widget, or select its preview to edit." :
                "Select a preview to customize, or use + to add a widget.";
            status.Text = host.Status;
            grid.ResumeLayout(true);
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

        void Options(Widget item, Control target)
        {
            var options = new ContextMenuStrip { Font = Font };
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
            options.Show(target, new Point(0,target.Height));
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
                if(result==DialogResult.Retry) { SelectPack(selected); return; }
                if(result!=DialogResult.OK) return;
                if (original == null) Add(studio.Result,studio.Positioned);
                else host.Change(original,studio.Result);
            }
        }

        void Import()
        {
            using (var dialog = new OpenFileDialog { Filter = "Widgets and photos|*.winwid;*.still;*.html;*.htm;*.jpg;*.jpeg;*.png|WinWid widgets|*.winwid;*.still|WinWid HTML templates|*.html;*.htm|Photos|*.jpg;*.jpeg;*.png" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { Configure(null, WidgetStore.Import(dialog.FileName)); }
                catch (Exception e) { Ui.Alert(e); }
            }
        }
    }
}
