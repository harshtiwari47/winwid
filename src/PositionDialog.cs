using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed class PositionDialog : Form
    {
        readonly Screen[] screens = Screen.AllScreens.OrderByDescending(s => s.Primary).ToArray();
        readonly ComboBox monitor = new ComboBox();
        readonly NumericUpDown left, top;
        readonly Label info;
        readonly Map map;
        readonly Size requestedSize;
        readonly Rectangle[] occupied;
        bool syncing;
        Rectangle area;
        internal Rectangle Result { get; private set; }

        internal PositionDialog(Widget widget, IEnumerable<Widget> others, bool desktop)
        {
            requestedSize = widget.Bounds.Size;
            occupied = (others ?? new Widget[0]).Where(w => w.Id != widget.Id)
                .Select(w => Placement.OnScreen(w.Bounds)).ToArray();
            Text = "WinWid   •   Position widget";
            BackColor = Ui.Canvas;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(740, 488);
            Font = Ui.Font(15);
            Ui.Label(this,"Position",24,12,165,46,27,true);
            var name = Ui.Label(this,widget.Name,197,17,516,38,16);
            name.TextAlign = ContentAlignment.MiddleRight;
            name.ForeColor = Ui.Muted;

            monitor.AccessibleName = "Monitor";
            monitor.DropDownStyle = ComboBoxStyle.DropDownList;
            monitor.Bounds = new Rectangle(27,73,416,32);
            Controls.Add(monitor);
            foreach (var screen in screens)
            {
                var r = screen.Bounds;
                monitor.Items.Add(screen.DeviceName.Replace(@"\\.\DISPLAY","Display ") + "     " +
                    r.Width + " × " + r.Height + (screen.Primary ? "     •     Primary" : ""));
            }
            map = new Map { Bounds = new Rectangle(27,119,416,244), AccessibleName = "Position preview" };
            Controls.Add(map);
            map.MoveTo = (x,y) => Set(Placement.At(area,requestedSize,x,y));
            info = Ui.Label(this,"",25,368,425,43,13);

            Ui.Label(this,"Quick placement",467,70,230,33,16,true);
            var labels = new[] { "↖", "↑", "↗", "←", "•", "→", "↙", "↓", "↘" };
            var names = new[] { "Top left","Top center","Top right","Middle left","Center","Middle right",
                "Bottom left","Bottom center","Bottom right" };
            for (int i = 0; i < 9; i++)
            {
                int index = i;
                var button = Ui.Button(this,labels[i],470 + (i%3)*83,119 + (i/3)*47,77,41,
                    delegate { Set(Placement.Preset(area, requestedSize, index)); });
                button.AccessibleName = names[i];
                button.Font = new Font("Segoe UI Symbol",21,GraphicsUnit.Pixel);
            }
            left = Coordinate("X from left",470);
            top = Coordinate("Y from top",599);
            Ui.Label(this,"Pixels from the top left of the usable screen area.",467,348,248,52,13).ForeColor = Ui.Muted;

            if (desktop)
                Ui.Button(this,"Drag on desktop",27,422,158,42,delegate { DialogResult = DialogResult.Retry; });
            CancelButton = Ui.Button(this,"Cancel",469,422,95,42,delegate { DialogResult = DialogResult.Cancel; });
            var apply = Ui.Button(this,desktop ? "Save position" : "Use position",574,422,140,42,delegate {
                ReadFields();
                DialogResult = DialogResult.OK;
            });
            apply.Filled = true;
            AcceptButton = apply;
            Result = Placement.OnScreen(widget.Bounds);
            var current = Screen.FromRectangle(Result);
            monitor.SelectedIndex = Math.Max(0, Array.FindIndex(screens, s => s.DeviceName == current.DeviceName));
            area = screens[monitor.SelectedIndex].WorkingArea;
            Set(Result);
            monitor.SelectedIndexChanged += delegate {
                int x = Result.X - area.Left, y = Result.Y - area.Top;
                area = screens[monitor.SelectedIndex].WorkingArea;
                Set(Placement.At(area,requestedSize,x,y));
            };
        }

        NumericUpDown Coordinate(string caption, int x)
        {
            Ui.Label(this,caption,x-3,271,120,27,14,true);
            var field = new NumericUpDown { Bounds = new Rectangle(x,305,113,34), AccessibleName = caption,
                Font = Ui.Font(17) };
            Controls.Add(field);
            field.ValueChanged += delegate { if (!syncing) ReadFields(); };
            return field;
        }

        void ReadFields()
        {
            Set(Placement.At(area,requestedSize,(int)left.Value,(int)top.Value));
        }

        void Set(Rectangle bounds)
        {
            syncing = true;
            Result = bounds;
            left.Maximum = area.Width - bounds.Width;
            top.Maximum = area.Height - bounds.Height;
            left.Value = bounds.Left - area.Left;
            top.Value = bounds.Top - area.Top;
            syncing = false;
            bool overlap = occupied.Any(r => r.IntersectsWith(bounds));
            info.Text = overlap ? "Overlaps another widget. Drag the orange box to adjust." :
                "Click anywhere in the preview or drag the orange box.";
            info.ForeColor = overlap ? Ui.Orange : Ui.Muted;
            map.UpdatePosition(area, bounds, occupied);
        }

        sealed class Map : Control
        {
            Rectangle screen, selected;
            Rectangle[] others;
            RectangleF display;
            PointF offset;
            float scale;
            bool dragging;
            internal Action<int,int> MoveTo;

            internal Map() { DoubleBuffered = true; Cursor = Cursors.Cross; }
            internal void UpdatePosition(Rectangle area, Rectangle widget, Rectangle[] occupied)
            {
                screen = area;
                selected = widget;
                others = occupied;
                scale = Math.Min((Width-12f)/screen.Width, (Height-12f)/screen.Height);
                display = new RectangleF((Width-screen.Width*scale)/2, (Height-screen.Height*scale)/2,
                    screen.Width*scale, screen.Height*scale);
                Invalidate();
            }

            RectangleF Project(Rectangle r)
            {
                return new RectangleF(display.Left + (r.Left-screen.Left)*scale,
                    display.Top + (r.Top-screen.Top)*scale,r.Width*scale,r.Height*scale);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Ui.Canvas);
                using (var bg = new SolidBrush(Faces.Hex("E5E9E9"))) g.FillRectangle(bg,display);
                using (var muted = new SolidBrush(Faces.Hex("B6C1C3")))
                    foreach (var r in others)
                        if (screen.IntersectsWith(r)) g.FillRectangle(muted,Project(Rectangle.Intersect(screen,r)));
                using (var line = new Pen(Color.White,1) { DashStyle = DashStyle.Dash })
                {
                    float x = display.Left + display.Width/2, y = display.Top + display.Height/2;
                    g.DrawLine(line,x,display.Top,x,display.Bottom);
                    g.DrawLine(line,display.Left,y,display.Right,y);
                }
                var box = Project(selected);
                Faces.Box(g,Ui.Orange,box.X,box.Y,box.Width,box.Height,Math.Min(5,box.Height/3));
                if (box.Width > 22)
                    for (int i = -1; i <= 1; i++)
                        g.FillEllipse(Brushes.White,box.X+box.Width/2+i*5-1.5f,box.Y+box.Height/2-1.5f,3,3);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left || !display.Contains(e.X,e.Y)) return;
                var box = Project(selected);
                offset = box.Contains(e.X,e.Y) ? new PointF(e.X-box.Left,e.Y-box.Top) : new PointF(box.Width/2,box.Height/2);
                dragging = Capture = true;
                OnMouseMove(e);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                Cursor = dragging || Project(selected).Contains(e.X,e.Y) ? Cursors.SizeAll : Cursors.Cross;
                if (dragging) MoveTo((int)Math.Round((e.X-display.Left-offset.X)/scale),
                    (int)Math.Round((e.Y-display.Top-offset.Y)/scale));
            }

            protected override void OnMouseUp(MouseEventArgs e) { dragging = Capture = false; }
            protected override void OnMouseCaptureChanged(EventArgs e) { if (!Capture) dragging = false; }
        }
    }
}
