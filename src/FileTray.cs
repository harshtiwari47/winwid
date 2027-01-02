using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed class FileTray : Form
    {
        const int PageSize=6;
        readonly FileHolder holder;
        readonly Widget item;
        readonly Timer click=new Timer {Interval=SystemInformation.DoubleClickTime};
        readonly ToolTip tip=new ToolTip {InitialDelay=450,ReshowDelay=150};
        readonly ActionButton editButton,add,back,next,sort;
        readonly ContextMenuStrip sortMenu=new ContextMenuStrip {ShowImageMargin=false,Font=Ui.Font(14)};
        const int Tip=14;
        Rectangle panel;
        float tipAt;
        readonly Label pageLabel;
        readonly TextBox nameBox;
        readonly TrayButton rename;
        static readonly Color TextColor=Faces.Hex("F7F9FF"), Secondary=Faces.Hex("C0C8D8");
        static readonly Color Base=Faces.Hex("20232F");
        sealed class TrayButton : ActionButton
        {
            readonly string symbol;
            internal TrayButton(FileTray parent,string caption,string command,Rectangle bounds,Action action)
            {
                symbol=caption;
                AccessibleName=command;
                Text=caption;
                Bounds=bounds;
                Cursor=Cursors.Hand;
                // Transparent child windows sample siblings during animated resize.
                // Paint a full opaque rectangle for every frame.
                BackColor=Base;
                Click+=delegate {action();};
                parent.Controls.Add(this);
                parent.tip.SetToolTip(this,command);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;
                g.Clear(Base);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                bool hot=ClientRectangle.Contains(PointToClient(Cursor.Position));
                Color ink=Filled?Base:Enabled?TextColor:Secondary;
                Faces.Box(g,Filled?TextColor:Color.FromArgb(hot?53:25,Color.White),0,0,Width,Height,Height/2);
                using(var pen=new Pen(ink,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round}) {
                    int x=Width/2,y=Height/2;
                    if(symbol=="+") {g.DrawLine(pen,x-6,y,x+6,y);g.DrawLine(pen,x,y-6,x,y+6);}
                    else if(symbol=="Sort") {
                        g.DrawLine(pen,x-7,y-6,x+2,y-6);
                        g.DrawLine(pen,x-7,y-1,x,y-1);
                        g.DrawLine(pen,x-7,y+4,x-3,y+4);
                        g.DrawLine(pen,x+5,y-5,x+5,y+7);
                        g.DrawLines(pen,new[]{new Point(x+1,y+3),new Point(x+5,y+7),new Point(x+9,y+3)});
                    }
                    else if(symbol=="Rename") {
                        g.TranslateTransform(x,y);g.RotateTransform(43);
                        g.DrawRectangle(pen,-2,-7,4,11);
                        g.DrawLine(pen,-2,-4,2,-4);
                        g.DrawLines(pen,new[]{new Point(-2,4),new Point(0,7),new Point(2,4)});
                    }
                    else if(symbol=="‹" || symbol=="›") {
                        int sign=symbol=="‹"?1:-1;
                        g.DrawLines(pen,new[]{new Point(x+sign*2,y-5),new Point(x-sign*3,y),new Point(x+sign*2,y+5)});
                    }
                    else TextRenderer.DrawText(g,Text,Font,ClientRectangle,ink,TextFormatFlags.HorizontalCenter|
                        TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
                }
            }
        }
        readonly Bitmap[] icons=new Bitmap[PageSize];
        readonly bool[] directories=new bool[PageSize];
        float progress;
        string[] paths;
        string pending;
        int first,hover=-1,pressed=-1,selection=-1;
        Point anchor,destination;
        int direction;
        bool editing,modal;
        ExplorerMenu shell;
        internal bool Busy {get{return sortMenu.Visible || nameBox.Visible || editing || modal || click.Enabled || pressed>=0;}}
        internal bool Editing {get{return editing;}}
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get {var p=base.CreateParams;p.ExStyle|=0x80;return p;}
        }
        internal FileTray(FileHolder parent,Widget widget)
        {
            holder=parent;
            item=widget;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            DoubleBuffered=KeyPreview=true;
            ClientSize=new Size(408,324);
            BackColor=Base;
            nameBox=new TextBox {Visible=false,MaxLength=48,Font=Ui.Font(17,true),BorderStyle=BorderStyle.None,
                ForeColor=TextColor,BackColor=Faces.Hex("191C26"),Bounds=new Rectangle(25,21,200,26),AccessibleName="Folder name"};
            Controls.Add(nameBox);
            nameBox.KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.KeyCode==Keys.Enter || e.KeyCode==Keys.Escape) {
                    e.SuppressKeyPress=true;
                    FinishName(e.KeyCode==Keys.Enter);
                }
            };
            rename=new TrayButton(this,"Rename","Rename folder",new Rectangle(220,17,29,29),BeginName);
            sort=new TrayButton(this,"Sort","Sort files",new Rectangle(237,13,36,36),delegate {
                CancelOpen();
                if(FinishName(true)) sortMenu.Show(sort,0,sort.Height+4);
            });
            sortMenu.Items.Add("Name  A → Z",null,delegate {Run(()=>SortPins(0));});
            sortMenu.Items.Add("Name  Z → A",null,delegate {Run(()=>SortPins(1));});
            sortMenu.Items.Add("Folders first",null,delegate {Run(()=>SortPins(2));});
            sortMenu.Items.Add("File type",null,delegate {Run(()=>SortPins(3));});
            add=new TrayButton(this,"+","Add files",new Rectangle(282,13,36,36),delegate {if(FinishName(true)) Pick();});
            editButton=new TrayButton(this,"Edit","Edit files",new Rectangle(327,13,65,36),delegate {
                if(nameBox.Visible) {FinishName(true);return;}
                if(editing) {editing=false;selection=-1;Reload();} else Edit();
            });
            back=new TrayButton(this,"‹","Previous files",new Rectangle(130,285,32,32),delegate {Page(-1);});
            next=new TrayButton(this,"›","Next files",new Rectangle(246,285,32,32),delegate {Page(1);});
            pageLabel=Ui.Label(this,"",162,285,84,32,13,true);
            pageLabel.TextAlign=ContentAlignment.MiddleCenter;
            pageLabel.ForeColor=TextColor;
            pageLabel.BackColor=Base;
            click.Tick+=delegate {
                string path=pending;
                CancelOpen();
                if(!editing && paths.Contains(path)) Run(delegate {FilePins.Open(path);});
            };
            SetStyle(ControlStyles.StandardDoubleClick,true);
            Reload();
        }
        // Construct the pointer and body as a single contour, then turn it toward the holder.
        GraphicsPath Outline()
        {
            int width=(Math.Abs(direction)==1?panel.Width:panel.Height)-1;
            int bottom=(Math.Abs(direction)==1?panel.Height:panel.Width)+Tip-1;
            var path=new GraphicsPath();
            const int d=52;
            float x=tipAt;
            path.AddArc(0,Tip,d,d,180,90);
            path.AddLine(d/2,Tip,x-24,Tip);
            path.AddBezier(x-24,Tip,x-10,Tip,x-6,1,x,1);
            path.AddBezier(x,1,x+6,1,x+10,Tip,x+24,Tip);
            path.AddArc(width-d,Tip,d,d,270,90);
            path.AddArc(width-d,bottom-d,d,d,0,90);
            path.AddArc(0,bottom-d,d,d,90,90);
            path.CloseFigure();
            using(var transform=direction==1?new Matrix(1,0,0,-1,0,bottom):
                direction==2?new Matrix(0,1,-1,0,bottom,0):
                direction==-2?new Matrix(0,1,1,0,0,0):new Matrix())
                path.Transform(transform);
            return path;
        }
        void Fit()
        {
            var area=Screen.FromRectangle(holder.Bounds).WorkingArea;
            int h=(paths.Length<=3?192:307)+(paths.Length>6?43:0);
            int cx=holder.Left+holder.Width/2,cy=holder.Top+holder.Height/2;
            const int w=408,gap=3;
            int above=holder.Top-area.Top,below=area.Bottom-holder.Bottom;
            direction=above>=h+Tip+gap?1:below>=h+Tip+gap?-1:
                area.Right-holder.Right>holder.Left-area.Left?-2:2;
            bool side=Math.Abs(direction)==2;
            panel=new Rectangle(direction==-2?Tip:0,direction==-1?Tip:0,w,h);
            ClientSize=new Size(w+(side?Tip:0),h+(side?0:Tip));
            int x=side?(direction==2?holder.Left-Width-gap:holder.Right+gap):cx-Width/2;
            int y=side?cy-Height/2:(direction==1?holder.Top-Height-gap:holder.Bottom+gap);
            destination=new Point(Math.Max(area.Left,Math.Min(x,area.Right-Width)),
                Math.Max(area.Top,Math.Min(y,area.Bottom-Height)));
            tipAt=Math.Max(52,Math.Min((side?h:w)-52,side?cy-destination.Y:cx-destination.X));
            using(var outline=Outline()) Region=new Region(outline);
            nameBox.Location=new Point(panel.X+25,panel.Y+21);
            rename.Top=panel.Y+17;
            sort.Location=new Point(panel.X+237,panel.Y+13);
            add.Location=new Point(panel.X+282,panel.Y+13);
            editButton.Location=new Point(panel.X+327,panel.Y+13);
            back.Location=new Point(panel.X+130,panel.Bottom-46);
            next.Location=new Point(panel.X+246,panel.Bottom-46);
            pageLabel.Location=new Point(panel.X+162,panel.Bottom-46);
            back.Visible=next.Visible=pageLabel.Visible=paths.Length>PageSize;
        }
        internal void SortPins(int mode)
        {
            CancelOpen();
            var compare=StringComparer.CurrentCultureIgnoreCase;
            var ordered=mode==1?paths.OrderByDescending(Path.GetFileName,compare):
                mode==2?paths.OrderByDescending(Directory.Exists).ThenBy(Path.GetFileName,compare):
                mode==3?paths.OrderBy(p=>Directory.Exists(p)?"":Path.GetExtension(p),compare).ThenBy(Path.GetFileName,compare):
                paths.OrderBy(Path.GetFileName,compare);
            string content=string.Join("\n",ordered);
            selection=-1;
            first=0;
            if(content==item.Content) Reload();
            else holder.Commit(content);
        }
        internal void Reveal(float t)
        {
            progress=t;
            Invalidate();
            float rest=1-t;
            float rise=rest*rest*(40-145*t);
            int shift=Math.Sign(direction)*(int)Math.Round(rise);
            Location=Math.Abs(direction)==1?new Point(destination.X,destination.Y+shift):new Point(destination.X+shift,destination.Y);
            Opacity=Math.Min(1,Math.Max(.01,t*1.6));
        }
        void Run(Action action)
        {
            if(modal) return;
            modal=true;
            try {action();} catch(Exception ex) {Ui.Alert(ex);}
            finally {modal=false;}
        }
        void Pick()
        {
            CancelOpen();
            Run(delegate {
                using(var picker=new OpenFileDialog {Multiselect=true,CheckFileExists=true,DereferenceLinks=false,
                    Title="Pin local files",Filter="All files|*.*"}) {
                    if(picker.ShowDialog(this)==DialogResult.OK) holder.Pin(picker.FileNames);
                }
            });
        }
        internal void Edit()
        {
            CancelOpen();
            editing=true;
            editButton.Text="Done";
            Invalidate();
            Header();
            Activate();
        }
        void BeginName()
        {
            CancelOpen();
            Activate();
            nameBox.Text=item.Name;
            nameBox.Visible=true;
            rename.Visible=false;
            Header();
            nameBox.Focus();
            nameBox.SelectAll();
        }
        bool FinishName(bool save)
        {
            if(!nameBox.Visible) return true;
            if(save) {
                try {holder.Rename(nameBox.Text);}
                catch(Exception error) {Ui.Alert(error);nameBox.Focus();return false;}
            }
            nameBox.Visible=false;
            rename.Visible=true;
            Header();
            return true;
        }
        void Header()
        {
            using(var font=Ui.Font(19,true))
                rename.Left=panel.X+Math.Min(198,28+TextRenderer.MeasureText(item.Name,font,Size.Empty,
                    TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width);
            editButton.Filled=editing || nameBox.Visible;
            editButton.Text=editButton.Filled?"Done":"Edit";
            editButton.Invalidate();
            Invalidate();
        }
        void Page(int delta)
        {
            CancelOpen();
            first=Math.Min(Math.Max(0,(paths.Length-1)/PageSize*PageSize),Math.Max(0,first+delta*PageSize));
            Reload();
        }
        internal void Reload()
        {
            CancelOpen();
            paths=FilePins.Paths(item.Content);
            first=Math.Min(first,Math.Max(0,(paths.Length-1)/PageSize*PageSize));
            Fit();
            if(Visible) Reveal(progress);
            back.Enabled=first>0;
            next.Enabled=first+PageSize<paths.Length;
            pageLabel.Text=(first/PageSize+1)+" / "+Math.Max(1,(paths.Length+5)/PageSize);
            add.Enabled=paths.Length<FilePins.Limit;
            sort.Enabled=paths.Length>1;
            Header();
            hover=pressed=-1;
            tip.SetToolTip(this,null);
            for(int i=0;i<PageSize;i++) {
                if(icons[i]!=null) icons[i].Dispose();
                directories[i]=false;
                icons[i]=first+i<paths.Length?FileIcon(paths[first+i],out directories[i]):null;
            }
            Invalidate();
        }

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct ShellInfo
        {
            internal IntPtr Icon;
            internal int Index,Attributes;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] internal string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] internal string Type;
        }
        [DllImport("shell32",CharSet=CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path,uint attributes,
            out ShellInfo info,int size,uint flags);
        [DllImport("user32")] static extern bool DestroyIcon(IntPtr icon);
        static Bitmap FileIcon(string path,out bool folder)
        {
            folder=false;
            if(!FilePins.Available(path)) return null;
            // Ask for the file type icon, without loading the file itself.
            ShellInfo info;
            folder=Directory.Exists(path);
            if(folder) return null;
            SHGetFileInfo(path,128u,out info,Marshal.SizeOf(typeof(ShellInfo)),0x110);
            if(info.Icon==IntPtr.Zero) return null;
            try {using(var icon=Icon.FromHandle(info.Icon)) return icon.ToBitmap();}
            finally {DestroyIcon(info.Icon);}
        }
        Rectangle Tile(int i)
        {
            int count=Math.Min(3,paths.Length-first);
            return new Rectangle(11+(3-count)*65+i%3*130+panel.X,panel.Y+64+i/3*115,126,109);
        }
        int Hit(Point p)
        {
            for(int i=0;i<PageSize && first+i<paths.Length;i++) if(Tile(i).Contains(p)) return first+i;
            return -1;
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Base);
            var middle=new Rectangle(panel.X,panel.Y+58,panel.Width,panel.Height-(paths!=null && paths.Length>6?108:58));
            if(middle.Height>0) using(var wash=new LinearGradientBrush(middle,Faces.Hex("2A3041"),Base,90f))
                e.Graphics.FillRectangle(wash,middle);
        }
        static void FolderIcon(Graphics g,int x,int y,int side)
        {
            var saved=g.Save();
            g.TranslateTransform(x,y);
            g.ScaleTransform(side/64f,side/64f);
            Faces.Box(g,Color.FromArgb(68,Color.Black),3,17,58,43,9);
            Faces.Box(g,Faces.Hex("84C2FF"),2,6,29,24,7);
            Faces.Box(g,Faces.Hex("4977EC"),2,12,60,41,8);
            Faces.Box(g,Faces.Hex("BED5FF"),9,16,46,33,5);
            Faces.Box(g,Faces.Hex("F0F6FF"),6,20,52,30,5);
            using(var path=new GraphicsPath()) {
                path.AddBezier(1,26,1,20,4,18,9,18);
                path.AddLine(9,18,23,18);
                path.AddBezier(23,18,29,18,30,25,36,25);
                path.AddLine(36,25,56,25);
                path.AddBezier(56,25,61,25,64,28,63,34);
                path.AddLine(63,34,61,49);
                path.AddBezier(61,49,60,55,57,57,52,57);
                path.AddLine(52,57,12,57);
                path.AddBezier(12,57,6,57,4,54,3,49);
                path.CloseFigure();
                using(var front=new LinearGradientBrush(new Rectangle(0,16,64,43),Faces.Hex("A6E9FF"),Faces.Hex("5261F0"),64f))
                using(var rim=new Pen(Color.FromArgb(156,193,235,255),1f)) {
                    g.FillPath(front,path);
                    g.DrawPath(rim,path);
                }
                Faces.Box(g,Color.FromArgb(154,Color.White),11,45,15,2.4f,1.2f);
            }
            g.Restore(saved);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var rim=Outline())
            using(var border=new Pen(Color.FromArgb(65,Color.White),1.6f)) g.DrawPath(border,rim);
            using(var line=new Pen(Color.FromArgb(28,Color.White))) g.DrawLine(line,panel.X+18,panel.Y+58,panel.Right-18,panel.Y+58);
            var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|
                TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
            if(nameBox.Visible) Faces.Box(g,nameBox.BackColor,panel.X+16,panel.Y+13,212,36,10);
            else using(var font=Ui.Font(19,true))
                TextRenderer.DrawText(g,item.Name,font,new Rectangle(panel.X+18,panel.Y+12,rename.Left-panel.X-18,38),TextColor,
                    flags&~TextFormatFlags.HorizontalCenter);
            using(var label=Ui.Font(15))
            using(var small=Ui.Font(13)) {
                if(paths.Length==0) {
                    FolderIcon(g,panel.X+182,panel.Y+72,44);
                    TextRenderer.DrawText(g,"Drop files or folders",label,new Rectangle(panel.X+10,panel.Y+118,388,24),TextColor,flags);
                    TextRenderer.DrawText(g,"Pinned desktop icons return when unpinned",small,new Rectangle(panel.X+10,panel.Y+143,388,21),Secondary,flags);
                }
                for(int i=0;i<PageSize && first+i<paths.Length;i++) {
                    int index=first+i;
                    string path=paths[index];
                    var tile=Tile(i);
                    int x=tile.X,y=tile.Y;
                    bool hot=hover==index || selection==index;
                    if(hot || editing) Faces.Box(g,Color.FromArgb(hot?29:13,Color.White),x,y,126,109,15);
                    float phase=Math.Min(1,Math.Max(0,(progress-i*.045f)/.77f));
                    float settle=(1-phase)*(1-phase)*(1-3.8f*phase);
                    int side=(int)((editing?43:61)*(1-.58f*settle))+(hot?3:0);
                    int top=y+(editing?2:6)+(int)(settle*20)-(hot?3:0);
                    if(!directories[i] && icons[i]==null) TextRenderer.DrawText(g,"Unavailable",small,new Rectangle(x,y+9,126,34),Color.LightSalmon,flags);
                    else if(directories[i]) FolderIcon(g,x+63-side/2,top,side);
                    else {
                        int width=Math.Min(side,editing?36:44);
                        g.DrawImage(icons[i],x+63-width/2,top+(side-width)/2,width,width);
                    }
                    TextRenderer.DrawText(g,Path.GetFileName(path),label,new Rectangle(x+2,y+(editing?44:68),122,25),
                        TextColor,flags);
                    if(editing) for(int j=0;j<3;j++) {
                        int a=x+6+j*40;
                        Faces.Box(g,Color.FromArgb(23,Color.White),a,y+74,35,29,9);
                        bool disabled=(j==0 && index==0)||(j==1 && index==paths.Length-1);
                        TextRenderer.DrawText(g,j==0?"←":j==1?"→":"×",label,new Rectangle(a,y+74,35,29),
                            disabled?Faces.Hex("858999"):j==2?Color.LightSalmon:TextColor,flags);
                    }
                }
            }
        }
        void CancelOpen() {click.Stop();pending=null;}
        internal void Change(int index,int delta)
        {
            CancelOpen();
            var list=paths.ToList();
            if(index<0 || index>=list.Count) return;
            if(delta==0) {list.RemoveAt(index);selection=-1;}
            else {
                int to=index+delta;
                if(to<0 || to>=list.Count) return;
                list.RemoveAt(index);
                list.Insert(to,paths[index]);
                selection=to;
                first=to/PageSize*PageSize;
            }
            holder.Commit(string.Join("\n",list));
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Page(e.Delta<0?1:-1);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            CancelOpen();
            if(e.Button==MouseButtons.Left && e.Y<panel.Y+56 && e.X<panel.X+232 && panel.Contains(e.Location)) {BeginName();return;}
            if(nameBox.Visible && !FinishName(true)) return;
            pressed=Hit(e.Location);
            anchor=e.Location;
            if(pressed<0) return;
            if(e.Button==MouseButtons.Left && e.Clicks>=2) {
                selection=pressed;
                pressed=-1;
                Edit();
            }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int index=pressed;
            pressed=-1;
            if(index<0 || Hit(e.Location)!=index) return;
            string path=paths[index];
            if(e.Button==MouseButtons.Right) {
                Run(delegate {
                    try {
                        using(shell=new ExplorerMenu(Handle,path))
                            shell.Show(PointToScreen(e.Location),command=>holder.Transfer(path,command));
                    } finally {shell=null; if(!IsDisposed) Reload();}
                });
                return;
            }
            if(e.Button!=MouseButtons.Left) return;
            if(editing) {
                selection=index;
                Invalidate();
                var tile=Tile(index-first);
                int dx=e.X-tile.Left-6,dy=e.Y-tile.Top;
                if(dy>=74 && dy<103 && dx>=0 && dx<120 && dx%40<37)
                    Run(delegate {Change(index,dx/40==0?-1:dx/40==1?1:0);});
            } else {
                pending=path;
                click.Start();
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index=Hit(e.Location);
            if(index!=hover) {
                hover=index;
                Cursor=index<0?Cursors.Default:Cursors.Hand;
                tip.SetToolTip(this,index<0?null:paths[index]);
                Invalidate();
            }
            if(pressed<0 || e.Button!=MouseButtons.Left || holder.Dragging) return;
            if(editing && anchor.Y>=Tile(pressed-first).Top+74) return;
            var drag=SystemInformation.DragSize;
            if(Math.Abs(e.X-anchor.X)<drag.Width/2 && Math.Abs(e.Y-anchor.Y)<drag.Height/2) return;
            int from=pressed;
            pressed=-1;
            CancelOpen();
            Run(delegate {
                string path=paths[from];
                holder.Dragging=true;
                try {
                    holder.Transfer(path,delegate {
                        var effect=DoDragDrop(FilePins.Transfer(path),DragDropEffects.Copy);
                        if(effect==DragDropEffects.Copy && !IsDisposed && from<paths.Length && paths[from]==path)
                            Change(from,0);
                    });
                } finally {holder.Dragging=false;}
            });
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover=-1;
            Invalidate();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(e.KeyCode==Keys.Escape) {if(nameBox.Visible) FinishName(false); else holder.Collapse();e.SuppressKeyPress=true;return;}
            if(nameBox.Visible) return;
            if(e.KeyCode==Keys.F2) {BeginName();return;}
            if(e.KeyCode==Keys.Delete && editing && selection>=0) Run(delegate {Change(selection,0);});
            base.OnKeyDown(e);
        }
        protected override void WndProc(ref Message m)
        {
            if(shell!=null && shell.Forward(ref m)) return;
            base.WndProc(ref m);
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if(e.CloseReason==CloseReason.UserClosing) {
                e.Cancel=true;
                holder.BeginInvoke(new Action(holder.Collapse));
            }
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) {
                click.Dispose();
                sortMenu.Dispose();
                tip.Dispose();
                foreach(var icon in icons) if(icon!=null) icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
