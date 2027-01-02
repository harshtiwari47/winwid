using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace WinWid
{
    internal static class QuickPanel
    {
        internal static event Action Changed;
        internal static long Revision { get; private set; }
        static void Notify()
        {
            Revision++;
            if(Changed!=null) Changed();
        }
        static readonly string[] settings={"ms-settings:network-wifi","ms-settings:bluetooth","ms-settings:notifications","ms-settings:","ms-settings:powersleep"};
        static readonly string[] names={"Wi-Fi","Bluetooth","Do not disturb","Settings"};
        static byte[] state=new byte[3];
        static string wifi;
        static long next;
        internal static string NetworkDetail {
            get {
                if(state[0]==2) return "Off";
                if(wifi==null) return state[0]==1?"On":"Manage";
                return wifi.Length==0?"Disconnected":wifi;
            }
        }
        internal static void WifiDetails()
        {
            var menu=new ContextMenuStrip {Font=Ui.Font(15),ShowImageMargin=false};
            menu.Items.Add("Wi-Fi   ·   "+NetworkDetail.Replace("&","&&")).Enabled=false;
            menu.Items.Add("Wi-Fi settings…",null,delegate {Open(0);});
            menu.Closed+=delegate {menu.Dispose();};
            menu.Show(Cursor.Position);
        }
        static bool busy;
        static int changing=-1;
        internal static string Destination(int index) {return index>=0 && index<settings.Length?settings[index]:null;}
        static void Open(int index)
        {
            try {using(var app=Process.Start(new ProcessStartInfo(Destination(index)){UseShellExecute=true})) {}}
            catch(Exception e) {Ui.Alert(e);}
        }
        internal static void Activate(int index)
        {
            if(Destination(index)==null) return;
            if(index>=2 || state[index]==0) {Open(index);return;}
            if(changing>=0) return;
            byte desired=state[index]==1?(byte)2:(byte)1;
            try {
                // Request WinRT consent from this user gesture on the UI thread.
                Engine.Radios((byte)index,desired);
                changing=index;
                Notify();
                Poll(index,desired);
            } catch {changing=-1;Open(index);}
        }
        static void Poll(int action=-1,byte desired=0)
        {
            var ui=SynchronizationContext.Current;
            if(ui==null) return;
            if(action<0) {
                if(busy || changing>=0 || Widget.GetTickCount64()<next) return;
                busy=true;
            }
            next=Widget.GetTickCount64()+4200;
            ThreadPool.QueueUserWorkItem(delegate {
                byte[] snapshot=new byte[3];
                bool failed=false;
                try {
                    snapshot=action<0?Engine.Radios():Engine.Radios(2);
                    if(action>=0) {
                        failed=snapshot[2]!=1;
                        for(int attempt=0;!failed && snapshot[action]!=desired && attempt<8;attempt++) {
                            Thread.Sleep(180);
                            snapshot=Engine.Radios();
                        }
                        failed|=snapshot[action]!=desired;
                    }
                } catch {failed=true;}
                string network=null;
                if(snapshot[0]!=2) {
                    try { network=Engine.WifiName(); }
                    catch(Exception e) { Diagnostics.Warn("Wi-Fi status",e); }
                }
                ui.Post(delegate {
                    if(action<0) {busy=false;if(changing>=0) return;}
                    else changing=-1;
                    bool update=action>=0 || wifi!=network || snapshot[0]!=state[0] || snapshot[1]!=state[1];
                    wifi=network;
                    state=snapshot;
                    if(update) Notify();
                    if(failed && action>=0) Open(action);
                },null);
            });
        }

        // The painted tiles and the transparent input surface share the same rectangles.
        internal static Rectangle Bounds(Widget w,Size size,int index)
        {
            int width=size.Width,height=size.Height;
            int pad=Math.Min(width/18,height/15),gap=Math.Max(3,pad*2/3);
            int full=width-2*pad;
            if(w.Kind=="charge") return index==0?new Rectangle(pad,pad,full,height-2*pad):Rectangle.Empty;
            if(index<0 || index>4) return Rectangle.Empty;
            bool column=height>width*1.2;
            int rows=column?4:2;
            int bar=Math.Max(16,Math.Min((int)(height*.205),width/5));
            int h=(height-2*pad-bar-rows*gap)/rows;
            int half=column?full:(full-gap)/2;
            if(index==4) return new Rectangle(pad,pad+rows*(h+gap),full,bar);
            return new Rectangle(pad+(column?0:index%2*(half+gap)),pad+(index/(column?1:2))*(h+gap),half,h);
        }
        static void Type(Graphics g,Widget w,string text,RectangleF r,float px,Color color,bool bold,bool right=false,bool trim=false)
        {
            using(var format=new StringFormat(StringFormat.GenericTypographic) {LineAlignment=StringAlignment.Center,
                Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
            using(var brush=new SolidBrush(color))
            using(var font=w.Type(Math.Max(5,px),bold)) {
                if(right) format.Alignment=StringAlignment.Far;
                float width=g.MeasureString(text,font,PointF.Empty,format).Width;
                if(trim || width<=r.Width) g.DrawString(text,font,brush,r,format);
                else using(var fit=w.Type(Math.Max(5,px*r.Width/width*.97f),bold))
                    g.DrawString(text,fit,brush,r,format);
            }
        }
        static void Icon(Graphics g,int id,float x,float y,float d,Color fill,Color ink)
        {
            var saved=g.Save();
            g.TranslateTransform(x,y);
            g.ScaleTransform(d/48,d/48);
            using(var brush=new SolidBrush(fill)) g.FillEllipse(brush,0,0,48,48);
            using(var pen=new Pen(ink,2.6f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            using(var brush=new SolidBrush(ink)) {
                if(id==0) {
                    for(int j=0;j<3;j++) {
                        int radius=17-j*5;
                        g.DrawArc(pen,24-radius,32-radius,radius*2,radius*2,227,86);
                    }
                    g.FillEllipse(brush,22,30,4,4);
                } else if(id==1) {
                    g.DrawLines(pen,new[]{new Point(16,17),new Point(31,31),new Point(24,37),
                        new Point(24,11),new Point(31,17),new Point(16,31)});
                } else if(id==2) {
                    using(var moon=new GraphicsPath()) {
                        moon.AddBezier(26,11,8,12,7,37,25,37);
                        moon.AddBezier(25,37,31,37,36,33,37,27);
                        moon.AddBezier(37,27,25,31,19,18,26,11);
                        g.FillPath(brush,moon);
                    }
                } else {
                    g.DrawEllipse(pen,14,14,20,20);
                    g.DrawEllipse(pen,20,20,8,8);
                    g.TranslateTransform(24,24);
                    for(int k=0;k<8;k++) {g.DrawLine(pen,0,-10,0,-13);g.RotateTransform(45);}
                }
            }
            g.Restore(saved);
        }
        internal static void Paint(Graphics g,Widget w,Size size)
        {
            bool solo=w.Kind=="charge";
            if(!solo) Poll();
            bool light=w.Background.HasValue && Faces.Rgb(w.Background.Value).GetBrightness()>.65f;
            Color ink=w.Foreground.HasValue?Faces.Rgb(w.Foreground.Value):light?Ui.Ink:Color.White;
            Color muted=Color.FromArgb(225,ink);
            float scale=w.Scale==0?1:w.Scale/100f;
            for(int i=0;!solo && i<4;i++) {
                Rectangle r=Bounds(w,size,i);
                float h=r.Height;
                float d=Math.Min(h*.68f,r.Width*.25f);
                float inset=Math.Min(h*.18f,r.Width*.074f);
                bool enabled=i<2 && state[i]==1;
                Color accent=i==2?Faces.Hex("985AF4"):i==3?Faces.Hex("60738F"):Faces.Hex("147DFF");
                Color tile=light?Color.FromArgb(194,Color.White):Color.FromArgb(26,Color.White);
                Faces.Box(g,tile,r.X,r.Y,r.Width,h,Math.Min(h*.36f,r.Width*.13f));
                float x=r.Left+inset;
                Icon(g,i,x,r.Top+(h-d)/2,d,i>=2 || enabled?accent:light?Faces.Hex("CAD4E6"):Faces.Hex("56617A"),Color.White);
                x+=d+inset*.76f;
                float span=r.Right-x-inset*.55f;
                bool compact=h<38 || r.Width<115;
                float unit=Math.Max(1,Math.Min(h/69f,r.Width/175f));
                float font=Math.Min(18*scale*unit,Math.Min(h*.44f,span/(i==2?6.6f:5.1f)));
                var name=i==2 && compact?"DND":names[i];
                if(compact && i==2) font=Math.Min(h*.44f,span/5.1f);
                Type(g,w,name,new RectangleF(x,r.Top,span,compact?h:h*.62f),font,ink,true);
                if(!compact) {
                    string detail=i==3?"Windows":i==2?"Notifications":changing==i?"Updating…":i==0?NetworkDetail:state[i]==1?"On":state[i]==2?"Off":"Manage";
                    Type(g,w,detail,new RectangleF(x,r.Top+h*.49f,span,h*.39f),Math.Min(15*scale*unit,Math.Min(h*.26f,span/5.4f)),muted,i<2,false,i==0);
                }
            }
            var b=Bounds(w,size,solo?0:4);
            Battery(g,w,b,solo,ink,light,scale);
        }

        static void Battery(Graphics g,Widget w,Rectangle b,bool solo,Color ink,bool light,float scale)
        {
            var power=SystemInformation.PowerStatus;
            var flags=power.BatteryChargeStatus;
            bool known=(flags&BatteryChargeStatus.NoSystemBattery)==0 && power.BatteryLifePercent>=0 && power.BatteryLifePercent<=1;
            int pct=known?(int)Math.Round(power.BatteryLifePercent*100):0;
            bool charging=known && pct<100 && (flags&BatteryChargeStatus.Charging)!=0;
            bool plugged=power.PowerLineStatus==PowerLineStatus.Online;
            string status=!known?"Power settings":charging?"Charging":pct==100?"Full":plugged?"Plugged in":"On battery";
            Color accent=Faces.Hex(!known?"91ACDB":pct<20 && !plugged && !charging?"FF896A":light?"008765":"53EBB6");
            float h=Math.Min(b.Height,b.Width*.30f);
            float d=Math.Min(h*(solo?.52f:.70f),b.Width*.14f);
            float x=b.X+b.Width*(solo?.045f:.023f), y=b.Y+b.Height/2f-(solo?h*.15f:0);
            if(!solo) Faces.Box(g,Color.FromArgb(light?170:18,Color.White),b.X,b.Y,b.Width,b.Height,Math.Min(h*.40f,b.Width*.07f));
            var saved=g.Save();
            g.TranslateTransform(x+d/2,y);
            g.ScaleTransform(d/36,d/36);
            using(var halo=new SolidBrush(Color.FromArgb(light?32:42,accent)))
            using(var fill=new SolidBrush(accent))
            using(var pen=new Pen(accent,2){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}) {
                g.FillEllipse(halo,-18,-18,36,36);
                if(charging) g.FillPolygon(fill,new[]{new Point(3,-12),new Point(-8,2),new Point(-1,2),
                    new Point(-3,12),new Point(8,-3),new Point(1,-3)});
                else {
                    using(var battery=ClockFace.Rounded(new Rectangle(-10,-5,18,10),2)) g.DrawPath(pen,battery);
                    g.DrawLine(pen,11,-1,11,1);
                    if(pct>0) Faces.Box(g,accent,-7,-2,Math.Max(1,pct*.12f),4,1);
                }
            }
            g.Restore(saved);
            float left=x+d+b.Width*.025f,right=b.Right-b.Width*.044f;
            float text=Math.Min(h*(solo?.24f:.43f),b.Width*(solo?.077f:.046f))*Math.Min(1.14f,scale);
            float slot=solo?b.Width*.39f:b.Width*.26f;
            Type(g,w,status,new RectangleF(left,y-d/2,known?slot:right-left,d),text,ink,true);
            if(!known) return;
            float valueWidth=b.Width*(solo?.32f:.17f);
            Type(g,w,pct+"%",new RectangleF(right-valueWidth,y-h*.32f,valueWidth,h*.64f),
                text*(solo?1.54f:1.03f),ink,true,true);
            float start=solo?x:left+slot+b.Width*.015f;
            float width=solo?right-x:right-valueWidth-start;
            float bar=solo?h*.15f:Math.Min(h*.26f,width*.11f);
            float top=(solo?y+h*.44f:y)-bar/2;
            int segments=solo?24:12;
            float step=width/segments,gap=Math.Min(3,step*.24f);
            for(int i=0;i<segments;i++) {
                float part=Math.Min(1,Math.Max(0,pct*segments/100f-i));
                float at=start+i*step;
                Faces.Box(g,Color.FromArgb(45,ink),at,top,step-gap,bar,2);
                if(part>0) Faces.Box(g,Color.FromArgb(200+55*i/segments,accent),at,top,(step-gap)*part,bar,2);
            }
        }
    }
}
