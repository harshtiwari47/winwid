using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinWid
{
    internal static partial class Faces
    {
        internal static Rectangle ActionBounds(Size size,int index)
        {
            int h=Math.Max(4,(int)(size.Height*.21)),w=Math.Max(6,(int)(size.Width*.24));
            int x=(int)(size.Width*(.5f+(index-1)*.287f));
            return new Rectangle(x-w/2,(int)(size.Height*.69f),w,h);
        }
        internal static Rectangle ControlBox(Widget w,Size s,int i)
        {
            if(w.Kind=="controls" || w.Kind=="charge") return QuickPanel.Bounds(w,s,i);
            if(w.Kind=="pet") return i==0?new Rectangle((int)(s.Width*.575f),(int)(s.Height*.774f),(int)(s.Width*.346f),(int)(s.Height*.14f)):Rectangle.Empty;
            bool album=w.Kind=="media" && w.Variant==3;
            if(w.CompactFocus) return ActionBounds(s,i);
            if(album || (w.Kind=="pomodoro" && w.Variant>=3) || w.Kind=="room") {
                float width=i==1?.35f:.19f;
                return new Rectangle((int)(s.Width*(.5f+(i-1)*.31f-width/2)),(int)(s.Height*(album?.79f:.796f)),(int)(s.Width*width),(int)(s.Height*.134f));
            }
            return ActionBounds(s,i);
        }
        static float NoteHeader(float width,float height)
        {
            return Math.Min(height*.29f,width*.30f);
        }
        internal static int Rows(Widget widget)
        {
            int capacity=Math.Max(2,(int)((widget.Height*.95f-NoteHeader(widget.Width,widget.Height))/35));
            return Math.Min(Math.Min(12,capacity),Math.Max(3,widget.Lines.Length));
        }
        // A 500-character note can never use these indices for editable rows.
        internal const int PreviousPage=501,NextPage=502;
        internal static Rectangle NoteBox(Widget w,Size s,int index)
        {
            float header=NoteHeader(s.Width,s.Height);
            if(index==PreviousPage || index==NextPage) {
                int side=(int)Math.Min(header*.82f,s.Width*.11f);
                return new Rectangle((int)(s.Width*(index==PreviousPage?.46f:.73f))-side/2,
                    (int)(header-side)/2,side,side);
            }
            if(index==0) {
                int d=(int)Math.Min(header*.74f,s.Width*.135f);
                return new Rectangle((int)(s.Width*.94f)-d,(int)(header-d)/2,d,d);
            }
            float step=Math.Min((s.Height*.95f-header)/Rows(w),s.Width*.19f);
            return new Rectangle((int)(s.Width*.055f),(int)(header+(index-1)*step),
                (int)(s.Width*.89f),Math.Max(1,(int)(step*.88f)));
        }
        internal static int Hit(Widget w,Size size,Point p)
        {
            if(w.Kind=="note") {
                if(w.LastNotePage>0) {
                    if(NoteBox(w,size,PreviousPage).Contains(p)) return PreviousPage;
                    if(NoteBox(w,size,NextPage).Contains(p)) return NextPage;
                }
                int start=w.NoteStart,n=Math.Min(w.Lines.Length-start,Rows(w));
                for(int i=0;i<=n;i++) if(NoteBox(w,size,i).Contains(p)) return i==0?0:start+i;
            } else for(int i=0;i<(w.Kind=="controls"?5:w.Kind=="charge"?1:3);i++) {
                if(w.Kind=="media" && !Playback.Available(i)) continue;
                if(ControlBox(w,size,i).Contains(p)) return i;
            }
            return -1;
        }
        static void Notes(Graphics g,Widget w,Size s)
        {
            var lines=w.Lines;
            Color ink=w.Foreground.HasValue?Rgb(w.Foreground.Value):w.Theme==5?Color.White:Ink;
            int start=w.NoteStart,n=Math.Min(Rows(w),lines.Length-start);
            if(w.LastNotePage>0) {
                for(int index=PreviousPage;index<=NextPage;index++) {
                    var box=NoteBox(w,s,index);
                    float x=box.Left+box.Width*.5f,y=box.Top+box.Height*.5f;
                    float a=box.Width*.16f,dx=index==PreviousPage?a:-a;
                    bool enabled=index==PreviousPage?start>0:start+n<lines.Length;
                    Box(g,Color.FromArgb(enabled?30:10,ink),box.Left,box.Top,box.Width,box.Height,box.Width/2f);
                    using(var pen=new Pen(Color.FromArgb(enabled?255:85,ink),Math.Max(1,a*.46f)) {StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
                        g.DrawLines(pen,new[]{new PointF(x+dx*.45f,y-a),new PointF(x-dx*.55f,y),new PointF(x+dx*.45f,y+a)});
                }
            }
            for(int i=0;i<=n;i++) {
                Rectangle r=NoteBox(w,s,i);
                if(i==0) {
                    using(var b=new SolidBrush(ink)) g.FillEllipse(b,r);
                    int x=r.X+r.Width/2,y=r.Y+r.Height/2,radius=r.Height/5;
                    using(var pen=new Pen(ink.GetBrightness()>.6f?Ink:Color.White,Math.Max(1,radius*.34f))) {
                        g.DrawLine(pen,x-radius,y,x+radius,y); g.DrawLine(pen,x,y-radius,x,y+radius);
                    }
                    continue;
                }
                bool done=lines[start+i-1].StartsWith("✓ ",StringComparison.Ordinal);
                Box(g,Color.FromArgb(done?24:81,Color.White),r.X,r.Y,r.Width,r.Height,r.Height*.22f);
                float d=Math.Min(r.Width*.065f,r.Height*.49f),x0=r.X+d*.5f,y0=r.Y+(r.Height-d)/2;
                using(var pen=new Pen(Color.FromArgb(180,ink),Math.Max(1,d*.1f))) {
                    if(done) {
                        using(var check=new SolidBrush(Hex("238765"))) g.FillEllipse(check,x0,y0,d,d);
                        pen.Color=Color.White;
                        g.DrawLines(pen,new[]{new PointF(x0+.2f*d,y0+.48f*d),new PointF(x0+.44f*d,y0+.7f*d),new PointF(x0+.8f*d,y0+.27f*d)});
                    } else g.DrawEllipse(pen,x0,y0,d,d);
                }
                string line=done?lines[start+i-1].Substring(2):lines[start+i-1];
                using(var font=w.Type(Math.Max(2,Math.Min(r.Height*.68f,Math.Min(r.Height*.53f,r.Width*.072f)*(w.Scale==0?1:w.Scale*.01f))),false,done))
                using(var fmt=new StringFormat {LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
                using(var brush=new SolidBrush(Color.FromArgb(done?150:255,ink)))
                    g.DrawString(line,font,brush,new RectangleF(x0+d*1.55f,r.Y,r.Width-d*2.6f,r.Height),fmt);
            }
        }
        internal static void Buttons(Graphics g,Widget w,Size size)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if(w.Kind=="controls" || w.Kind=="charge") return;
            if(w.Kind=="note"){ Notes(g,w,size); return; }
            bool music=w.Kind=="media";
            var actions=w.Actions;
            for(int i=0;i<3;i++) {
                if(music && !Playback.Available(i)) continue;
                var r=ControlBox(w,size,i);
                if(r.IsEmpty) continue;
                if(w.Kind=="pet" || w.Kind=="room" || (w.Kind=="pomodoro" && w.Variant>=3 && !w.CompactFocus) || (music && w.Variant==3 && i==1)) {
                    string label=w.Kind=="pet"?"Log meal":w.Kind=="room"?(i==1?(w.Theme==0?"°F / °C":"°C / °F"):i==0?"−":"+"):actions[i];
                    bool light=i==1 || w.Kind=="pet";
                    Box(g,light?Color.White:Color.FromArgb(49,Color.White),r.X,r.Y,r.Width,r.Height,r.Height/2f);
                    using(var font=w.Type(Math.Max(3,(int)Math.Min(r.Height*.434f,r.Width/(label.Length*.64f+1))),true))
                    using(var fmt=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
                        g.DrawString(label,font,light?Brushes.Black:Brushes.White,r,fmt);
                    continue;
                }
                bool primary=i==(w.Kind=="water"?2:1);
                bool pale=w.Background.HasValue && Rgb(w.Background.Value).GetBrightness()>.68f;
                Color fill=primary?Color.White:pale?Color.FromArgb(42,23,44,91):Color.FromArgb(64,165,194,235);
                Box(g,fill,r.X,r.Y,r.Width,r.Height,Math.Min(r.Width,r.Height)*.5f);
                float x=r.X+r.Width/2f,y=r.Y+r.Height/2f,a=Math.Min(r.Height,r.Width)*.21f;
                using(var brush=new SolidBrush(primary || pale?Hex("192543"):Color.White))
                using(var pen=new Pen(brush,Math.Max(1,a*.28f)) { StartCap=LineCap.Round,EndCap=LineCap.Round })
                {
                    if(music) {
                        if(i==1 && Playback.Info[0]=="playing") {
                            g.FillRectangle(brush,x-.7f*a,y-a,a*.48f,2*a);
                            g.FillRectangle(brush,x+.22f*a,y-a,a*.48f,2*a);
                        } else {
                            float d=i==0?-a:a;
                            g.FillPolygon(brush,new[]{new PointF(x-.75f*d,y-a),new PointF(x+.8f*d,y),new PointF(x-.75f*d,y+a)});
                            if(i!=1) g.DrawLine(pen,x+d,y-a,x+d,y+a);
                        }
                    } else if(i==1 || w.TimerFace) {
                        using(var font=w.Type(Math.Max(5,(int)Math.Min(r.Height*.44f,r.Width*.23f)),true))
                        using(var fmt=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                            g.DrawString(actions[i],font,brush,r,fmt);
                    } else {
                        g.DrawLine(pen,x-a,y,x+a,y);
                        if(i==2) g.DrawLine(pen,x,y-a,x,y+a);
                    }
                }
            }
        }
    }

    // Explorer's icon view covers the ordinary click-through widget surfaces.
    // This non-activating window contains only the active controls. Transparent
    // pixels on layered windows let clicks pass through to the desktop.
    internal sealed class DesktopButtons : NativeWindow, IDisposable
    {
        [DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
        readonly Action<int> invoke;
        readonly Size size;
        readonly Widget item;
        int pressed=-1;
        byte intent;
        internal DesktopButtons(Desktop desktop,Rectangle bounds,Widget w,Action<int> action)
        {
            item=w;
            size=bounds.Size;
            invoke=action;
            CreateHandle(new CreateParams { Style=unchecked((int)0x80000000), ExStyle=0x08080080,
                X=bounds.Left,Y=bounds.Top,Width=bounds.Width,Height=bounds.Height });
            try {
                Paint(w);
                Place(desktop,bounds,true);
            } catch { Dispose(); throw; }
        }

        internal void Place(Desktop desktop,Rectangle bounds,bool initial)
        {
            var shell=GetAncestor(desktop.View,2);
            if(!initial && Desktop.IsWindowVisible(Handle) && Desktop.Above(Handle,shell)) return;
            var previous=Desktop.GetWindow(shell,3);
            if(previous==Handle) previous=Desktop.GetWindow(Handle,3);
            if(!SetWindowPos(Handle,previous,bounds.Left,bounds.Top,size.Width,size.Height,0x0050))
                throw new InvalidOperationException("Cannot place interactive controls.");
        }

        internal void Paint(Widget w)
        {
            using(var bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb)) {
                // Paint the visible controls with the widget so Show Desktop cannot
                // separate the labels from their backgrounds. Only hit regions live here.
                using(var g=Graphics.FromImage(bitmap))
                using(var hit=new SolidBrush(Color.FromArgb(1,0,0,0))) {
                    if(w.Kind=="note" && w.LastNotePage>0) {
                        g.FillRectangle(hit,Faces.NoteBox(w,size,Faces.PreviousPage));
                        g.FillRectangle(hit,Faces.NoteBox(w,size,Faces.NextPage));
                    }
                    int n=w.Kind=="note"?Math.Min(w.Lines.Length-w.NoteStart,Faces.Rows(w))+1:w.Kind=="controls"?5:w.Kind=="charge"?1:3;
                    for(int i=0;i<n;i++) {
                        if(w.Kind=="media" && !Playback.Available(i)) continue;
                        var r=w.Kind=="note"?Faces.NoteBox(w,size,i):Faces.ControlBox(w,size,i);
                        if(!r.IsEmpty) g.FillRectangle(hit,r);
                    }
                }
                Surface.PaintBitmap(Handle,bitmap);
            }
        }

        internal int Hit(Point p)
        {
            return Faces.Hit(item,size,p);
        }

        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x21) { m.Result=(IntPtr)3; return; }
            if(m.Msg==0x20) { Cursor.Current=Cursors.Hand; m.Result=(IntPtr)1; return; }
            if(m.Msg==0x205 && item.Kind=="controls" && Hit(new Point(unchecked((int)m.LParam.ToInt64())))==0) {
                QuickPanel.WifiDetails();
                return;
            }
            if(m.Msg==0x201 || m.Msg==0x202) {
                int point=unchecked((int)m.LParam.ToInt64());
                int hit=Hit(new Point((short)point,(short)(point>>16)));
                if(m.Msg==0x201) {
                    pressed=hit;
                    if(item.Kind=="media" && hit>=0) intent=Playback.Command(hit);
                }
                else {
                    bool valid=pressed>=0 && hit==pressed;
                    pressed=-1;
                    if(valid && (item.Kind!="media" || intent==Playback.Command(hit))) invoke(hit);
                }
                return;
            }
            base.WndProc(ref m);
        }

        public void Dispose() { if(Handle!=IntPtr.Zero) DestroyHandle(); }
    }
}
