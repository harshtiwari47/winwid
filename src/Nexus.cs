using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace WinWid
{
    // All dimensions here are local to the primary display. Choose the largest
    // dashboard that clears the existing widgets, without moving any of them.
    internal sealed class Nexus
    {
        internal readonly Rectangle Panel,Orb;
        readonly RectangleF cpuBox,ramBox;
        readonly float s;
        readonly bool compact;
        readonly float[] cpuHistory=new float[45],ramHistory=new float[45];
        int samples;
        long lastSample=-1;
        string cpu,ram,used,power,uptime;
        static readonly Color Ice=Faces.Hex("85F5FF"),Blue=Faces.Hex("42BFFF"),Amber=Faces.Hex("FFBC71"),
            Pale=Faces.Hex("E9FAFF"),Muted=Faces.Hex("8CB0C5");
        static Color Alpha(Color c,int a) { return Color.FromArgb(a,c); }

        internal static Rectangle Fit(Size size,Rectangle[] widgets)
        {
            int w=size.Width,h=size.Height;
            int max=Math.Min((int)(h*.78),(int)(w*.462f));
            var standard=new Rectangle((w-max*2)/2,(h-max)/2,max*2,max);
            if(h>w) {
                max=Math.Min((int)(h*.45f),(int)(w*.88f));
                standard=new Rectangle((w-max)/2,(h-max*2)/2,max,max*2);
            }
            if(widgets.Length==0) return standard;
            int best=0;
            var result=standard;
            int inset=Math.Min(w/8,156);
            var free=Rectangle.FromLTRB(inset,Math.Max(6,h/35),w-w/40,h-h/12);
            // A free rectangle can always slide to the right and down until
            // it meets another widget or the usable edge.
            foreach(bool tall in new[]{false,true}) {
                for(int dim=Math.Min(max,Math.Min(free.Width/(tall?1:2),free.Height/(tall?2:1)));
                    dim>=Math.Min(150,max/2) && dim>0;dim-=8) {
                    int width=tall?dim:dim*2,height=tall?dim*2:dim;
                    int baseScore=dim*(tall?90:100);
                    if(baseScore<=best) break;
                    for(int a=-2;a<widgets.Length;a++) for(int b=-2;b<widgets.Length;b++) {
                        int x=a==-2?(w-width)/2:a==-1?free.Right-width:widgets[a].Left-14-width;
                        int y=b==-2?(h-height)/2:b==-1?free.Bottom-height:widgets[b].Top-14-height;
                        var r=new Rectangle(x,y,width,height);
                        if(!free.Contains(r)) continue;
                        int score=baseScore-5*(Math.Abs(x*2+width-w)+Math.Abs(y*2+height-h));
                        if(score<=best) continue;
                        bool clear=true;
                        foreach(var v in widgets) if(Rectangle.Inflate(v,10,10).IntersectsWith(r)) {clear=false;break;}
                        if(clear) { result=r; best=score; }
                    }
                }
            }
            return result;
        }

        internal Nexus(Size size,Rectangle[] widgets)
        {
            Panel=Fit(size,widgets);
            compact=Panel.Height>Panel.Width;
            s=Math.Min(Panel.Width,Panel.Height);
            int side=(int)s;
            Orb=new Rectangle(Panel.X+(Panel.Width-side)/2,Panel.Y,side,side);
            cpuBox=compact ? new RectangleF(Panel.X,Panel.Y+s*1.015f,s,s*.435f)
                :new RectangleF(Panel.X,Panel.Y+s*.292f,s*.46f,s*.415f);
            ramBox=compact ? new RectangleF(Panel.X,Panel.Y+s*1.51f,s,s*.435f)
                :new RectangleF(Panel.Right-s*.46f,cpuBox.Y,cpuBox.Width,cpuBox.Height);
        }

        static void Text(Graphics g,string value,float x,float y,float px,Color c,bool bold=false,StringAlignment align=StringAlignment.Center)
        {
            using(var font=new Font(bold?Ui.Typeface:Ui.Body,Math.Max(5,px),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(c))
            using(var fmt=new StringFormat(StringFormat.GenericTypographic) {
                Alignment=align, LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap })
                g.DrawString(value,font,b,new PointF(x,y),fmt);
        }
        static PointF Polar(float r,double angle)
        {
            double a=angle*Math.PI/180;
            return new PointF(r*(float)Math.Cos(a),r*(float)Math.Sin(a));
        }
        static void Arc(Graphics g,Color c,float width,float radius,float angle,float sweep)
        {
            using(var p=new Pen(c,Math.Max(.65f,width))) g.DrawArc(p,-radius,-radius,radius*2,radius*2,angle,sweep);
        }
        internal void Backdrop(Graphics g,Size size)
        {
            float x=Orb.X+s/2,y=Orb.Y+s/2;
            var state=g.Save();
            LoopArt.Glow(g,Alpha(Blue,53),x,y,s*.93f);
            var rng=new Random(615);
            using(var line=new Pen(Alpha(Ice,13))) {
                float grid=Math.Max(16,Math.Min(size.Width,size.Height)/27f);
                for(float u=x%grid;u<size.Width;u+=grid)
                    for(float v=y%grid;v<size.Height;v+=grid) {
                        g.DrawLine(line,u-2,v,u+2,v);
                        g.DrawLine(line,u,v-2,u,v+2);
                    }
                for(int i=0;i<180;i++) LoopArt.Dot(g,Alpha(Pale,rng.Next(20,120)),rng.Next(size.Width),rng.Next(size.Height),rng.Next(1,4)*.37f);
            }
            g.TranslateTransform(x,y);
            foreach(int dir in new[]{-1,1}) {
                var path=new[]{new PointF(dir*s*.456f,0),new PointF(dir*s*.496f,0),new PointF(dir*s*.55f,-s*.056f),new PointF(dir*s*.98f,-s*.056f)};
                if(!compact) using(var p=new Pen(Alpha(Ice,74),Math.Max(1,s*.002f))) g.DrawLines(p,path);
                for(int i=0;i<4;i++)
                    Arc(g,Alpha(Blue,54-i*11),s*.002f,s*(.55f+i*.115f),dir*90-36,72);
            }
            LoopArt.Dot(g,Alpha(Faces.Hex("03101E"),205),0,0,s*.343f);
            for(int i=0;i<10;i++) Arc(g,Alpha(Blue,5+3*i),s*.009f,s*(.237f+i*.006f),0,360);
            foreach(float r in new[]{.23f,.295f,.337f,.398f,.463f}) Arc(g,Alpha(Ice,95),s*.0015f,s*r,0,360);
            for(int i=0;i<120;i++) {
                bool major=i%10==0;
                using(var p=new Pen(Alpha(major?Pale:Blue,major?222:115),Math.Max(.7f,s*(major?.004f:.0017f))))
                    g.DrawLine(p,Polar(s*(major?.404f:.419f),i*3),Polar(s*.432f,i*3));
                if(i%2==0) Arc(g,Alpha(Ice,75),s*.012f,s*.315f,i*3,4.5f);
            }
            for(int i=0;i<4;i++) {
                Arc(g,Alpha(Blue,137),s*.018f,s*.368f,i*90+9,46);
                Arc(g,Ice,s*.004f,s*.381f,i*90+9,46);
                Arc(g,Alpha(Ice,190),s*.009f,s*.37f,i*90+59,15);
                Arc(g,Amber,s*.006f,s*.449f,i*90-4,8);
            }
            Text(g,"N E X U S",0,-s*.142f,s*.034f,Ice,true);
            g.Restore(state);
        }

        static void Push(float[] history,string value)
        {
            int n;
            if(!int.TryParse(value.TrimEnd('%'),out n)) n=0;
            Array.Copy(history,1,history,0,history.Length-1);
            history[history.Length-1]=Math.Min(100,Math.Max(0,n))/100f;
        }
        void Read(long tick,DateTime now)
        {
            if(tick/1000==lastSample) return;
            if(lastSample>=0 && tick/1000-lastSample>3) samples=0;
            lastSample=tick/1000;
            var values=Engine.Expand("{cpu}|{ram}|{ramUsed}|{ramTotal}|{power}|{battery}|{uptime}",now).Split('|');
            cpu=values[0]; ram=values[1]; used=values[2]+" / "+values[3];
            power=values[4]+(values[5]=="N/A"?"":"   "+values[5]);
            uptime=values[6];
            Push(cpuHistory,cpu);
            Push(ramHistory,ram);
            samples=Math.Min(cpuHistory.Length,samples+1);
        }
        void Meter(Graphics g,RectangleF box,bool processor)
        {
            float w=box.Width,h=box.Height;
            var tone=processor?Ice:Amber;
            var history=processor?cpuHistory:ramHistory;
            var state=g.Save();
            g.TranslateTransform(box.X,box.Y);
            Faces.Box(g,Alpha(Faces.Hex("061C2B"),235),0,0,w,h,h*.067f);
            using(var p=new Pen(Alpha(tone,130),Math.Max(1,h*.008f))) g.DrawLine(p,w*.068f,1,w*.24f,1);
            float px=compact?s*.050f:s*.029f;
            Text(g,processor?"CPU":"MEMORY",w*.075f,h*.18f,px,tone,true,StringAlignment.Near);
            Text(g,processor?cpu:ram,w*.93f,h*.17f,px*1.6f,Pale,true,StringAlignment.Far);
            if(!compact) {
                Text(g,processor?Environment.ProcessorCount+" logical processors":used,w*.074f,h*.355f,px*.92f,Muted,false,StringAlignment.Near);
            }
            float left=.075f*w,width=.85f*w,baseY=h*.70f,span=h*(compact?.35f:.245f);
            using(var p=new Pen(Alpha(tone,48))) for(int i=0;i<3;i++) g.DrawLine(p,left,baseY-i*span/2,left+width,baseY-i*span/2);
            for(int i=0;i<samples;i++) {
                float step=width/history.Length,amount=history[history.Length-1-i];
                Faces.Box(g,Alpha(tone,205-i*3),left+width-step*(i+1),baseY-span*amount,step*.68f,Math.Max(1,span*amount),1);
            }
            Text(g,processor?"Uptime":"Power",left,h*.85f,px,Muted,false,StringAlignment.Near);
            Text(g,processor?uptime:power,left+width,h*.85f,px,Pale,false,StringAlignment.Far);
            g.Restore(state);
        }
        internal void Data(Graphics g,long tick,DateTime now)
        {
            Read(tick,now);
            Meter(g,cpuBox,true);
            Meter(g,ramBox,false);
            var state=g.Save();
            g.TranslateTransform(Orb.X+s/2,Orb.Y+s/2);
            Text(g,now.ToString("HH:mm",CultureInfo.InvariantCulture),0,-s*.018f,s*.132f,Pale,true);
            Text(g,now.ToString("ddd, dd MMM",CultureInfo.InvariantCulture),0,s*.109f,s*.045f,Muted);
            Arc(g,Ice,s*.008f,s*.292f,-90,(now.Second+1)*6);
            g.Restore(state);
        }
        internal void Motion(Graphics g,Point cursor)
        {
            float x=cursor.X-Orb.X-s/2,y=cursor.Y-Orb.Y-s/2;
            float angle=(float)(Math.Atan2(y,x)*180/Math.PI);
            var state=g.Save();
            g.TranslateTransform(s/2,s/2);
            Arc(g,Alpha(Ice,65),s*.026f,s*.448f,angle-20,40);
            Arc(g,Ice,s*.009f,s*.448f,angle-20,40);
            var p=Polar(s*.448f,angle);
            LoopArt.Dot(g,Pale,p.X,p.Y,s*.013f);
            Arc(g,Amber,s*.009f,s*.263f,angle+151,58);
            g.Restore(state);
        }
    }
}
