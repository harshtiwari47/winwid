using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed class WallpaperPicker : Form
    {
        readonly CheckBox fit;
        readonly Timer timer=new Timer { Interval=33 };
        readonly WallpaperArt[] previews=new WallpaperArt[3];
        readonly Rectangle[] boxes=new Rectangle[3];
        readonly ActionButton[] choices=new ActionButton[3];
        readonly WidgetHost host;
        readonly ActionButton off;
        internal WallpaperPicker(WidgetHost owner)
        {
            host=owner;
            Text="WinWid   •   Wallpapers";
            FormBorderStyle=FormBorderStyle.FixedDialog;
            StartPosition=FormStartPosition.CenterParent;
            ShowInTaskbar=MaximizeBox=MinimizeBox=false;
            AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true;
            BackColor=Ui.Canvas;
            int card=Math.Min(334,(Screen.PrimaryScreen.WorkingArea.Width-120)/3);
            ClientSize=new Size(82+card*3,468);
            Ui.Label(this,"Interactive wallpapers",24,14,500,42,25,true);
            Ui.Label(this,"Move your pointer over a preview. Apply one to your primary display, behind your icons and widgets.",
                25,56,765,30,14).ForeColor=Ui.Muted;
            for(int i=0;i<3;i++) {
                int x=25+i*(card+16),id=i+1;
                var name=new[]{"Nexus","Aurora","Luma Glass"}[i];
                boxes[i]=new Rectangle(x,100,card,188);
                previews[i]=new WallpaperArt(id,boxes[i].Size);
                Ui.Label(this,name,x,300,card-105,38,18,true);
                Ui.Label(this,i==0?"Live system readings and local time":i==1?"Northern lights over a moonlit valley":"Frosted layers with shifting highlights",
                    x,338,card,28,14).ForeColor=Ui.Muted;
                choices[i]=Ui.Button(this,"Apply",x+card-98,300,98,35,delegate { SelectScene(id); });
                choices[i].AccessibleName="Apply "+name;
            }
            fit=new CheckBox { Text="Fit Nexus between widgets",Checked=host.Catalog.FitNexus,AutoSize=true,
                Font=Ui.Font(14),Location=new Point(25,373) };
            fit.CheckedChanged+=delegate { if(host.Catalog.Wallpaper==1) SelectScene(1); };
            Controls.Add(fit);
            off=Ui.Button(this,"Turn off wallpaper",25,411,181,42,delegate { SelectScene(0); });
            CancelButton=Ui.Button(this,"Done",ClientSize.Width-151,411,126,42,delegate {Close();});
            Sync();
            Point previous=new Point(-1,-1);
            long lastSample=-1;
            timer.Tick+=delegate {
                if(ActiveForm!=this) return;
                var point=PointToClient(Cursor.Position);
                long second=Widget.GetTickCount64()/1000;
                if(point==previous && (!boxes[0].Contains(point) || second==lastSample)) return;
                foreach(var box in boxes) if(box.Contains(point) || box.Contains(previous)) Invalidate(box);
                previous=point;
                lastSample=second;
            };
            timer.Start();
        }
        void Sync()
        {
            int active=host.Catalog.Wallpaper;
            off.Enabled=active!=0;
            for(int i=0;i<3;i++) {
                var b=choices[i];
                b.Selected=active==i+1;
                b.Filled=!b.Selected;
                b.Text=b.Selected?"Active":"Apply";
                b.Invalidate();
            }
        }
        void SelectScene(int scene)
        {
            try { host.SetWallpaper(scene,fit.Checked); Sync(); }
            catch(Exception ex) { Ui.Alert(ex); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var cursor=PointToClient(Cursor.Position);
            for(int i=0;i<3;i++) {
                Rectangle r=boxes[i];
                if(!r.IntersectsWith(e.ClipRectangle)) continue;
                var g=e.Graphics;
                var state=g.Save();
                g.TranslateTransform(r.X,r.Y);
                using(var clip=ClockFace.Rounded(new Rectangle(Point.Empty,r.Size),15)) g.SetClip(clip,System.Drawing.Drawing2D.CombineMode.Intersect);
                long tick=Widget.GetTickCount64();
                var p=r.Contains(cursor)?new Point(cursor.X-r.X,cursor.Y-r.Y):
                    new Point(r.Width*3/4,r.Height/3);
                previews[i].Draw(g,p,tick,DateTime.Now);
                g.Restore(state);
            }
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) {
                timer.Dispose();
                foreach(var preview in previews) if(preview!=null) preview.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed partial class WidgetHost
    {
        [DllImport("user32")] static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32")] static extern bool IsChild(IntPtr parent,IntPtr child);
        internal Surface WallpaperSurface { get; private set; }
        WallpaperArt sceneArt;
        Bitmap sceneFrame;
        Timer sceneTimer;
        Rectangle sceneBounds;
        int sceneId;
        Point pointer;
        long lastDraw;
        internal bool NativeMotion {get{return WallpaperSurface!=null && WallpaperSurface.Presenter!=null;}}
        Rectangle[] obstacles=new Rectangle[0];
        bool reflow;
        void UpdateObstacles()
        {
            var area=Screen.PrimaryScreen.Bounds;
            var next=Items.Select(w=>Placement.OnScreen(w.Bounds)).Where(area.IntersectsWith)
                .Select(r=>new Rectangle(r.Left-area.Left,r.Top-area.Top,r.Width,r.Height)).ToArray();
            if(!obstacles.SequenceEqual(next)) {
                obstacles=next;
                reflow=sceneId==1 && Catalog.FitNexus;
            }
        }
        internal void SetWallpaper(int id,bool? fit=null)
        {
            if(id<0 || id>3) throw new ArgumentOutOfRangeException("id");
            var next=Catalog.WithWallpaper(id);
            next.FitNexus=fit??Catalog.FitNexus;
            if(id==Catalog.Wallpaper && next.FitNexus==Catalog.FitNexus) return;
            if(id!=0 && desktop==null) throw new InvalidOperationException("Waiting for the Windows desktop. Try again shortly.");
            try {
                StartWallpaper(id,next.FitNexus);
                store.Save(next);
                Saved();
            } catch {
                StopWallpaper();
                throw;
            }
        }
        void RefreshWallpaper(bool check)
        {
            if(desktop==null || Catalog.Wallpaper==0) { StopWallpaper(); return; }
            if(check) UpdateObstacles();
            if(reflow || sceneId!=Catalog.Wallpaper || WallpaperSurface==null ||
                check && (Screen.PrimaryScreen.Bounds!=sceneBounds || !desktop.Contains(WallpaperSurface.Handle)))
                StartWallpaper(Catalog.Wallpaper,Catalog.FitNexus);
        }
        void StartWallpaper(int id,bool fit)
        {
            StopWallpaper();
            if(id==0) return;
            sceneBounds=Screen.PrimaryScreen.Bounds;
            if(sceneBounds.Width>8192 || sceneBounds.Height>8192 || (long)sceneBounds.Width*sceneBounds.Height>16777216)
                throw new InvalidOperationException("This display exceeds the live wallpaper size limit.");
            sceneId=id;
            sceneArt=new WallpaperArt(id,sceneBounds.Size,fit?obstacles:null);
            reflow=false;
            sceneFrame=new Bitmap(sceneBounds.Width,sceneBounds.Height,PixelFormat.Format32bppPArgb);
            pointer=new Point(sceneBounds.Width*2/3,sceneBounds.Height/3);
            WallpaperSurface=new Surface(desktop);
            using(var g=Graphics.FromImage(sceneFrame))
                sceneArt.Draw(g,pointer,Widget.GetTickCount64(),DateTime.Now,!desktop.Raised);
            WallpaperSurface.Present(desktop,sceneBounds.Location,sceneFrame,true);
            if(NativeMotion) {
                foreach(var layer in sceneArt.Layers) WallpaperSurface.Presenter.Attach(layer.Geometry,layer.Pixels);
                WallpaperSurface.Presenter.Move(pointer);
                // Only Nexus needs a CPU-side canvas after the initial GPU upload.
                if(id==1) sceneArt.ReleaseLayers();
                else ReleaseCanvas();
            }
            lastDraw=Widget.GetTickCount64();
            sceneTimer=new Timer {Interval=15};
            sceneTimer.Tick+=delegate {
                if(closing || desktop==null || ActiveLayout!=null || WallpaperSurface==null) return;
                if(DesktopCovered) { sceneTimer.Interval=80; return; }
                sceneTimer.Interval=NativeMotion?15:33;
                try {
                    var p=Cursor.Position;
                    p.Offset(-sceneBounds.X,-sceneBounds.Y);
                    if(pointer!=p && p.X>=0 && p.X<sceneBounds.Width && p.Y>=0 && p.Y<sceneBounds.Height) {
                        var under=WindowFromPoint(new Point(p.X+sceneBounds.X,p.Y+sceneBounds.Y));
                        if(under==desktop.View || IsChild(desktop.View,under) || under==desktop.Parent) MovePointer(p);
                    }
                    if(sceneId==1 && Widget.GetTickCount64()/1000!=lastDraw/1000) RefreshData();
                } catch(Exception) { StopWallpaper(); }
            };
            sceneTimer.Start();
        }
        internal void MovePointer(Point p)
        {
            pointer=p;
            if(NativeMotion) WallpaperSurface.Presenter.Move(p);
            else RefreshData();
        }
        void RefreshData()
        {
            lastDraw=Widget.GetTickCount64();
            using(var g=Graphics.FromImage(sceneFrame))
                sceneArt.Draw(g,pointer,lastDraw,DateTime.Now,!NativeMotion);
            WallpaperSurface.Draw(sceneFrame);
        }
        void ReleaseCanvas()
        {
            if(sceneFrame!=null) sceneFrame.Dispose();
            if(sceneArt!=null) sceneArt.Dispose();
            sceneFrame=null;
            sceneArt=null;
        }
        void StopWallpaper()
        {
            reflow=false;
            if(sceneTimer!=null) sceneTimer.Dispose();
            if(WallpaperSurface!=null) WallpaperSurface.Dispose();
            ReleaseCanvas();
            sceneTimer=null;
            WallpaperSurface=null;
            sceneId=0;
        }
    }
}
