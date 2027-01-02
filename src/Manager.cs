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
        readonly ActionButton wallpapers, galleryTab, personalTab, desktopTab, functionButton, styleButton, arrangeAll, create, import, categoryMenu, addCategory, settings;
        readonly Label heading;
        readonly TextBox search;
        bool onDesktop;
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
            Ui.Label(this, "WinWid", 74, 13, 111, 45, 22, true).BackColor=Color.White;
            galleryTab = Ui.Button(this, "Gallery", 222, 0, 92, 73, delegate { ShowPage(false); });
            desktopTab = Ui.Button(this, "On desktop", 322, 0, 145, 73, delegate { ShowPage(true); });
            personalTab=Ui.Button(this,"My widgets",315,0,126,73,delegate { SelectPack(Widget.Packs[0]); });
            personalTab.Glyph="folder";
            galleryTab.Tab=personalTab.Tab=desktopTab.Tab=true;
            functionButton=Ui.Button(this,"All functions   ▾",0,98,195,39,delegate { BrowseFilter(false); });
            functionButton.AccessibleName="Filter by function";
            styleButton=Ui.Button(this,"All styles   ▾",0,98,176,39,delegate { BrowseFilter(true); });
            styleButton.AccessibleName="Filter by style";
            create = Ui.Button(this, "Create widget", 0, 16, 155, 41, delegate { Configure(null, null); });
            create.AccessibleName="Create widget";
            create.Filled = true;
            arrangeAll=Ui.Button(this,"Arrange all",0,16,136,41,host.ArrangeAll);
            arrangeAll.Glyph="arrange";
            arrangeAll.AccessibleDescription="Move and resize all desktop widgets together.";
            wallpapers=Ui.Button(this,"Wallpapers",0,98,148,39,delegate {
                using(var dialog=new WallpaperPicker(host)) dialog.ShowDialog(this);
            });
            wallpapers.Glyph="image";
            wallpapers.AccessibleName="Wallpapers";
            var tips=new ToolTip();
            tips.SetToolTip(wallpapers,"Interactive wallpapers");
            tips.SetToolTip(arrangeAll,arrangeAll.AccessibleDescription);
            tips.SetToolTip(create,"Create widget");
            Disposed+=delegate { tips.Dispose(); };
            create.Glyph="plus";
            import = Ui.Button(this, "Import", 0, 16, 107, 41, Import);
            import.Glyph="import";
            settings=Ui.Button(this,"Settings",0,16,117,41,OpenSettings);
            settings.Glyph="settings";
            settings.AccessibleName="Settings";
            galleryTab.Glyph="gallery";
            desktopTab.Glyph="move";
            Action badge=delegate {
                settings.Filled=host.Releases.Available;
                tips.SetToolTip(settings,settings.Filled?host.Releases.Status:"Settings");
                settings.Invalidate();
            };
            host.Releases.Changed+=badge;
            Disposed+=delegate {host.Releases.Changed-=badge;};
            badge();
            tips.SetToolTip(import,"Import");
            foreach(var button in new[]{galleryTab,personalTab,desktopTab,create,settings,import,arrangeAll}) button.BackColor=Color.White;
            Controls.Add(collections);
            addCategory=Ui.Button(this,"New category",0,98,151,39,delegate { CategoryDialog(null,null,null,this); });
            addCategory.AccessibleName="＋  New category";
            addCategory.Glyph="folder";
            categoryMenu=Ui.Button(this,"•••",0,98,42,39,CategoryOptions);
            categoryMenu.AccessibleName="Category options";
            heading = Ui.Label(this, "", 33, 91, 390, 50, 27, true);
            search = new TextBox { BorderStyle = BorderStyle.None, Font = Ui.Font(14),
                BackColor = Ui.Canvas, Width = 175, AccessibleName = "Search widgets" };
            search.HandleCreated += delegate { SendMessage(search.Handle, 0x1501, new IntPtr(1), "Search designs and styles"); };
            search.TextChanged += delegate { BindItems(); };
            grid.Activate+=ActivateCard;
            Controls.Add(search);
            Controls.Add(grid);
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
            g.FillRectangle(Brushes.White,0,0,ClientSize.Width,73);
            Icons.Draw(g,"gallery",33,18,36,Ui.Ink);
            using (var pen = new Pen(Ui.Border)) {
                g.DrawLine(pen,0,73,Width,73);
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
            int width=ClientSize.Width;
            bool compact=width<995;
            int gap=compact?6:10;
            galleryTab.Left=width<1170?185:205;
            personalTab.Left=galleryTab.Right+5;
            desktopTab.Left=personalTab.Right+5;
            desktopTab.Width=compact?120:145;
            create.Width=compact?44:155;
            create.Text=compact?"":"Create widget";
            create.Left=width-create.Width-(width<1170?10:36);
            arrangeAll.Width=compact?126:136;
            arrangeAll.Left=create.Left-arrangeAll.Width-gap;
            settings.Width=width<1100?44:117;
            settings.Text=settings.Width==44?"":"Settings";
            settings.Left=arrangeAll.Left-settings.Width-gap;
            import.Width=width<1170?44:107;
            import.Text=import.Width==44?"":"Import";
            import.AccessibleName="Import";
            import.Left=settings.Left-import.Width-gap;
            search.Location = new Point(ClientSize.Width - 223, 108);
            int left=34;
            functionButton.Width=width<960?155:195;
            styleButton.Width=width<960?135:176;
            collections.Visible=addCategory.Visible=mine;
            functionButton.Visible=styleButton.Visible=!mine && !onDesktop;
            collections.Bounds=new Rectangle(left,155,ClientSize.Width-2*left,46);
            heading.Left=left-4;
            addCategory.Left=search.Left-202;
            categoryMenu.Left=addCategory.Left-52;
            styleButton.Left=search.Left-50-styleButton.Width;
            functionButton.Left=styleButton.Left-10-functionButton.Width;
            wallpapers.Visible=!mine && !onDesktop;
            wallpapers.Width=width<1070?43:148;
            wallpapers.Text=wallpapers.Width==43?"":"Wallpapers";
            wallpapers.Left=functionButton.Left-wallpapers.Width-10;
            heading.Width=(mine?categoryMenu.Left:onDesktop?search.Left-44:wallpapers.Left)-left-6;
            heading.Text=onDesktop?"On desktop":mine?"My widgets":ClientSize.Width<1005?"Gallery":"Widget gallery";
            int top=mine?220:159;
            grid.Bounds = new Rectangle(left,top,ClientSize.Width-left-30,ClientSize.Height-top-12);
            Rebuild();
            Invalidate();
        }

        internal void RefreshPreview(Widget item)
        {
            if(onDesktop) grid.RefreshItem(item);
        }

        internal void ShowPage(bool desktop,bool personal=false)
        {
            onDesktop=desktop;
            mine=personal;
            search.Clear();
            galleryTab.Selected=!desktop && !mine;
            personalTab.Selected=mine;
            personalTab.Invalidate();
            desktopTab.Selected = desktop;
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
            grid.Pulse(false);
        }

        internal static Color Tint(string kind)
        {
            switch (kind) {
                case "folder": return Faces.Hex("D6E1EF");
                case "stopwatch": return Faces.Hex("DADFF6");
                case "pomodoro": return Faces.Hex("F6DBD2");
                case "gallery": return Faces.Hex("E8E3D7");
                case "dial": return Faces.Hex("C9CFDD");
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
            desktopTab.Text = "On desktop" + (desktopTab.Width<145?"":"   "+host.Items.Count);
            arrangeAll.Enabled=host.Items.Count>0;
            if(mine) CollectionStrip();
            categoryMenu.Visible=mine && custom;
            BindItems();
        }

        void ActivateCard(Widget item,CardAction action,Point anchor,int button)
        {
            bool saved=mine && !string.IsNullOrEmpty(item.Pack);
            bool live=onDesktop || (mine && !saved);
            switch(action) {
                case CardAction.Add:
                    if(item.Kind=="folder" && !saved) {
                        var folder=item.Copy();
                        folder.Name="My files";
                        Add(folder);
                        break;
                    }
                    if(!saved && !item.Minimal && item.Collection==null && (item.Kind=="gallery" || (item.Kind=="photo" && (!item.IsSticker || item.Content.Length==0)) ||
                        (item.Kind=="gif" && !item.Animated) || item.Kind=="note" || item.Kind=="countdown" || item.Kind=="text")) Configure(null,item.Copy());
                    else Add(item.Copy());
                    break;
                case CardAction.Position: PositionWidget(item);break;
                case CardAction.Options:
                    if(saved) SavedOptions(item,anchor);
                    else Options(item,anchor);
                    break;
                case CardAction.Edit:
                    if(button>=0) host.Interact(item,button);
                    else Configure(live?item:null,item.Copy(),saved?item:null);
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
            if(item.Kind=="folder") options.Items.Add("Manage pinned files…",null,delegate {
                var holder=host.Session(item).Holder;
                if(holder!=null) {Hide();holder.Expand(true);}
            });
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
                studio.Result.Personal=true;
                if (original == null) Add(studio.Result,studio.Positioned);
                else host.Change(original,studio.Result);
            }
        }

        void Import()
        {
            using (var dialog = new OpenFileDialog { Multiselect=true, RestoreDirectory=true, Filter = "Widgets and photos|*.winwid;*.still;*.html;*.htm;*.jpg;*.jpeg;*.png;*.gif|Animated GIF|*.gif|WinWid widgets|*.winwid;*.still|WinWid HTML templates|*.html;*.htm|Photos|*.jpg;*.jpeg;*.png" })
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
