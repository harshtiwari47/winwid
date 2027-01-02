using System;
using System.Drawing;
using System.Windows.Forms;

namespace WinWid
{
    // Only this temporary window receives pointer input. Never route global mouse events.
    internal sealed class Editor : Form
    {
        Point origin;
        Rectangle initial;
        Grip grip;
        bool dragging, donePressed;
        readonly LayoutBar layout;
        readonly Func<Rectangle, bool> commit;
        readonly Func<Size, Bitmap> render;

        internal Editor(Rectangle bounds, Func<Rectangle, bool> commit, Func<Size, Bitmap> render = null)
        {
            this.commit = commit;
            this.render = render;
            Text = "WinWid — Arrange widget";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Bounds = bounds;
        }

        internal Editor(Widget item,LayoutBar layout)
            : this(Placement.OnScreen(item.Bounds),null)
        {
            this.layout=layout;
            Text="Arrange • "+item.Name;
            TopMost=true;
            var preview=item.Copy();
            preview.Clip=item.Clip;
            render=delegate(Size size) {
                preview.Width=size.Width;
                preview.Height=size.Height;
                return Faces.Render(preview,size,DateTime.Now,false);
            };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80080; // LAYERED | TOOLWINDOW
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RefreshClock();
            if(layout==null) Activate();
        }

        internal void RefreshClock()
        {
            using (var image = render == null ? Faces.Render(Widget.Gallery()[0], Size, DateTime.Now, true) : render(Size))
            {
                if(layout!=null) layout.DrawHandles(this,image);
                Surface.PaintBitmap(Handle,image);
            }
        }

        internal Grip Hit(Point p)
        {
            if (p.X < 30 && p.Y < 30) return Grip.TopLeft;
            if (p.X >= Width-30 && p.Y < 30) return Grip.TopRight;
            if (p.X < 30 && p.Y >= Height-30) return Grip.BottomLeft;
            if (p.X >= Width-30 && p.Y >= Height-30) return Grip.BottomRight;
            if(layout!=null) {
                if(p.X<10) return Grip.Left;
                if(p.X>=Width-10) return Grip.Right;
                if(p.Y<10) return Grip.Top;
                if(p.Y>=Height-10) return Grip.Bottom;
            }
            return Grip.Move;
        }

        bool Done(Point p) { return layout==null && Faces.Done(Size).Contains(p); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if(layout!=null) layout.FocusEditor(this);
            Point p = e.Location;
            origin = PointToScreen(e.Location);
            initial = Bounds;
            grip = Hit(p);
            donePressed = Done(p);
            dragging = !donePressed;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
            {
                Point current = PointToScreen(e.Location);
                var next = Placement.Drag(initial, grip, current.X - origin.X, current.Y - origin.Y);
                bool resize = Size != next.Size;
                Bounds = next;
                if (resize) RefreshClock();
                return;
            }
            Point p = e.Location;
            Grip hover = Hit(p);
            if(hover==Grip.Top || hover==Grip.Bottom) { Cursor=Cursors.SizeNS; return; }
            if(hover==Grip.Left || hover==Grip.Right) { Cursor=Cursors.SizeWE; return; }
            Cursor = Done(p) ? Cursors.Hand : hover == Grip.Move ? Cursors.SizeAll :
                (hover == Grip.TopLeft || hover == Grip.BottomRight) ? Cursors.SizeNWSE : Cursors.SizeNESW;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                bool done = donePressed && Done(e.Location);
                dragging = donePressed = false;
                Capture = false;
                var fitted=Placement.OnScreen(Bounds);
                bool redraw=fitted.Size!=Size;
                Bounds=fitted;
                if(redraw) RefreshClock();
                if (done) { Apply(); return; }
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) dragging = donePressed = false;
        }

        internal void Apply()
        {
            if(layout!=null) layout.Save();
            else if (commit(Placement.OnScreen(Bounds))) Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Enter) { Apply(); return true; }
            if (key == Keys.Escape) { if(layout!=null) layout.Close(); else Close(); return true; }
            if(layout!=null && key==Keys.Tab) {
                layout.Cycle((keyData & Keys.Shift)!=0?-1:1);
                return true;
            }
            int dx = key == Keys.Left ? -1 : key == Keys.Right ? 1 : 0;
            int dy = key == Keys.Up ? -1 : key == Keys.Down ? 1 : 0;
            if (dx == 0 && dy == 0) return base.ProcessCmdKey(ref msg, keyData);
            int step = (keyData & Keys.Shift) != 0 ? 10 : 1;
            if ((keyData & Keys.Control) != 0)
                Bounds = Placement.Drag(Bounds, Grip.BottomRight, dx * step, dy * step);
            else Bounds = Placement.Drag(Bounds, Grip.Move, dx * step, dy * step);
            Bounds = Placement.OnScreen(Bounds);
            RefreshClock();
            return true;
        }
    }
}
