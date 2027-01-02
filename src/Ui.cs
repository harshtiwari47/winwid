using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WinWid
{
    internal static class Ui
    {
        internal static readonly Color Canvas = Faces.Hex("F7F7FC"), Ink = Faces.Hex("19212F"),
            Muted = Faces.Hex("475468"), Border = Faces.Hex("DCE1E8"), Orange = Faces.Hex("FF723D"), Accent = Faces.Hex("6245E6");

        internal const string Typeface="Segoe UI";
        internal static readonly string Body=DefaultFace();
        static string DefaultFace()
        {
            const string preferred="Segoe UI Semibold";
            using(var face=new Font(preferred,14,FontStyle.Regular,GraphicsUnit.Pixel))
                return face.Name==preferred?preferred:"Segoe UI";
        }
        internal static Font Font(int px, bool strong = false)
        {
            return new Font(strong?Typeface:Body,px,strong?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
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
        internal string Badge, Glyph;
        internal Color Tint, Swatch;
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
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color ink = Filled ? Color.White : Ui.Ink;
            if (Badge!=null)
            {
                var fill=Selected?Ui.Ink:over?Tint:Color.White;
                Faces.Box(g,Selected?Ui.Ink:over?Ui.Accent:Ui.Border,0,0,Width-1,Height-1,21);
                Faces.Box(g,fill,1,1,Width-3,Height-3,20);
                Icons.Draw(g,Glyph,11,11,21,Ui.Ink);
                var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g,Text,Font,new Rectangle(34,0,Width-68,Height-1),Selected?Color.White:Ui.Ink,flags);
                Faces.Box(g,Selected?Faces.Hex("444F68"):Tint,Width-33,11,24,21,10);
                using(var font=Ui.Font(Badge.Length>=3?10:12,true))
                    TextRenderer.DrawText(g,Badge,font,new Rectangle(Width-33,10,24,23),Selected?Color.White:Ui.Ink,
                        TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
                if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle,-4,-4));
                return;
            }
            if (Tab)
            {
                if (!Selected && !over) ink = Ui.Muted;
                if (Selected) Faces.Box(g, Ui.Accent, 10, Height-4, Width-20, 3, 1.4f);
            }
            else
            {
                Color bg = Filled ? (over ? Faces.Hex("5034CA") : Ui.Accent) :
                    (Selected ? Faces.Hex("ECE9FF") : over ? Faces.Hex("F2F1FF") : Color.White);
                if(Selected) ink=Ui.Accent;
                Faces.Box(g, Filled ? bg : Selected ? Ui.Accent : Ui.Border, 0, 0, Width-1, Height-1, 9);
                Faces.Box(g, bg, 1, 1, Width-3, Height-3, 8);
            }
            var r = new Rectangle(0, pressed ? 1 : 0, Width, Height-1);
            if(!Swatch.IsEmpty) {
                Faces.Box(g,Ui.Border,10,Height/2-9,18,18,9);
                Faces.Box(g,Swatch,11,Height/2-8,16,16,8);
                r.X+=22; r.Width-=22;
            } else if(Glyph!=null) {
                int d=19;
                int labelWidth=string.IsNullOrEmpty(Text)?0:TextRenderer.MeasureText(Text,Font).Width+6;
                Icons.Draw(g,Glyph,Math.Max(6,(Width-labelWidth-d)/2),(Height-d)/2,d,ink);
                r.X+=d+6; r.Width-=d+6;
            }
            TextRenderer.DrawText(g, Text, Font, r, Enabled ? ink : Color.Gray,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle,-4,-4));
        }
    }

    internal sealed class EditorPreview : Control
    {
        int period = 1;
        long last=-1;
        Bitmap cached;
        internal void ResetFrame() { ReleaseFrame(); Invalidate(); }
        void ReleaseFrame()
        {
            if(cached!=null) cached.Dispose();
            cached=null;
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) ReleaseFrame();
            base.Dispose(disposing);
        }
        internal Widget Source;
        long Bucket { get { return Source.PreviewBucket(period); } }
        internal int Period { set { period = value; } }
        internal void Pulse()
        {
            if (last != Bucket) Invalidate();
        }
        internal EditorPreview() { DoubleBuffered = true; ResizeRedraw = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Source == null) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent.BackColor);
            using(var path=ClockFace.Rounded(new Rectangle(0,0,Width-1,Height-1),18))
            using(var wash=new LinearGradientBrush(ClientRectangle,
                Faces.Hex(Source.Kind=="text" && Source.Opacity==0?"52689E":"DAD6FF"),
                Faces.Hex(Source.Kind=="text" && Source.Opacity==0?"343059":"FDDED3"),38f))
            using(var dots=new SolidBrush(Color.FromArgb(106,255,255,255))) {
                g.FillPath(wash,path);
                for(int i=12;i<Width-8;i+=16) for(int j=12;j<Height-8;j+=16)
                    g.FillEllipse(dots,i,j,2.2f,2.2f);
            }
            double ratio = Math.Min((Width-52.0)/Source.Width,(Height-32.0)/Source.Height);
            if (ratio <= 0) return;
            int width = Math.Max(1,(int)(ratio*Source.Width)), height = Math.Max(1,(int)(ratio*Source.Height));
            int x = (Width-width)/2, y = (Height-height)/2;
            long bucket=Bucket;
            if(cached!=null && cached.Width==width && cached.Height==height && last==bucket) {
                g.DrawImageUnscaled(cached,x,y);
                return;
            }
            ReleaseFrame();
            try {
                using(var source=Faces.Render(Source,new Size(width*2,height*2),DateTime.Now,false)) {
                    cached=new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using(var target=Graphics.FromImage(cached)) {
                        target.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        target.DrawImage(source,new Rectangle(0,0,width,height));
                    }
                }
                last=bucket;
            }
            catch (Exception ex) {
                ReleaseFrame();
                if(!(ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException)) throw;
                TextRenderer.DrawText(g,"Preview unavailable",Font,ClientRectangle,Ui.Ink,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                return;
            }
            g.DrawImageUnscaled(cached,x,y);
        }
    }
}
