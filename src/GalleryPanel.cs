using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.IO;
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
        const int Gap=24, Footer=68, MarginX=16;
        const int CacheBytes=24*1024*1024;
        readonly Font title=Ui.Font(16,true), detail=Ui.Font(14), heading=Ui.Font(19,true);
        sealed class Section { internal int Top,Count; internal string Name; }
        readonly List<Section> sections=new List<Section>();
        readonly List<int> rowStarts=new List<int>();
        readonly Timer idle=new Timer {Interval=16};
        readonly List<Target> targets=new List<Target>();
        readonly List<Card> cards=new List<Card>();
        int columns=1, width=1, height=1, row=1, capacity, cached;
        int hover=-1,pressed=-1,focus;
        long stopped;
        int paintedTop;
        bool desktop;
        internal event Action<Widget,CardAction,Point,int> Activate;
        internal int RenderCount {get;private set;}

        sealed class Card {
            internal Widget Item,Preview;
            internal Task<GifClip> Decode;
            internal bool Failed;
            internal bool Pending {get{return Preview.Animated && Preview.Clip==null && !Failed;}}
            internal int Left,Top,Row;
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

        // Only raw pixels and timings are prepared on workers. All GDI handles stay on the UI thread.
        static int decoding;
        void PrepareAnimations(int first,int end)
        {
            for(int i=first;i<end;i++) {
                var c=cards[i];
                if(!c.Pending) continue;
                if(c.Decode==null && System.Threading.Volatile.Read(ref decoding)<2) {
                    string source=c.Preview.Content;
                    System.Threading.Interlocked.Increment(ref decoding);
                    c.Decode=Task.Run(delegate {
                        try { return new GifClip(source); }
                        catch(InvalidDataException) { return null; }
                        finally { System.Threading.Interlocked.Decrement(ref decoding); }
                    });
                }
                if(c.Decode==null || !c.Decode.IsCompleted) continue;
                c.Preview.Clip=c.Decode.Result;
                c.Decode=null;
                c.Failed=c.Preview.Clip==null;
                c.Dirty=true;
                Invalidate(Box(i));
            }
        }

        void Drop(Card card)
        {
            if(card.Preview.Animated) { card.Preview.ReleaseAnimation(); card.Decode=null; }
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
                heading.Dispose();
                title.Dispose();
                detail.Dispose();
            }
            base.Dispose(disposing);
        }

        internal void Bind(Widget[] items,bool active,bool personal,Func<Widget,string> group)
        {
            idle.Stop();
            // Preserve decoded art when layout changes. Only the card dimensions changed.
            var ready=new Dictionary<Widget,GifClip>();
            foreach(var card in cards) {
                if(card.Preview.Clip!=null) {
                    ready[card.Item]=card.Preview.Clip;
                    card.Preview.Clip=null;
                }
                Drop(card);
            }
            cards.Clear();
            sections.Clear();
            rowStarts.Clear();
            targets.Clear();
            hover=pressed=-1;
            focus=0;
            stopped=0;
            paintedTop=0;
            Cursor=Cursors.Default;
            desktop=active;
            AutoScrollPosition=Point.Empty;
            TabStop=items.Length!=0;
            columns=Math.Max(2,Math.Min(4,(Width+Gap)/282));
            int preview=Math.Max(158,Math.Min(223,Width/columns*3/5));
            height=preview+Footer;
            row=height+Gap;
            int y=0,column=0;
            Section section=null;
            for(int i=0;i<items.Length;i++) {
                var w=items[i];
                string name=group==null?null:group(w);
                if(name!=null && (section==null || section.Name!=name)) {
                    if(i!=0) y+=height+36;
                    column=0;
                    section=new Section {Name=name,Top=y};
                    sections.Add(section);
                    y+=49;
                } else if(column==columns) { column=0; y+=row; }
                if(section!=null) section.Count++;
                if(column==0) rowStarts.Add(i);
                var previewItem=w.Animated?w.Copy():w;
                if(w.Animated && ready.TryGetValue(w,out previewItem.Clip)) ready.Remove(w);
                cards.Add(new Card { Item=w,Preview=previewItem,Period=w.Period,
                    Row=rowStarts.Count-1,Top=y,Left=column++ });
            }
            foreach(var clip in ready.Values) clip.Dispose();
            int total=items.Length==0?0:y+height+8;
            int room=Width-(total>Height?SystemInformation.VerticalScrollBarWidth+6:0);
            width=Math.Max(1,(room-Gap*(columns-1))/columns);
            capacity=Math.Max(columns*((Height+row-1)/row+1),CacheBytes/(width*height*4));
            AutoScrollMinSize=new Size(0,total);
            for(int i=0;i<items.Length;i++) {
                var w=items[i];
                var card=cards[i];
                card.First=targets.Count;
                bool live=desktop || (personal && string.IsNullOrEmpty(w.Pack));
                var design=w.Bounds.Size;
                double scale=Math.Min((width-42.0)/design.Width,(preview-34.0)/design.Height);
                int iw=Math.Max(1,(int)(design.Width*scale)),ih=Math.Max(1,(int)(design.Height*scale));
                card.Image=new Rectangle((width-iw)/2,(preview-ih)/2+4,iw,ih);
                targets.Add(new Target {Index=i,Action=CardAction.Edit,Name="Edit "+w.Name,Bounds=new Rectangle(0,0,width,preview)});
                int x=width-MarginX-36,buttonY=preview+15;
                if(live || !string.IsNullOrEmpty(w.Pack))
                    targets.Add(new Target {Index=i,Action=CardAction.Options,Name="Options for "+w.Name,
                        Bounds=new Rectangle(live?x:x-41,buttonY,36,36)});
                targets.Add(new Target {Index=i,Action=live?CardAction.Position:CardAction.Add,
                    Name=(live?"Position ":"Add ")+w.Name,Bounds=new Rectangle(live?x-41:x,buttonY,36,36)});
                card.Count=targets.Count-card.First;
            }
            Invalidate();
            if(Visible && items.Length>0) idle.Start();
        }

        int ScrollY {get{return -AutoScrollPosition.Y;}}
        int LowerBound(int y)
        {
            int a=0,b=cards.Count;
            while(a<b) {
                int m=a+(b-a)/2;
                if(cards[m].Top<y) a=m+1; else b=m;
            }
            return a;
        }
        int First {get{return LowerBound(ScrollY-height+1);}}
        int End {get{return LowerBound(ScrollY+ClientSize.Height);}}
        Rectangle Box(int index)
        {
            var card=cards[index];
            return new Rectangle(card.Left*(width+Gap),card.Top-ScrollY,width,height);
        }
        Rectangle BoundsOf(Target t)
        {
            Rectangle rect=t.Bounds;
            rect.Offset(Box(t.Index).Location);
            return rect;
        }

        bool AnimateCard(int i)
        {
            return hover>=0 && hover<targets.Count && targets[hover].Index==i && FindForm()==Form.ActiveForm;
        }

        internal bool HasMarquee {
            get {
                for(int i=First,end=End;i<end;i++) if(cards[i].Item.Marquee || (cards[i].Preview.Animated && AnimateCard(i))) return true;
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
                if(mediaOnly && !c.Item.Marquee && !c.Preview.Animated) continue;
                if(c.Preview.Animated && !AnimateCard(i)) continue;
                if(c.Pending) { idle.Start(); continue; }
                if(!c.Failed && c.Frame!=null && c.Bucket!=c.Preview.PreviewBucket(c.Period)) {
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
            long deadline=Stopwatch.GetTimestamp()+Stopwatch.Frequency/200;
            int visibleStart=First,visibleEnd=End;
            if(start>=stopped) {
                for(int i=0;i<cards.Count;i++) {
                    if(i>=visibleStart && i<visibleEnd || !cards[i].Preview.Animated) continue;
                    cards[i].Preview.ReleaseAnimation();
                    cards[i].Decode=null;
                }
                PrepareAnimations(visibleStart,visibleEnd);
            }
            // Visible thumbnails deferred by a fast scroll take priority over offscreen work.
            for(int i=First,end=End;i<end;i++) {
                if(cards[i].Pending || !cards[i].Dirty || cards[i].Frame==null) continue;
                Frame(i,First+end-1);
                Invalidate(Box(i));
                if(Stopwatch.GetTimestamp()>=deadline) return;
            }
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
                if(cards[i].Preview.Animated) continue;
                if(cards[i].Frame!=null && !cards[i].Dirty) continue;
                Frame(i,2*lower+budget-1);
                if(++count>=columns+1 || Stopwatch.GetTimestamp()>=deadline) return;
            }
            for(int i=visibleStart;i<visibleEnd;i++) if(cards[i].Pending) return;
            idle.Stop();
        }

        Bitmap Frame(int i,int twiceCenter,bool defer=false)
        {
            var c=cards[i];
            if(c.Frame!=null) {
                if(c.Dirty && !c.Pending && !defer) using(var g=Graphics.FromImage(c.Frame)) PaintPreview(g,c,false);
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
                using(var g=Graphics.FromImage(frame)) PaintCard(g,c,defer);
                cached++;
                return c.Frame=frame;
            } catch {frame.Dispose();throw;}
        }
        void PaintCard(Graphics g,Card c,bool defer)
        {
            var w=c.Item;
            g.Clear(Ui.Canvas);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int preview=height-Footer;
            Faces.Box(g,Ui.Border,0,0,width-1,height-1,19);
            Faces.Box(g,Color.White,1,1,width-3,height-3,18);
            c.Dirty=false;
            PaintPreview(g,c,defer);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int room=width-2*MarginX-46-(c.Count==3?41:0);
            string kind=w.Kind=="cpu"?"CPU":w.Kind=="memory"?"RAM":w.Kind=="day"?"Day":w.Category;
            if(w.Kind=="pomodoro") kind="Focus";
            if(w.Kind=="folder") kind="Files";
            string caption=desktop?w.Width+" × "+w.Height:
                w.Kind=="gif"?(w.Animated?"Animated GIF  ·  Loop":"Choose a local file"):w.Kind=="text" && w.Opacity==0?"Transparent  ·  "+Widget.Fonts[w.Family]:w.Kind=="quote"?"Editable message":kind+" · "+w.DesignLabel;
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

        void PaintPreview(Graphics g,Card c,bool defer)
        {
            var w=c.Preview;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            // Refresh only the interior on clock ticks to keep antialiased edges clean.
            if(c.Dirty) g.SetClip(c.Image);
            var tint=w.Minimal?Faces.Hex("E6E6E0"):Manager.Tint(w.Kind);
            if(w.Kind=="quote" || w.Kind=="gif") tint=Faces.Hex("EEF0F7");
            if(w.Effect>=Widget.FirstMaterial) {
                var accent=Faces.Rgb(w.Gradient??0x7958ED);
                tint=Faces.Mix(accent,Color.White,w.Effect==3?.84f:.68f);
            }
            bool clear=w.Kind=="text" && w.Opacity==0;
            if(clear) tint=Faces.Hex("343059");
            var area=new RectangleF(5,5,width-11,height-Footer-5);
            using(var clip=ClockFace.Rounded(area,14))
            using(var wash=new LinearGradientBrush(area,clear?Faces.Hex("52689E"):Faces.Mix(tint,Color.White,.56f),tint,42f))
                g.FillPath(wash,clip);
            var r=c.Image;
            if(w.Effect>=Widget.FirstMaterial && w.Opacity!=0 && w.Radius!=0) {
                float radius=(w.Radius??Faces.AutoRadius(w))*r.Width/(float)w.Width;
                for(int i=1;i<=5;i++)
                    Faces.Box(g,Color.FromArgb(7,18,24,53),r.X-i,r.Y+4-i,r.Width+i*2,r.Height+i*2,radius+i);
            }
            if(c.Pending || c.Failed) {
                if(c.Pending) idle.Start();
                Icons.Draw(g,"image",r.X+r.Width/2-15,r.Y+r.Height/2-15,30,Ui.Muted);
                c.Bucket=-1;
                c.Dirty=false;
                return;
            }
            if(defer) {
                // Keep labels and actions interactive while the image waits for its render slot.
                c.Dirty=true;
                return;
            }
            try {
                using(var image=Faces.Render(w,c.Image.Size,DateTime.Now,false))
                    g.DrawImageUnscaled(image,c.Image.Location);
            } catch(Exception ex) {
                if(!(ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException)) throw;
                TextRenderer.DrawText(g,"Preview unavailable",detail,c.Image,Ui.Muted,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            }
            if(c.Dirty) g.ResetClip();
            c.Bucket=w.PreviewBucket(c.Period);
            c.Dirty=false;
            RenderCount++;
        }

        static void DrawAction(Graphics g,CardAction action,Rectangle r,bool hot)
        {
            bool more=action==CardAction.Options;
            var ink=hot?Color.White:more?Ui.Muted:Ui.Accent;
            Faces.Box(g,hot?Ui.Accent:more?Ui.Canvas:Faces.Hex("EFEDFF"),r.X,r.Y,r.Width,r.Height,12);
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
            foreach(var section in sections) {
                int top=section.Top-ScrollY;
                if(top>e.ClipRectangle.Bottom || top+45<e.ClipRectangle.Top) continue;
                Icons.Draw(g,Manager.SectionIcon(section.Name),1,5+top,25,Ui.Accent);
                int labelWidth=TextRenderer.MeasureText(section.Name,heading).Width;
                TextRenderer.DrawText(g,section.Name,heading,new Point(32,top+3),Ui.Ink,TextFormatFlags.NoPrefix);
                int x=labelWidth+39;
                TextRenderer.DrawText(g,section.Count.ToString(),detail,new Point(x,top+9),Ui.Muted);
                using(var p=new Pen(Ui.Border)) g.DrawLine(p,x+39,top+18,ClientSize.Width-9,top+18);
            }
            bool moved=paintedTop!=ScrollY;
            if(moved) idle.Start();
            paintedTop=ScrollY;
            long deadline=Stopwatch.GetTimestamp()+Stopwatch.Frequency/200;
            for(int i=First,end=End;i<end;i++) {
                var box=Box(i);
                if(!e.ClipRectangle.IntersectsWith(box)) continue;
                var c=cards[i];
                bool defer=moved && (c.Frame==null || c.Dirty) && Stopwatch.GetTimestamp()>=deadline;
                if(defer) idle.Start();
                g.DrawImageUnscaled(Frame(i,First+end-1,defer),box.Location);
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
            int i=LowerBound(location.Y+ScrollY-height+1)+column;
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
                    int targetRow=Math.Max(0,Math.Min(rowStarts.Count-1,cards[t.Index].Row+dir*rows));
                    int limit=targetRow+1<rowStarts.Count?rowStarts[targetRow+1]:cards.Count;
                    var dest=cards[Math.Min(limit-1,rowStarts[targetRow]+cards[t.Index].Left)];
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
