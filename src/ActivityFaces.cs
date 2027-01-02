using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WinWid
{
    internal static partial class Faces
    {
        sealed partial class Painter
        {
            void InteractiveFace()
            {
                if(w.Kind=="media") {
                    w.Marquee=false;
                    if(w.Variant==3) CoverPlayer(); else Music();
                }
                else if(w.Kind=="pet") Pet();
                else if(w.Kind=="room") Room();
                else if(w.Kind=="water") Water();
                else if(w.TimerFace) Timepiece();
                else if(w.Kind=="note") {
                    Color ink=w.Theme==5?Color.White:Ink;
                    int n=w.Lines.Length;
                    float header=NoteHeader(W,H);
                    float size=Math.Min(W*.073f,header*.48f);
                    string count=n.ToString()+(n==1?" item":" items");
                    if(w.LastNotePage>0) {
                        Label(w.Name,.055f,header*.11f/H,.335f,header*.78f/H,ink,true,true,factor:.54f);
                        Label((w.NoteStart/Rows(w)+1)+"/"+(w.LastNotePage+1),.518f,header*.19f/H,.154f,header*.62f/H,ink,true,factor:.52f);
                    } else if(H>W*.68f) {
                        Label(w.Name,.07f,header*.09f/H,.67f,header*.53f/H,ink,true,true,factor:.59f);
                        Label(count,.073f,header*.60f/H,.66f,header*.32f/H,ink,false,true,factor:.60f);
                    } else {
                        Label(w.Name,.065f,(header-size*1.5f)/2/H,.49f,size*1.5f/H,ink,true,true);
                        Label(count,.57f,.24f*header/H,.19f,.52f*header/H,ink,false);
                    }
                    if(n==0) Label("Use + to add an item",.09f,.38f,.82f,.25f,ink,false);
                } else {
                    Label(w.Name,.06f,.075f,.88f,.175f,Color.White);
                    Label(w.Count.ToString(),.06f,.246f,.88f,.34f,Color.White);
                }
            }

            void Disc(Color color,float x,float y,float d)
            {
                using(var b=new SolidBrush(color)) g.FillEllipse(b,x-d/2,y-d/2,d,d);
            }

            void Ring(float x,float y,float d,float progress,Color tone)
            {
                using(var pen=new Pen(Color.FromArgb(48,tone),d*.085f)) {
                    g.DrawEllipse(pen,x-d/2,y-d/2,d,d);
                    pen.Color=tone;
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    if(progress>0) g.DrawArc(pen,x-d/2,y-d/2,d,d,-90,360*progress);
                }
            }

            void Music()
            {
                var song=Playback.Info;
                bool idle=song[0]=="idle",playing=song[0]=="playing";
                bool wave=w.Variant==2;
                Color tone=Hex(w.Variant==0?"6DF2C5":wave?"D5B5FF":"FFD282");
                float x=W*.219f,y=(idle?.5f:.346f)*H,d=Math.Min(W*.27f,H*(idle?.68f:.48f));
                if(w.Variant==1) {
                    Disc(Hex("241A2C"),x,y,d);
                    using(var pen=new Pen(Color.FromArgb(55,Color.White),Math.Max(1,d*.009f))) {
                        for(int i=5;i<=9;i++) { float a=d*i/20; g.DrawEllipse(pen,x-a,y-a,2*a,2*a); }
                        pen.Width=d*.04f;
                        g.DrawArc(pen,x-.45f*d,y-.45f*d,.9f*d,.9f*d,195,41);
                    }
                    Disc(tone,x,y,d*.4f);
                    Disc(Ink,x,y,d*.09f);
                } else if(!wave) {
                    Box(g,Color.FromArgb(30,tone),x-d/2,y-d/2,d,d,d*.28f);
                    using(var p=new Pen(tone,d*.066f)) {
                        g.DrawLines(p,new[]{new PointF(x-.11f*d,y+.15f*d),new PointF(x-.11f*d,y-.165f*d),
                            new PointF(x+.21f*d,y-.23f*d),new PointF(x+.21f*d,y+.09f*d)});
                    }
                    Disc(tone,x-.19f*d,y+.16f*d,d*.22f);
                    Disc(tone,x+.13f*d,y+.1f*d,d*.22f);
                }
                if(wave || w.Variant==0) {
                    int bars=wave?29:10;
                    for(int i=0;i<bars;i++) {
                        float v=(float)(.25+.7*Math.Abs(Math.Sin(i*2.36+.3)*Math.Cos(.24*i)));
                        float h=v*H*(wave?.133f:.08f);
                        float cx=wave?W*(.5f+(i-14)*.021f):W*(.68f+i*.023f);
                        float cy=H*(wave?(idle?.23f:.147f):(idle?.345f:.149f));
                        Box(g,Color.FromArgb(100+i*145/bars,tone),cx,cy-h/2,.012f*W,h,.006f*W);
                    }
                }
                float left=wave?.08f:.398f,width=wave?.84f:.54f;
                if(!wave) Label(playing?"PLAYING":idle?"MUSIC":"PAUSED",left,idle?.27f:.08f,w.Variant==0?.255f:width,.14f,tone,true,true);
                if(idle) {
                    Label(song[1],left,.404f,width,.204f,Color.White,true,!wave);
                    Label(song[2],left,.625f,width,.136f,Hex("DFE9FF"),false,!wave);
                    return;
                }
                Track(string.IsNullOrWhiteSpace(song[1])?"Unknown track":song[1],left,idle?.404f:.225f,width,.212f,Color.White,true,!wave);
                Track(song[2],left,idle?.61f:.438f,width,.143f,Hex("DFE9FF"),false,!wave);
            }

            void Drop(float x,float y,float d,Color color)
            {
                using(var path=new GraphicsPath())
                using(var brush=new SolidBrush(color)) {
                    path.AddBezier(x,y-.56f*d,x+.18f*d,y-.23f*d,x+.42f*d,y-.12f*d,x+.42f*d,y+.14f*d);
                    path.AddArc(x-.42f*d,y-.28f*d,.84f*d,.84f*d,0,180);
                    path.AddBezier(x-.42f*d,y+.14f*d,x-.42f*d,y-.12f*d,x-.18f*d,y-.23f*d,x,y-.56f*d);
                    g.FillPath(brush,path);
                }
                Disc(Color.FromArgb(125,Color.White),x-.18f*d,y+.15f*d,d*.14f);
            }

            void Water()
            {
                Color aqua=Hex("7AF4FF");
                float pct=w.Count/8f;
                string value=w.Count+" / 8";
                if(w.Variant==1) {
                    Label("HYDRATION",.08f,.065f,.48f,.18f,aqua,true,true);
                    Label(value,.59f,.05f,.33f,.225f,Color.White);
                    for(int i=0;i<8;i++) Drop((.121f+i*.108f)*W,.442f*H,Math.Min(W*.093f,H*.28f),
                        i<w.Count?aqua:Color.FromArgb(68,Color.White));
                    return;
                }
                float x=W*.235f,y=H*.346f,d=Math.Min(H*.49f,W*.275f);
                if(w.Variant==0) {
                    Ring(x,y,d,pct,aqua);
                    Drop(x,y,d*.53f,aqua);
                } else {
                    using(var globe=new GraphicsPath()) {
                        globe.AddEllipse(x-d/2,y-d/2,d,d);
                        var state=g.Save(); g.SetClip(globe,CombineMode.Intersect);
                        g.FillPath(Brushes.LightCyan,globe);
                        for(int i=0;i<2;i++) {
                            float level=y+d*(.44f-pct*.91f)+i*d*.055f;
                            using(var path=new GraphicsPath())
                            using(var b=new SolidBrush(Hex(i==0?"44CAEC":"2179EB"))) {
                                path.AddBezier(x-d/2,level,x-d*.14f,level+d*(i==0?.24f:-.24f),x+d*.17f,level-d*(i==0?.24f:-.24f),x+d/2,level);
                                path.AddLine(x+d/2,y+d,x-d/2,y+d);
                                g.FillPath(b,path);
                            }
                        }
                        g.Restore(state);
                    }
                    Drop(x,y,d*.33f,Hex("44CAF2"));
                }
                Label("HYDRATION",.43f,.07f,.5f,.15f,aqua,true,true);
                Label(value,.425f,.174f,.5f,.33f,Color.White,true,true);
                Label(w.Count==8?"Goal reached":"glasses of water",.43f,.48f,.5f,.13f,Color.White,false,true);
            }

            void Timepiece()
            {
                bool focus=w.Kind=="pomodoro";
                long ms=w.ReadTime(Widget.GetTickCount64());
                if(focus) ms=w.PhaseTime(ms);
                bool rest=focus && ms>=w.Work;
                int restLength=focus?w.RestLength(w.ReadTime(Widget.GetTickCount64())):0;
                long seconds=focus?((rest?w.Work+restLength:w.Work)-ms+999)/1000:ms/1000;
                string caption=focus?(rest?"BREAK":"FOCUS"):"STOPWATCH";
                string detail=focus?(rest?"Up next   "+w.Work/60000+" min focus":"Up next   "+restLength/60000+" min break"):
                    w.Lap>0?"Lap   "+Widget.SplitTime(w.Lap):w.Running?"Running":ms>0?"Paused":"Ready";
                Color accent=Hex(focus?(rest?"86FFD5":"FFE5AD"):w.Variant==1?"79F8CC":"FFAAD9");
                float progress=focus?(rest?(ms-w.Work)/(float)restLength:ms/(float)w.Work):ms%60000/60000f;
                if(focus && w.Variant>=3) { FocusClock(seconds,progress,rest); return; }
                bool orbit=w.Variant==1;
                float left=orbit?.417f:.06f,width=orbit?.495f:.88f;
                if(orbit) {
                    float x=W*.226f,y=H*.34f,d=Math.Min(W*.263f,H*.46f);
                    Ring(x,y,d,progress,accent);
                    Disc(accent,x,y,d*.096f);
                    using(var p=new Pen(accent,d*.041f)) {
                        float angle=(float)(2*Math.PI*progress);
                        g.DrawLine(p,x,y,x+d*.31f*(float)Math.Sin(angle),y-d*.31f*(float)Math.Cos(angle));
                    }
                }
                bool blocks=w.Variant==2;
                if(blocks) {
                    for(int i=0;i<16;i++)
                        Box(g,Color.FromArgb(i<16*progress?230:51,accent),W*(.097f+.051f*i),.568f*H,W*.041f,.055f*H,H*.024f);
                }
                if(blocks && !focus && w.Lap>0) caption="LAP   "+Widget.SplitTime(w.Lap);
                Label(caption+(w.Running?"  /  LIVE":ms>0?"  /  PAUSED":""),left,.055f,width,.14f,accent,true,orbit);
                Label(focus?Widget.Duration(seconds):w.Running?Widget.Duration(seconds)+"."+(ms%1000/100):Widget.SplitTime(ms),left,.163f,width,blocks?.365f:.34f,Color.White,true,orbit);
                if(!blocks) Label(detail,left,.49f,width,.124f,accent,false,orbit);
            }
        }
    }
}
