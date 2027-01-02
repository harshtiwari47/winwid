using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinWid
{
    // The artwork is part of the desktop. This barely opaque input surface sits
    // directly above Explorer, like the other desktop controls, and accepts OLE drops.
    internal sealed class FileHolder : Form
    {
        [DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
        readonly WidgetHost host;
        readonly Action redraw;
        readonly Timer motion=new Timer();
        readonly Widget item;
        long entered,away;
        float phase;
        internal FileTray Tray {get;private set;}
        internal bool Dragging;
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get {var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}
        }
        internal FileHolder(Desktop desktop,Rectangle widget,Widget w,WidgetHost owner,Action paint)
        {
            item=w;host=owner;redraw=paint;
            FormBorderStyle=FormBorderStyle.None;
            AutoScaleMode=AutoScaleMode.None;
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            var target=Faces.FolderBounds(widget.Size);
            target.Offset(widget.Location);
            Bounds=target;
            Opacity=.008;
            BackColor=Color.Black;
            Cursor=Cursors.Hand;
            SetStyle(ControlStyles.StandardDoubleClick,true);
            Register(this);
            MouseEnter+=delegate {if(Tray==null && !motion.Enabled) {motion.Interval=155;motion.Start();}};
            MouseLeave+=delegate {if(Tray==null) motion.Stop();};
            MouseClick+=delegate(object sender,MouseEventArgs e){Expand(e.Button==MouseButtons.Right);};
            MouseDoubleClick+=delegate {Expand(true);};
            motion.Tick+=delegate {TickMotion();};
            try {Place(desktop);} catch {Dispose();throw;}
        }
        internal void Place(Desktop desktop)
        {
            var shell=GetAncestor(desktop.View,2);
            if(Visible && Desktop.IsWindowVisible(Handle) && Desktop.Above(Handle,shell)) return;
            var after=Desktop.GetWindow(shell,3);
            if(after==Handle) after=Desktop.GetWindow(Handle,3);
            if(!Visible) Show();
            if(!SetWindowPos(Handle,after,Left,Top,Width,Height,0x0050))
                throw new InvalidOperationException("Could not position the file holder.");
        }
        void Register(Form target)
        {
            target.AllowDrop=true;
            target.DragEnter+=Over;
            target.DragOver+=Over;
            target.DragDrop+=delegate(object sender,DragEventArgs e) {
                Over(sender,e);
                if(e.Effect==DragDropEffects.None) return;
                try {
                    var paths=e.Data.GetData(DataFormats.FileDrop,false) as string[];
                    if(paths==null) {e.Effect=DragDropEffects.None;return;}
                    Pin(paths);
                    Expand(false);
                } catch(Exception ex) {e.Effect=DragDropEffects.None;Ui.Alert(ex);}
            };
        }
        void Over(object sender,DragEventArgs e)
        {
            e.Effect=DragDropEffects.None;
            if(Dragging || !e.Data.GetDataPresent(DataFormats.FileDrop,false)) return;
            if((e.AllowedEffect&DragDropEffects.Link)!=0) e.Effect=DragDropEffects.Link;
            else if((e.AllowedEffect&DragDropEffects.Copy)!=0) e.Effect=DragDropEffects.Copy;
        }
        internal void Pin(string[] paths)
        {
            Commit(FilePins.Append(item.Content,paths));
        }
        internal void Commit(string content)
        {
            if(item.Content==content) return;
            host.SavePins(item,content,item.Name);
            if(Tray!=null) Tray.Reload();
        }
        internal void Rename(string value)
        {
            string name=value.Trim();
            if(name.Length==0 || name.Length>48) throw new ArgumentException("Choose a folder name of 1 to 48 characters.");
            if(item.Name!=name) host.SavePins(item,item.Content,name);
        }
        internal void Transfer(string path,Action drag)
        {
            host.Pins.Transfer(path,drag,()=>host.Items);
        }
        internal void Expand(bool edit)
        {
            if(IsDisposed) return;
            if(Tray==null) {
                Tray=new FileTray(this,item);
                Register(Tray);
                entered=Widget.GetTickCount64();
                phase=0;
                Tray.Reveal(0);
                Tray.Show(this);
            }
            if(edit) Tray.Edit();
            away=0;
            motion.Interval=phase>=1?100:15;
            motion.Start();
        }
        void TickMotion()
        {
            if(Tray==null) {
                motion.Stop();
                if(Bounds.Contains(Cursor.Position)) Expand(false);
                return;
            }
            long now=Widget.GetTickCount64();
            if(phase<1 && (away==0 || now-away<=250)) {
                float t=phase=Math.Min(1,(now-entered)/280f);
                item.Lift=1-(1-t)*(1-t)*(1-3.6f*t);
                Tray.Reveal(t);
                try {redraw();} catch {Collapse();return;}
                if(t>=1) motion.Interval=100;
            }
            if(phase<1 && away==0) return;
            var p=Cursor.Position;
            if(Tray.Busy || Dragging || Rectangle.Inflate(Bounds,9,9).Contains(p) ||
                Rectangle.Inflate(Tray.Bounds,9,9).Contains(p)) {
                if(away!=0 && phase<1) entered=now-(long)(280*phase);
                away=0;
            }
            else if(away==0) away=now;
            else if(now-away>250) {
                motion.Interval=15;
                float t=Math.Max(0,1-(now-away-250)/145f);
                if(t<=0) {Collapse();return;}
                phase=t;
                entered=now-(long)(280*t);
                item.Lift=t;
                Tray.Reveal(t);
                try {redraw();} catch {Collapse();}
            }
        }
        internal void Collapse()
        {
            motion.Stop();
            if(Tray==null) return;
            var old=Tray;
            Tray=null;
            old.Dispose();
            item.Lift=0;
            try {redraw();} catch { /* A display change can detach the presenter. */ }
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) {
                motion.Dispose();
                if(Tray!=null) Tray.Dispose();
                Tray=null;
            }
            base.Dispose(disposing);
        }
    }
}
