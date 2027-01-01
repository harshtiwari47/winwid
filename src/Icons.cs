using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Xml;

namespace WinWid
{
    // Only the geometry in the compiled application resource is read here.
    // There is deliberately no SVG import, stylesheet, URL or script support.
    internal static class Icons
    {
        sealed class Shape
        {
            internal GraphicsPath Path;
            internal string Color;
            internal float Stroke;
        }

        static readonly Dictionary<string,List<Shape>> symbols=new Dictionary<string,List<Shape>>();

        static float Number(string s) { return float.Parse(s,CultureInfo.InvariantCulture); }

        static Icons()
        {
            var doc=new XmlDocument { XmlResolver=null };
            using(var stream=typeof(Icons).Assembly.GetManifestResourceStream("WinWid.icons.svg"))
            using(var reader=XmlReader.Create(stream,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null }))
                doc.Load(reader);
            foreach(XmlElement symbol in doc.DocumentElement.ChildNodes) {
                var shapes=new List<Shape>();
                foreach(XmlElement node in symbol.ChildNodes) {
                    Func<string,float> n=key=>Number(node.GetAttribute(key));
                    GraphicsPath p;
                    if(node.LocalName=="rect")
                        p=ClockFace.Rounded(new RectangleF(n("x"),n("y"),n("width"),n("height")),n("rx"));
                    else {
                        p=new GraphicsPath();
                        if(node.LocalName=="circle") {
                            float r=n("r");
                            p.AddEllipse(n("cx")-r,n("cy")-r,2*r,2*r);
                        } else {
                            p.AddLines(node.GetAttribute("points").Split(' ').Select(pair=>{
                                var xy=pair.Split(',');
                                return new PointF(Number(xy[0]),Number(xy[1]));
                            }).ToArray());
                            if(node.LocalName=="polygon") p.CloseFigure();
                        }
                    }
                    bool stroke=node.HasAttribute("stroke");
                    shapes.Add(new Shape{ Path=p,Color=node.GetAttribute(stroke?"stroke":"fill"),
                        Stroke=stroke?n("stroke-width"):0 });
                }
                symbols.Add(symbol.GetAttribute("id"),shapes);
            }
        }

        internal static void Draw(Graphics g,string key,float x,float y,float size,Color tint)
        {
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(x,y);
            g.ScaleTransform(size/32,size/32);
            foreach(var shape in symbols[key]) {
                var color=shape.Color=="currentColor"?tint:ColorTranslator.FromHtml(shape.Color);
                if(shape.Stroke>0) {
                    using(var pen=new Pen(color,shape.Stroke){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})
                        g.DrawPath(pen,shape.Path);
                } else using(var b=new SolidBrush(color)) g.FillPath(b,shape.Path);
            }
            g.Restore(state);
        }
    }
}
