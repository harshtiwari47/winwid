using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WinWid
{
    internal static class Ui
    {
        internal static readonly Color Canvas = Faces.Hex("F7F8FA"), Ink = Faces.Hex("19212F"),
            Muted = Faces.Hex("596578"), Border = Faces.Hex("DCE1E8"), Orange = Faces.Hex("DE5627");

        internal static Font Font(int px, bool strong = false)
        {
            return new Font(strong ? "Segoe UI Semibold" : "Segoe UI", px, GraphicsUnit.Pixel);
        }

        internal static Label Label(Control parent, string text, int x, int y, int width, int h, int size, bool strong = false)
        {
            var label = new Label { Text = text, ForeColor = Ink, Font = Font(size, strong), UseMnemonic = false,
                Bounds = new Rectangle(x,y,width,h), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            parent.Controls.Add(label);
            return label;
        }

        internal static ActionButton Button(Control parent, string title, int x, int y, int w, int h, Action action)
        {
            var b = new ActionButton { Text = title, Bounds = new Rectangle(x,y,w,h) };
            b.Click += delegate { action(); };
            parent.Controls.Add(b);
            return b;
        }

        internal static void Alert(Exception e)
        {
            MessageBox.Show(e.Message, "WinWid", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    internal class ActionButton : Button
    {
        internal bool Filled, Tab, Selected;
        internal string Badge;
        bool over, pressed;
        internal ActionButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = Ui.Font(14, true);
            DoubleBuffered = true;
        }
        protected override void OnMouseEnter(EventArgs e) { over = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { over = pressed = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; base.OnMouseUp(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color ink = Filled ? Color.White : Ui.Ink;
            if (Badge!=null)
            {
                if (Selected || over) Faces.Box(g,Selected?Faces.Hex("FDECE3"):Ui.Canvas,0,0,Width,Height,10);
                Color accent=Selected?Faces.Hex("A6340D"):Ui.Muted;
                Faces.Box(g,Selected?Ui.Orange:Faces.Hex("B6BFCB"),11,Height/2-4,8,8,4);
                TextRenderer.DrawText(g,Text,Font,new Rectangle(25,0,Width-58,Height),Selected?accent:Ui.Ink,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
                TextRenderer.DrawText(g,Badge,Font,new Rectangle(Width-34,0,28,Height),accent,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
                if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle,-4,-4));
                return;
            }
            if (Tab)
            {
                if (!Selected && !over) ink = Ui.Muted;
                if (Selected) Faces.Box(g, Ui.Orange, 10, Height-4, Width-20, 3, 1.4f);
            }
            else
            {
                Color bg = Filled ? (over ? Faces.Hex("414343") : Ui.Ink) : (over ? Faces.Hex("ECEDE9") : Color.White);
                Faces.Box(g, Filled ? bg : Ui.Border, 0, 0, Width-1, Height-1, 9);
                Faces.Box(g, bg, 1, 1, Width-3, Height-3, 8);
            }
            var r = new Rectangle(0, pressed ? 1 : 0, Width, Height-1);
            TextRenderer.DrawText(g, Text, Font, r, Enabled ? ink : Color.Gray,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle,-4,-4));
        }
    }

    internal sealed class Preview : Control
    {
        internal Func<Size, Bitmap> Draw;
        internal Size Design = new Size(360,180);
        int period = 1;
        long last;
        internal int Period { set { period = value; } }
        internal void Pulse()
        {
            var now = period == 0 ? 0 : DateTime.Now.Ticks / TimeSpan.TicksPerSecond / period;
            if (last != now) { last = now; Invalidate(); }
        }
        internal Preview() { DoubleBuffered = true; ResizeRedraw = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Draw == null) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent.BackColor);
            Faces.Box(g,BackColor,0,0,Width-1,Height-1,15);
            double ratio = Math.Min((Width-52.0)/Design.Width,(Height-32.0)/Design.Height);
            if (ratio <= 0) return;
            int width = Math.Max(1,(int)(ratio*Design.Width)), height = Math.Max(1,(int)(ratio*Design.Height));
            int x = (Width-width)/2, y = (Height-height)/2;
            using (var image = Draw(new Size(width*2,height*2)))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(image, new Rectangle(x,y,width,height));
            }
        }
    }
}
