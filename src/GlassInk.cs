using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WinWid
{
    internal static partial class Faces
    {
        sealed partial class Painter
        {
            // The desktop shows through between glyphs. The first line is the display
            // lettering, with optional smaller live text below.
            void GlassLettering(string value)
            {
                var lines=value.Split(new[]{'\n'},2);
                bool sub=lines.Length==2 && !string.IsNullOrWhiteSpace(lines[1]);
                var area=new RectangleF(W*.05f,H*.04f,W*.90f,H*(sub?.68f:.92f));
                var style=w.Style==0?FontStyle.Bold:(FontStyle)(w.Style-1);
                var color=w.Foreground.HasValue?Rgb(w.Foreground.Value):Color.White;
                using(var font=new Font(Widget.Fonts[w.Family],80,style,GraphicsUnit.Pixel))
                using(var path=new GraphicsPath(FillMode.Winding))
                using(var family=font.FontFamily) {
                    if(!string.IsNullOrWhiteSpace(lines[0]))
                        path.AddString(lines[0],family,(int)style,80,PointF.Empty,StringFormat.GenericTypographic);
                    var r=path.GetBounds();
                    if(r.Width>0 && r.Height>0) {
                        float scale=Math.Min(area.Width/r.Width,area.Height/r.Height);
                        scale*=Math.Min(1,(w.Scale==0?100:w.Scale)/115f);
                        float gap=area.Width-r.Width*scale;
                        float x=area.Left+(w.Variant==1?0:w.Variant==2?gap:gap/2);
                        float y=area.Top+(area.Height-r.Height*scale)/2;
                        using(var transform=new Matrix(scale,0,0,scale,x-scale*r.X,y-scale*r.Y))
                            path.Transform(transform);
                        r=path.GetBounds();
                        var state=g.Save();
                        g.TranslateTransform(0,r.Height*.035f);
                        using(var shade=new SolidBrush(Color.FromArgb(75,14,24,60))) g.FillPath(shade,path);
                        g.Restore(state);
                        var frost=w.Foreground.HasValue?Mix(color,Color.White,.55f):Hex("EBFCFF");
                        using(var ink=new LinearGradientBrush(RectangleF.Inflate(r,1,1),color,frost,80f)) {
                            ink.InterpolationColors=new ColorBlend {
                                Positions=new[]{0f,.38f,.57f,.85f,1f},
                                Colors=new[]{frost,color,Color.FromArgb(170,w.Foreground.HasValue?color:Hex("AFD8FF")),
                                    Color.FromArgb(225,w.Foreground.HasValue?color:Hex("E4D6FF")),frost}
                            };
                            // Fill the winding silhouette once. Outlining individual glyphs exposes cursive joins.
                            g.FillPath(ink,path);
                        }

                    }
                }
                if(sub) {
                    var align=w.Variant==1?StringAlignment.Near:w.Variant==2?StringAlignment.Far:StringAlignment.Center;
                    var box=new RectangleF(area.Left,H*.733f,area.Width,H*.22f);
                    using(var fmt=new StringFormat {Alignment=align,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter})
                    using(var type=Ui.Font(Math.Max(6,(int)Math.Min(H*.118f,W*.055f)),true))
                    using(var shade=new SolidBrush(Color.FromArgb(122,10,17,42)))
                    using(var tint=new SolidBrush(color)) {
                        box.Offset(0,1);
                        g.DrawString(lines[1],type,shade,box,fmt);
                        box.Offset(0,-1);
                        g.DrawString(lines[1],type,tint,box,fmt);
                    }
                }
            }
        }
    }
}
