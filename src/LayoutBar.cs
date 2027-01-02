using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinWid
{
    // Each preview owns its normal mouse capture. The toolbar coordinates selection
    // and commits only the final rectangles, without routing global input.
    internal sealed class LayoutBar : Form
    {
        internal readonly List<Editor> Editors=new List<Editor>();
        readonly ComboBox picker;
        readonly Label metrics;
        readonly Func<bool> commit;
        readonly Rectangle[] original;
        Editor active;
        bool finishing;

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);

        internal LayoutBar(IList<Widget> items,Rectangle area,Func<bool> commit)
        {
            this.commit=commit;
            original=items.Select(w=>Placement.OnScreen(w.Bounds)).ToArray();
            Text="WinWid • Arrange all";
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false;
            TopMost=true;
            DoubleBuffered=true;
            Font=Ui.Font(14);
            BackColor=Color.White;
            ClientSize=new Size(708,82);
            Location=new Point(area.Left+Math.Max(0,(area.Width-Width)/2),area.Top+18);

            var title=Ui.Label(this,"Arrange all   ·   "+items.Count,63,9,178,29,17,true);
            var hint=Ui.Label(this,"Drag to move. Pull edges to resize.",31,40,224,28,13);
            hint.ForeColor=Ui.Muted;
            picker=new ComboBox { Bounds=new Rectangle(266,14,190,28),DropDownStyle=ComboBoxStyle.DropDownList,
                FlatStyle=FlatStyle.Flat,AccessibleName="Selected widget",DropDownWidth=280 };
            Controls.Add(picker);
            metrics=Ui.Label(this,"",264,42,200,25,13);
            metrics.ForeColor=Ui.Muted;
            Ui.Button(this,"Cancel",476,20,88,42,Close);
            var save=Ui.Button(this,"Save layout",574,20,118,42,Save);
            save.Filled=true;
            foreach(Control handle in new Control[]{this,title,hint,metrics}) MakeDraggable(handle);
            foreach(var item in items) {
                var editor=new Editor(item,this);
                Editors.Add(editor);
                picker.Items.Add(Editors.Count+"   "+item.Name);
                editor.LocationChanged+=delegate { if(active==editor) UpdateMetrics(); };
                editor.SizeChanged+=delegate { if(active==editor) UpdateMetrics(); };
                editor.FormClosed+=delegate { if(!finishing) Close(); };
            }
            active=Editors[0];
            picker.SelectedIndex=0;
            picker.SelectedIndexChanged+=delegate {
                var selected=Editors[picker.SelectedIndex];
                if(active!=selected) FocusEditor(selected);
            };
            UpdateMetrics();
        }

        void MakeDraggable(Control handle)
        {
            Point delta=Point.Empty;
            bool moving=false;
            if(handle!=this) handle.Cursor=Cursors.SizeAll;
            handle.MouseDown+=delegate(object sender,MouseEventArgs e) {
                if(e.Button!=MouseButtons.Left) return;
                delta=PointToClient(Cursor.Position);
                moving=handle.Capture=true;
            };
            handle.MouseMove+=delegate {
                if(moving && handle.Capture) Location=new Point(Cursor.Position.X-delta.X,Cursor.Position.Y-delta.Y);
            };
            handle.MouseCaptureChanged+=delegate {
                if(!moving || handle.Capture) return;
                moving=false;
                var area=Screen.FromRectangle(Bounds).WorkingArea;
                Location=new Point(Math.Max(area.Left,Math.Min(Left,area.Right-Width)),
                    Math.Max(area.Top,Math.Min(Top,area.Bottom-Height)));
            };
            handle.MouseUp+=delegate {handle.Capture=false;};
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(Ui.Border)) {
                g.DrawRectangle(p,0,0,Width-1,Height-1);
                g.DrawLine(p,250,16,250,66);
            }
            using(var b=new SolidBrush(Ui.Muted))
                for(int x=0;x<2;x++) for(int y=0;y<3;y++) g.FillEllipse(b,12+x*6,32+y*7,3,3);
            Icons.Draw(g,"arrange",34,13,21,Ui.Accent);
        }

        internal void Begin()
        {
            foreach(var editor in Editors) editor.Show();
            Show();
            FocusEditor(active);
        }

        internal void ReturnToLayout()
        {
            foreach(var editor in Editors)
                if(editor.WindowState==FormWindowState.Minimized) editor.WindowState=FormWindowState.Normal;
            WindowState=FormWindowState.Normal;
            FocusEditor(active);
            Activate();
        }

        internal void FocusEditor(Editor editor)
        {
            if(finishing) return;
            var previous=active;
            active=editor;
            picker.SelectedIndex=Editors.IndexOf(editor);
            if(previous!=active) {
                previous.RefreshClock();
                active.RefreshClock();
            }
            UpdateMetrics();
            editor.Activate();
            // Keep the movable toolbar above even a widget dragged across its location.
            SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x0013); // no move, resize or activation
        }

        internal void Cycle(int direction)
        {
            FocusEditor(Editors[(picker.SelectedIndex+Editors.Count+direction)%Editors.Count]);
        }

        void UpdateMetrics()
        {
            var r=active.Bounds;
            metrics.Text="X "+r.X+"   Y "+r.Y+"     "+r.Width+" × "+r.Height;
        }

        internal void DrawHandles(Editor editor,Bitmap image)
        {
            int w=image.Width,h=image.Height;
            Color accent=editor==active?Ui.Accent:Faces.Hex("56678C");
            using(var g=Graphics.FromImage(image))
            using(var wash=new SolidBrush(Color.FromArgb(18,Ui.Accent)))
            using(var line=new Pen(accent,editor==active?3:2))
            using(var brush=new SolidBrush(accent)) {
                // Give transparent parts a hit target for this edit session only.
                g.FillRectangle(wash,0,0,w,h);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.DrawRectangle(Pens.White,3,3,w-7,h-7);
                g.DrawRectangle(line,5,5,w-11,h-11);
                foreach(int x in new[]{8,w-9}) foreach(int y in new[]{8,h-9}) {
                    g.FillEllipse(brush,x-8,y-8,16,16);
                    g.FillEllipse(Brushes.White,x-5,y-5,10,10);
                }
                foreach(int y in new[]{1,h-10}) {
                    BoxHandle(g,accent,w/2-13,y,26,9);
                }
                foreach(int x in new[]{1,w-10}) {
                    BoxHandle(g,accent,x,h/2-13,9,26);
                }
            }
        }

        static void BoxHandle(Graphics g,Color ink,int x,int y,int width,int height)
        {
            Faces.Box(g,ink,x,y,width,height,4);
            Faces.Box(g,Color.White,x+2,y+2,width-4,height-4,3);
        }

        internal Rectangle Result(int index,Rectangle stored)
        {
            var current=Editors[index].Bounds;
            return current==original[index]?stored:Placement.OnScreen(current);
        }

        internal void Save()
        {
            if(!finishing && commit()) Close();
        }

        protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
        {
            if(!picker.DroppedDown) {
                if(keyData==Keys.Escape) { Close(); return true; }
                if(keyData==Keys.Enter) { Save(); return true; }
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }

        internal void ReleaseEditors()
        {
            if(finishing) return;
            finishing=true;
            foreach(var editor in Editors) editor.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing) ReleaseEditors();
            base.Dispose(disposing);
        }
    }

    internal sealed partial class WidgetHost
    {
        internal LayoutBar ActiveLayout {get;private set;}

        internal void ArrangeAll()
        {
            if(ActiveLayout!=null) { ActiveLayout.ReturnToLayout(); return; }
            if(ActiveEditor!=null) { ActiveEditor.Activate(); return; }
            if(closing || Items.Count==0 || handlingNote || (Manager!=null && !Manager.Enabled)) return;
            bool restore=Manager!=null && Manager.Visible && Manager.WindowState!=FormWindowState.Minimized;
            var area=(restore?Screen.FromControl(Manager):Screen.FromPoint(Cursor.Position)).WorkingArea;
            var bar=new LayoutBar(Items,area,StoreLayout);
            ActiveLayout=bar;
            bar.FormClosed+=delegate { EndLayout(bar,restore); };
            scroll.Stop();
            tenths.Stop();
            if(restore) Manager.Hide();
            try {
                foreach(var session in sessions.Values) session.Detach();
                bar.Begin();
            } catch(Exception e) {
                EndLayout(bar,restore);
                bar.Dispose();
                Ui.Alert(e);
            }
        }

        bool StoreLayout()
        {
            var next=new List<Widget>(Items);
            for(int i=0;i<next.Count;i++) {
                var bounds=ActiveLayout.Result(i,next[i].Bounds);
                if(next[i].Bounds==bounds) continue;
                var copy=next[i].Copy();
                copy.Bounds=bounds;
                next[i]=copy;
            }
            try { store.Save(next); }
            catch(Exception error) {
                MessageBox.Show(ActiveLayout,"Your layout could not be saved.\n"+error.Message,
                    "WinWid",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return false;
            }
            Items=next;
            countersDirty=false;
            return true;
        }

        void EndLayout(LayoutBar bar,bool restore)
        {
            if(ActiveLayout!=bar) return;
            bar.ReleaseEditors();
            ActiveLayout=null;
            if(closing) return;
            Reconcile();
            if(restore) OpenManager();
        }
    }
}
