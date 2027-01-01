using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace WinWid
{
    internal enum CardAction { Edit, Add, Position, Options }

    // One native scroll surface. A card's preview, text and controls move
    // together, and cached pixels are reused when Windows exposes a strip.
    internal sealed class GalleryPanel : Panel
    {
        const int Gap=16, Footer=66, MarginX=14;
        const int CacheBytes=24*1024*1024;
        readonly Font title=Ui.Font(15,true), detail=Ui.Font(13);
        readonly Timer idle=new Timer {Interval=16};
        readonly List<Target> targets=new List<Target>();
        readonly List<Card> cards=new List<Card>();
        int columns=1, width=1, height=1, row=1, capacity, cached;
        int hover=-1,pressed=-1,focus;
        long stopped;
        bool desktop;
        internal event Action<Widget,CardAction,Point,int> Activate;
        internal int RenderCount {get;private set;}

        sealed class Card {
            internal Widget Item;
            internal Bitmap Frame;
            internal long Bucket;
            internal bool Dirty;
            internal int Period,First,Count;
            internal Rectangle Image;
        }
        sealed class Target {
            internal int Index;
            internal CardAction Action;
            internal string Name;
            internal Rectangle Bounds;
        }

        internal GalleryPanel()
        {
            AccessibleName="Widgets";
            AutoScroll=true;
            DoubleBuffered=true;
            BackColor=Ui.Canvas;
            SetStyle(ControlStyles.Selectable|ControlStyles.Opaque,true);
            idle.Tick+=Warm;
            AccessibleDescription="Use arrows to select an action, then press Enter.";
        }

        void Drop(Card card)
        {
            if(card.Frame==null) return;
            card.Frame.Dispose();
            card.Frame=null;
            cached--;
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) {
                idle.Dispose();
                foreach(var card in cards) Drop(card);
                title.Dispose();
                detail.Dispose();
            }
            base.Dispose(disposing);
        }

        internal void Bind(Widget[] items,bool active)
        {
            idle.Stop();
            foreach(var card in cards) Drop(card);
            cards.Clear();
            targets.Clear();
            hover=pressed=-1;
            focus=0;
            stopped=0;
            Cursor=Cursors.Default;
            desktop=active;
            AutoScrollPosition=Point.Empty;
            TabStop=items.Length!=0;
            columns=Math.Max(2,Math.Min(4,(Width+Gap)/280));
            int preview=Math.Max(148,Math.Min(204,(Height-2*(Footer+Gap))/2));
            height=preview+Footer;
            row=height+Gap;
            int total=Math.Max(0,((items.Length+columns-1)/columns)*row-Gap);
            int room=Width-(total>Height?SystemInformation.VerticalScrollBarWidth+5:0);
            width=Math.Max(1,(room-Gap*(columns-1))/columns);
            capacity=Math.Max(columns*((Height+row-1)/row+1),CacheBytes/(width*height*4));
            AutoScrollMinSize=new Size(0,total);
            for(int i=0;i<items.Length;i++) {
                var w=items[i];
                var card=new Card {Item=w,Period=w.Period,First=targets.Count};
                var design=w.Bounds.Size;
                double scale=Math.Min((width-50.0)/design.Width,(preview-26.0)/design.Height);
                int iw=Math.Max(1,(int)(design.Width*scale)),ih=Math.Max(1,(int)(design.Height*scale));
                card.Image=new Rectangle((width-iw)/2,(preview-ih)/2+4,iw,ih);
                cards.Add(card);
                targets.Add(new Target {Index=i,Action=CardAction.Edit,Name="Edit "+w.Name,Bounds=new Rectangle(0,0,width,preview)});
                int x=width-MarginX-36,y=preview+15;
                if(desktop || !string.IsNullOrEmpty(w.Pack))
                    targets.Add(new Target {Index=i,Action=CardAction.Options,Name="Options for "+w.Name,
                        Bounds=new Rectangle(desktop?x:x-41,y,36,36)});
                targets.Add(new Target {Index=i,Action=desktop?CardAction.Position:CardAction.Add,
                    Name=(desktop?"Position ":"Add ")+w.Name,Bounds=new Rectangle(desktop?x-41:x,y,36,36)});
                card.Count=targets.Count-card.First;
            }
            Invalidate();
            if(Visible && items.Length>0) idle.Start();
        }

        int ScrollY {get{return -AutoScrollPosition.Y;}}
        int First {get{return Math.Min(cards.Count,ScrollY/row*columns);}}
        int End {get{return Math.Min(cards.Count,((ScrollY+ClientSize.Height+row-1)/row)*columns);}}
        Rectangle Box(int index)
        {
            return new Rectangle(index%columns*(width+Gap),index/columns*row-ScrollY,width,height);
        }
        Rectangle BoundsOf(Target t)
        {
            Rectangle rect=t.Bounds;
            rect.Offset(Box(t.Index).Location);
            return rect;
        }

        internal bool HasMarquee {
            get {
                for(int i=First,end=End;i<end;i++) if(cards[i].Item.Marquee) return true;
                return false;
            }
        }
        internal void RefreshItem(Widget w)
        {
            int i=cards.FindIndex(c=>c.Item==w);
            if(i<0) return;
            cards[i].Dirty=true;
            if(i>=First && i<End) Invalidate(Box(i));
        }
        internal void Pulse(bool mediaOnly)
        {
            if(!Visible || Widget.GetTickCount64()<stopped) return;
            for(int i=First,end=End;i<end;i++) {
                var c=cards[i];
                if(mediaOnly && !c.Item.Marquee) continue;
                if(c.Frame!=null && c.Bucket!=c.Item.PreviewBucket(c.Period)) {
                    c.Dirty=true;
                    Invalidate(Box(i));
                }
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if(Visible && cards.Count>0) idle.Start();
            else {
                idle.Stop();
                foreach(var card in cards) Drop(card);
            }
        }
        protected override void OnScroll(ScrollEventArgs e)
        {
            base.OnScroll(e);
            Scrolling();
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Scrolling();
            base.OnMouseWheel(e);
        }
        void Scrolling()
        {
            stopped=Widget.GetTickCount64()+110;
            SetHover(-1);
            pressed=-1;
            if(Visible) idle.Start();
        }

        // Warm nearby cards only while idle. GDI+ objects stay on the UI thread.
        void Warm(object sender,EventArgs e)
        {
            if(!Visible || cards.Count==0) {idle.Stop();return;}
            long start=Widget.GetTickCount64();
            if(start<stopped) return;
            if(stopped!=0) {
                stopped=0;
                Pulse(false);
                SetHover(Hit(PointToClient(Cursor.Position)));
            }
            int first=First;
            int budget=Math.Min(cards.Count,capacity);
            int lower=Math.Max(0,Math.Min((first+End-budget)/2,cards.Count-budget));
            int count=0;
            for(int i=lower;i<lower+budget;i++) {
                if(cards[i].Frame!=null) continue;
                Frame(i,2*lower+budget-1);
                if(++count>=3 || Widget.GetTickCount64()-start>=4) return;
            }
            idle.Stop();
        }

        Bitmap Frame(int i,int twiceCenter)
        {
            var c=cards[i];
            if(c.Frame!=null) {
                if(c.Dirty) using(var g=Graphics.FromImage(c.Frame)) PaintPreview(g,c);
                return c.Frame;
            }
            if(cached>=capacity) {
                int far=-1;
                for(int k=0;k<cards.Count;k++)
                    if(cards[k].Frame!=null && (far<0 || Math.Abs(2*k-twiceCenter)>Math.Abs(2*far-twiceCenter))) far=k;
                if(far>=0) Drop(cards[far]);
            }
            // Use one opaque surface for the whole card, including the label strip.
            var frame=new Bitmap(width,height,PixelFormat.Format32bppRgb);
            try {
                using(var g=Graphics.FromImage(frame)) PaintCard(g,c);
                cached++;
                return c.Frame=frame;
            } catch {frame.Dispose();throw;}
        }
        void PaintCard(Graphics g,Card c)
        {
            var w=c.Item;
            g.Clear(Ui.Canvas);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int preview=height-Footer;
            Faces.Box(g,Ui.Border,0,0,width-1,height-1,18);
            Faces.Box(g,Color.White,1,1,width-3,height-3,17);
            PaintPreview(g,c);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int room=width-2*MarginX-46-(c.Count==3?41:0);
            string caption=desktop?w.Width+" × "+w.Height:w.Label=="Default"?w.Category:w.Label+"  ·  "+w.Category;
            using(var text=new StringFormat(StringFormat.GenericTypographic) {
                FormatFlags=StringFormatFlags.NoWrap, LineAlignment=StringAlignment.Center,
                Trimming=StringTrimming.EllipsisCharacter })
            using(var ink=new SolidBrush(Ui.Ink))
            using(var muted=new SolidBrush(Ui.Muted)) {
                g.DrawString(w.Name,title,ink,new RectangleF(MarginX,preview+9,room,24),text);
                g.DrawString(caption,detail,muted,new RectangleF(MarginX,preview+32,room,22),text);
            }
            for(int j=1;j<c.Count;j++) DrawAction(g,targets[c.First+j].Action,targets[c.First+j].Bounds,false);
        }

        void PaintPreview(Graphics g,Card c)
        {
            var w=c.Item;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Faces.Box(g,w.Minimal?Faces.Hex("E6E6E0"):Manager.Tint(w.Kind),6,6,width-13,height-Footer-6,13);
            try {
                using(var image=Faces.Render(w,c.Image.Size,DateTime.Now,false))
                    g.DrawImageUnscaled(image,c.Image.Location);
            } catch(Exception ex) {
                if(!(ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException)) throw;
                TextRenderer.DrawText(g,"Preview unavailable",detail,c.Image,Ui.Muted,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            }
            c.Bucket=w.PreviewBucket(c.Period);
            c.Dirty=false;
            RenderCount++;
        }

        static void DrawAction(Graphics g,CardAction action,Rectangle r,bool hot)
        {
            bool more=action==CardAction.Options;
            var ink=hot?Color.White:more?Ui.Muted:Ui.Accent;
            Faces.Box(g,hot?Ui.Accent:more?Ui.Canvas:Faces.Hex("EEEAFE"),r.X,r.Y,r.Width,r.Height,18);
            if(action==CardAction.Position) Icons.Draw(g,"move",r.X+8,r.Y+8,20,ink);
            else if(more) {
                using(var b=new SolidBrush(ink)) for(int j=0;j<3;j++) g.FillEllipse(b,r.X+10+j*6,r.Y+16,4,4);
            } else {
                using(var p=new Pen(ink,2)) {
                    p.StartCap=p.EndCap=LineCap.Round;
                    g.DrawLine(p,r.X+11,r.Y+18,r.X+25,r.Y+18);
                    g.DrawLine(p,r.X+18,r.Y+11,r.X+18,r.Y+25);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Ui.Canvas);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int i=First,end=End;i<end;i++) {
                var box=Box(i);
                if(!e.ClipRectangle.IntersectsWith(box)) continue;
                g.DrawImageUnscaled(Frame(i,First+end-1),box.Location);
                var c=cards[i];
                if(hover>=c.First && hover<c.First+c.Count) {
                    var t=targets[hover];
                    if(t.Action==CardAction.Edit) {
                        using(var outline=ClockFace.Rounded(new Rectangle(box.X+1,box.Y+1,width-3,height-3),17))
                        using(var p=new Pen(Ui.Accent,1.6f)) g.DrawPath(p,outline);
                    } else DrawAction(g,t.Action,BoundsOf(t),true);
                }
                if(Focused && ShowFocusCues && focus>=c.First && focus<c.First+c.Count)
                    ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(BoundsOf(targets[focus]),-4,-4));
            }
            base.OnPaint(e);
        }

        int Hit(Point location)
        {
            if(!ClientRectangle.Contains(location)) return -1;
            int column=location.X/(width+Gap);
            int i=(location.Y+ScrollY)/row*columns+column;
            if(column>=columns || i>=cards.Count || !Box(i).Contains(location)) return -1;
            var card=cards[i];
            for(int j=1;j<card.Count;j++)
                if(BoundsOf(targets[card.First+j]).Contains(location)) return card.First+j;
            return card.First;
        }
        void Repaint(int index)
        {
            if(index>=0 && index<targets.Count) Invalidate(Box(targets[index].Index));
        }
        void SetHover(int next)
        {
            if(hover==next) return;
            Repaint(hover);
            hover=next;
            Cursor=hover>=0?Cursors.Hand:Cursors.Default;
            Repaint(hover);
        }
        protected override void OnMouseMove(MouseEventArgs e) {base.OnMouseMove(e);if(stopped==0) SetHover(Hit(e.Location));}
        protected override void OnMouseLeave(EventArgs e) {base.OnMouseLeave(e);SetHover(-1);}
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            pressed=e.Button==MouseButtons.Left?Hit(e.Location):-1;
            if(pressed>=0) {Repaint(focus);focus=pressed;Focus();Repaint(focus);}
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int old=pressed;
            pressed=-1;
            if(e.Button==MouseButtons.Left && old>=0 && Hit(e.Location)==old) InvokeTarget(old,e.Location);
        }
        void InvokeTarget(int index,Point? click)
        {
            var t=targets[index];
            var c=cards[t.Index];
            var rect=BoundsOf(t);
            Point point=new Point(rect.Left,rect.Bottom);
            if(t.Action==CardAction.Edit) {
                point=click??new Point(-1,-1);
                point.Offset(-rect.Left-c.Image.X,-rect.Top-c.Image.Y);
            }
            int button=t.Action==CardAction.Edit && desktop && c.Item.Interactive && new Rectangle(Point.Empty,c.Image.Size).Contains(point)?
                Faces.Hit(c.Item,c.Image.Size,point):-1;
            if(Activate!=null) Activate(c.Item,t.Action,point,button);
        }

        protected override bool IsInputKey(Keys key)
        {
            return (key>=Keys.PageUp && key<=Keys.Down) || key==Keys.Enter || base.IsInputKey(key);
        }
        protected override void OnGotFocus(EventArgs e) {base.OnGotFocus(e);Repaint(focus);}
        protected override void OnLostFocus(EventArgs e) {base.OnLostFocus(e);Repaint(focus);}
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if(targets.Count==0) return;
            int next=focus;
            var t=targets[focus];
            switch(e.KeyCode) {
                case Keys.Enter: case Keys.Space: e.Handled=true;InvokeTarget(focus,null);return;
                case Keys.Left: next--;break;
                case Keys.Right: next++;break;
                case Keys.Home: next=0;break;
                case Keys.End: next=targets.Count-1;break;
                case Keys.Up: case Keys.Down: case Keys.PageUp: case Keys.PageDown:
                    int rows=e.KeyCode==Keys.PageUp || e.KeyCode==Keys.PageDown?Math.Max(1,ClientSize.Height/row):1;
                    int dir=e.KeyCode==Keys.Up || e.KeyCode==Keys.PageUp?-1:1;
                    var dest=cards[Math.Max(0,Math.Min(cards.Count-1,t.Index+dir*columns*rows))];
                    next=dest.First+Math.Min(dest.Count-1,focus-cards[t.Index].First);
                    break;
                default:return;
            }
            e.Handled=true;
            Repaint(focus);
            focus=Math.Max(0,Math.Min(targets.Count-1,next));
            var box=Box(targets[focus].Index);
            if(box.Top<0) AutoScrollPosition=new Point(0,ScrollY+box.Top);
            else if(box.Bottom>ClientSize.Height) AutoScrollPosition=new Point(0,ScrollY+box.Bottom-ClientSize.Height);
            Repaint(focus);
            AccessibilityNotifyClients(AccessibleEvents.Focus,focus);
        }

        protected override AccessibleObject CreateAccessibilityInstance() {return new GalleryAccess(this);}
        sealed class GalleryAccess : ControlAccessibleObject
        {
            readonly GalleryPanel grid;
            internal GalleryAccess(GalleryPanel panel):base(panel){grid=panel;}
            public override int GetChildCount(){return grid.targets.Count==0?base.GetChildCount():grid.targets.Count;}
            public override AccessibleObject GetChild(int i)
            {
                if(grid.targets.Count==0) return base.GetChild(i);
                return i<0 || i>=grid.targets.Count?null:new ActionAccess(grid,grid.targets[i]);
            }
            public override AccessibleObject HitTest(int x,int y)
            {
                int index=grid.Hit(grid.PointToClient(new Point(x,y)));
                return index<0?base.HitTest(x,y):GetChild(index);
            }
        }
        sealed class ActionAccess : AccessibleObject
        {
            readonly GalleryPanel grid;
            readonly Target target;
            internal ActionAccess(GalleryPanel owner,Target t){grid=owner;target=t;}
            public override string Name {get{return target.Name;}}
            public override AccessibleRole Role {get{return AccessibleRole.PushButton;}}
            public override AccessibleObject Parent {get{return grid.AccessibilityObject;}}
            public override string DefaultAction {get{return "Press";}}
            public override Rectangle Bounds {get{return grid.RectangleToScreen(grid.BoundsOf(target));}}
            public override AccessibleStates State {
                get {
                    if(!grid.ClientRectangle.IntersectsWith(grid.BoundsOf(target))) return AccessibleStates.Offscreen;
                    return grid.Focused && grid.targets.IndexOf(target)==grid.focus?AccessibleStates.Focused:AccessibleStates.Focusable;
                }
            }
            public override void DoDefaultAction()
            {
                int i=grid.targets.IndexOf(target);
                if(i>=0 && grid.Enabled) grid.InvokeTarget(i,null);
            }
        }
    }
}
