using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WinWid
{
    internal sealed partial class Widget
    {
        // Hover is transient and never part of an export.
        internal float Lift;
    }

    internal static partial class Faces
    {
        internal static Rectangle FolderBounds(Size size)
        {
            float s=Math.Min(size.Width/320f,size.Height/254f);
            return Rectangle.Round(new RectangleF(size.Width/2f-154*s,size.Height/2f-112*s,308*s,231*s));
        }

        sealed partial class Painter
        {
            void FileFolder()
            {
                float s=Math.Min(W/320,H/254);
                var state=g.Save();
                g.TranslateTransform((W-320*s)/2,(H-254*s)/2);
                g.ScaleTransform(s,s);
                var tint=Rgb(w.Background??0x25252C);
                var light=Mix(tint,Hex("95ACF8"),.51f);
                var dark=Mix(tint,Hex("10142D"),.62f);
                if(w.Effect==1 || w.Effect>=Widget.FirstMaterial) light=Mix(light,Rgb(w.Gradient??0x7958ED),.6f);
                if(w.Effect==2 || w.Effect==4) light=Mix(light,Color.White,.25f);
                if(w.Effect==3) dark=Mix(tint,Color.Black,.14f);
                if(w.Effect==5) dark=Mix(tint,Color.Black,.68f);
                if(w.Effect==6) light=Mix(light,Hex("7EDCFF"),.35f);
                int alpha=255*(w.Opacity??100)/100;
                var ink=Rgb(w.Foreground??0xffffff);
                int count=FilePins.Paths(w.Content).Length;
                float radius=Math.Min(39,w.Radius??28);
                for(int i=10;i>0;i--) Box(g,Color.FromArgb(6,Color.Black),26-i,203-i,268+2*i,37+1.25f*i,radius);
                using(var back=ClockFace.Rounded(new RectangleF(20,27,280,202),radius))
                using(var shade=new LinearGradientBrush(new Rectangle(20,26,280,206),Color.FromArgb(alpha,light),Color.FromArgb(alpha,dark),83f))
                using(var rim=new Pen(Color.FromArgb(130,Color.White),1.4f)) {
                    g.FillPath(shade,back);
                    g.DrawPath(rim,back);
                }
                for(int i=2;i>=0;i--) {
                    var saved=g.Save();
                    g.TranslateTransform(113+i*47+(i-1)*12*w.Lift,46+i*8-w.Lift*(18-i*3));
                    g.RotateTransform((i-1)*(8+5*w.Lift));
                    Box(g,Color.FromArgb(38,Color.Black),-77,2,156,156,16);
                    using(var sheet=ClockFace.Rounded(new RectangleF(-76,0,152,151),15))
                    using(var paper=new LinearGradientBrush(new Rectangle(-78,-1,156,154),Hex(i==0?"F8FDFF":i==1?"ACEAFF":"A49CFF"),Hex("7D99F2"),90f))
                        g.FillPath(paper,sheet);
                    Box(g,Color.FromArgb(155,light),-57,16,42,7,3);
                    for(int j=1;j<4;j++) Box(g,Color.FromArgb(62,dark),-57,17+j*14,j==3?76:112,4,2);
                    g.Restore(saved);
                }
                using(var path=new GraphicsPath()) {
                    float r=radius;
                    path.AddBezier(8,75+r,8,75+r*.43f,8+r*.43f,75,8+r,75);
                    path.AddLine(8+r,75,137,75);
                    path.AddBezier(137,75,164,75,168,116,195,116);
                    path.AddLine(195,116,312-r,116);
                    path.AddBezier(312-r,116,312-r*.4f,116,314,116+r*.46f,312,116+r);
                    path.AddLine(312,116+r,303,242-r);
                    path.AddBezier(303,242-r,302,242-r*.43f,303-r*.5f,242,303-r,242);
                    path.AddLine(303-r,242,17+r,242);
                    path.AddBezier(17+r,242,17+r*.43f,242,18,242-r*.43f,17,242-r);
                    path.CloseFigure();
                    var clip=g.Save();
                    g.SetClip(path,CombineMode.Intersect);
                    // Frosted silhouettes continue the paper stack beneath the lip.
                    using(var wash=new LinearGradientBrush(new Rectangle(6,72,310,174),light,dark,86f)) {
                        wash.InterpolationColors=new ColorBlend {
                            Positions=new[]{0f,.38f,.84f,1f},
                            Colors=new[]{Color.FromArgb(alpha,Mix(light,Color.White,.23f)),Color.FromArgb(alpha,light),
                                Color.FromArgb(alpha,tint),Color.FromArgb(alpha,dark)}
                        };
                        g.FillRectangle(wash,5,73,312,174);
                    }
                    for(int i=16;i>=1;i--) {
                        Box(g,Color.FromArgb((w.Opacity??100)*2/100,Hex("BFDAFF")),55-i,41-i,208+2*i,117+2*i,22+i);
                    }
                    using(var shine=new LinearGradientBrush(new Rectangle(5,70,311,180),Color.White,Color.Black,4f)) {
                        shine.InterpolationColors=new ColorBlend {
                            Positions=new[]{0f,.045f,.22f,.69f,.94f,1f},
                            Colors=new[]{Color.FromArgb(132,Color.White),Color.FromArgb(4,Color.White),
                                Color.FromArgb(28,Color.White),Color.Transparent,Color.FromArgb(52,Color.Black),Color.FromArgb(126,Color.White)}
                        };
                        g.FillRectangle(shine,5,70,312,180);
                    }
                    g.Restore(clip);
                    using(var edge=new Pen(w.Border>0?Rgb(w.BorderColor):Color.FromArgb(107,Color.White),w.Border>0?w.Border:1.2f))
                        g.DrawPath(edge,path);
                }
                using(var font=new Font(Ui.Typeface,24*(w.Scale==0?100:w.Scale)/100f,w.Style==0?FontStyle.Bold:(FontStyle)(w.Style-1),GraphicsUnit.Pixel))
                using(var small=Ui.Font(16))
                using(var brush=new SolidBrush(ink))
                using(var sub=new SolidBrush(Color.FromArgb(204,ink)))
                using(var fmt=new StringFormat {Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap,LineAlignment=StringAlignment.Center}) {
                    g.DrawString(w.Name,font,brush,new RectangleF(32,158,207,38),fmt);
                    g.DrawString(count==0?"Drop files here":count+(count==1?" item":" items"),small,sub,33,198);
                }
                Box(g,Color.FromArgb(45,ink),242,173,44,44,22);
                using(var pen=new Pen(ink,2.3f){StartCap=LineCap.Round,EndCap=LineCap.Round}) {
                    if(count==0) {g.DrawLine(pen,256,195,272,195);g.DrawLine(pen,264,187,264,203);}
                    else g.DrawLines(pen,new[]{new Point(257,198),new Point(264,191),new Point(271,198)});
                }
                g.Restore(state);
            }
        }
    }
}
