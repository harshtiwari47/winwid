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
        static long next;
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
                ui.Post(delegate {
                    if(action<0) {busy=false;if(changing>=0) return;}
                    else changing=-1;
                    bool update=action>=0 || snapshot[0]!=state[0] || snapshot[1]!=state[1];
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
        static void Type(Graphics g,string text,RectangleF r,float px,Color color,bool bold)
        {
            using(var format=new StringFormat(StringFormat.GenericTypographic) {LineAlignment=StringAlignment.Center,
                Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
            using(var brush=new SolidBrush(color))
            using(var font=new Font(Ui.Typeface,Math.Max(5,px),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                g.DrawString(text,font,brush,r,format);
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
            Color muted=Color.FromArgb(185,ink);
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
                float font=Math.Min(18*scale,Math.Min(h*.44f,span/(i==2?7.2f:5.1f)));
                var name=i==2 && compact?"DND":names[i];
                if(compact && i==2) font=Math.Min(h*.44f,span/5.1f);
                Type(g,name,new RectangleF(x,r.Top,span,compact?h:h*.62f),font,ink,true);
                if(!compact) {
                    string detail=i==3?"Windows":i==2?"Notifications":changing==i?"Updating…":state[i]==1?"On":state[i]==2?"Off":"Manage";
                    Type(g,detail,new RectangleF(x,r.Top+h*.49f,span,h*.39f),Math.Min(14*scale,Math.Min(h*.255f,span/6.6f)),muted,false);
                }
            }
            var b=Bounds(w,size,solo?0:4);
            var power=SystemInformation.PowerStatus;
            bool known=(power.BatteryChargeStatus&BatteryChargeStatus.NoSystemBattery)==0 &&
                power.BatteryLifePercent>=0 && power.BatteryLifePercent<=1;
            bool charging=known && (power.BatteryChargeStatus&BatteryChargeStatus.Charging)!=0;
            float level=known?power.BatteryLifePercent:0;
            int pct=(int)Math.Round(level*100);
            var color=Faces.Hex(pct<20 && !charging?"FF785C":light?"0B9966":"54EDAD");
            string value=known?pct+"%":"AC power";
            float fh=Math.Min(b.Height,b.Width*.24f);
            if(solo) {
                float margin=b.Width*.05f;
                Type(g,value,new RectangleF(b.Left+margin,b.Y,b.Width*.44f,b.Height*.65f),Math.Min(fh*.48f,b.Width*.11f)*Math.Min(1.1f,scale),ink,true);
                Type(g,!known?"No battery":charging?"Charging":power.PowerLineStatus==PowerLineStatus.Online?"Plugged in":"On battery",
                    new RectangleF(b.Left+b.Width*.54f,b.Y,b.Width*.43f,b.Height*.65f),Math.Min(fh*.23f,b.Width*.065f),muted,false);
                b=new Rectangle((int)(b.X+margin),(int)(b.Y+b.Height*.65f),(int)(b.Width-2*margin),(int)(fh*.20f));
            } else {
                float px=Math.Min(16*scale,Math.Min(fh*.66f,b.Width*.05f));
                var status=charging?"Charging":known?"Battery":"Power";
                Type(g,status,new RectangleF(b.X+3,b.Y,b.Width*.27f,b.Height),px,ink,true);
                Type(g,value,new RectangleF(b.Right-b.Width*.2f,b.Y,b.Width*.2f,b.Height),known?px:px*.79f,ink,true);
                b=new Rectangle((int)(b.X+b.Width*.28f),b.Y+b.Height*3/8,(int)(b.Width*.48f),Math.Max(4,b.Height/4));
            }
            Faces.Box(g,Color.FromArgb(55,ink),b.X,b.Y,b.Width,b.Height,b.Height/2f);
            if(level>0) Faces.Box(g,color,b.X,b.Y,Math.Max(1,b.Width*level),b.Height,b.Height/2f);
        }
    }
}
