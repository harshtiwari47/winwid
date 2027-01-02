using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;

namespace WinWid
{
    internal sealed partial class Widget
    {
        internal static readonly string[] LoopAssets={"tide","orbit","bloom","fireflies"};
        internal static readonly string[] LoopData=Array.ConvertAll(LoopAssets,ReadResource);
        static string ReadResource(string asset)
        {
            using(var file=typeof(Widget).Assembly.GetManifestResourceStream("WinWid."+asset+".gif"))
            using(var data=new MemoryStream()) {
                file.CopyTo(data);
                return Convert.ToBase64String(data.ToArray());
            }
        }
        static Widget Animation(string name,string asset)
        {
            return new Widget("gif",name,LoopData[Array.IndexOf(LoopAssets,asset)]) { Height=203,Radius=26 };
        }

        static Widget Poster(string name,string text,int variant,int paper,int ink)
        {
            return new Widget("quote",name,text) {
                Variant=variant,Height=204,Radius=28,Background=paper,Foreground=ink
            };
        }

        internal bool Animated { get { return Kind=="gif" && Content.Length!=0; } }
        internal GifClip Clip;
        internal GifClip AnimationClip {
            get {
                if(Clip!=null && Clip.Source!=Content) ReleaseAnimation();
                if(Clip==null) Clip=new GifClip(Content);
                return Clip;
            }
        }
        internal int AnimationIndex { get { return Animated?AnimationClip.Index(GetTickCount64()):0; } }
        internal void ReleaseAnimation() { if(Clip!=null) Clip.Dispose(); Clip=null; }
    }

    // A single reusable Windows bitmap for each active loop. Only Rust decodes untrusted files.
    internal sealed class GifClip : IDisposable
    {
        public void Dispose()
        {
            if(current!=null) current.Dispose();
            if(backdrop!=null) backdrop.Dispose();
            current=backdrop=null;
            shown=-1;
        }
        internal readonly string Source;
        readonly byte[] data;
        readonly int builtin;
        readonly int[] ends;
        readonly int length,width,height;
        Bitmap current,backdrop;
        int shown=-1;
        internal int Shown {get{return shown;}}
        internal GifClip(string source)
        {
            Source=source;
            // Only exact bundled files have vector masters. Imported GIFs use the Rust decoder.
            builtin=Array.IndexOf(Widget.LoopData,source);
            if(builtin>=0) return;
            data=Engine.GifFrames(source);
            if(data.Length<12) throw new InvalidDataException("Truncated GIF.");
            width=BitConverter.ToInt32(data,0);
            height=BitConverter.ToInt32(data,4);
            int count=BitConverter.ToInt32(data,8);
            if(width<1 || width>960 || height<1 || height>960 || count<2 || count>160 ||
                data.Length!=12L+count*(4+4L*width*height)) throw new InvalidDataException("Invalid GIF frames.");
            length=width*height*4;
            ends=new int[count];
            int total=0;
            for(int i=0;i<count;i++) {
                int delay=BitConverter.ToInt32(data,12+i*(length+4));
                ends[i]=total=checked(total+Math.Max(20,delay));
            }
        }
        internal int Index(long milliseconds)
        {
            if(builtin>=0) return (int)(milliseconds/50%100);
            int ms=(int)(milliseconds%ends[ends.Length-1]);
            int index=Array.BinarySearch(ends,ms);
            return index<0?~index:index+1;
        }
        // Round up before the integer conversion back to 16:9. Even a single
        // missing pixel forces a software rescale on every animation frame.
        internal Bitmap CoverFrame(int index,int w,int h)
        {
            return Frame(index,Math.Max(w,(h*16+8)/9));
        }
        internal Bitmap Frame(int index,int target=640)
        {
            if(builtin>=0) {
                int side=Math.Max(320,Math.Min(960,target));
                if(current==null || current.Width!=side) {
                    if(current!=null) current.Dispose();
                    if(backdrop!=null) { backdrop.Dispose(); backdrop=null; }
                    current=new Bitmap(side,side*9/16,PixelFormat.Format32bppPArgb);
                    shown=-1;
                }
                if(index!=shown) using(var g=Graphics.FromImage(current)) {
                    if(builtin==3 || builtin==1) {
                        if(backdrop==null) {
                            backdrop=new Bitmap(side,current.Height,PixelFormat.Format32bppPArgb);
                            using(var bg=Graphics.FromImage(backdrop)) LoopArt.Draw(bg,backdrop.Size,builtin,0);
                        }
                        g.DrawImageUnscaled(backdrop,0,0);
                        if(builtin==3) LoopArt.Fireflies(g,current.Size,index);
                        else LoopArt.Orbit(g,current.Size,index);
                    } else LoopArt.Draw(g,current.Size,builtin,index);
                }
                shown=index;
                return current;
            }
            if(index==shown) return current;
            if(current==null) current=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            var bits=current.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,current.PixelFormat);
            try { Marshal.Copy(data,16+index*(length+4),bits.Scan0,length); }
            finally { current.UnlockBits(bits); }
            shown=index;
            return current;
        }
    }

    internal static partial class Faces
    {
        sealed partial class Painter
        {
            void Poster()
            {
                Color ink=w.Foreground.HasValue?Rgb(w.Foreground.Value):Ink;
                var state=g.Save();
                bool stacked=H>W*.91f;
                float s=Math.Min(W/360,H/204);
                if(stacked) {
                    s=Math.Min(W/220,H/380);
                    g.TranslateTransform(W*.5f-273*s,H*.69f-102*s);
                } else g.TranslateTransform(W-360*s,(H-204*s)/2);
                g.ScaleTransform(s,s);
                switch(w.Variant) {
                    case 0:
                        Disc(Hex("FC8354"),273,83,102);
                        for(int i=0;i<9;i++) {
                            double a=(i+1)*Math.PI/10;
                            float dx=(float)Math.Cos(a),dy=(float)Math.Sin(a);
                            using(var pen=new Pen(Hex("FC8354"),2))
                                g.DrawLine(pen,273+dx*57,83-dy*57,273+dx*64,83-dy*64);
                        }
                        for(int i=0;i<3;i++) {
                            float y=123+i*25;
                            using(var hills=new GraphicsPath())
                            using(var brush=new SolidBrush(Hex(new[]{"EBA16F","CA6357","733F50"}[i]))) {
                                hills.AddLine(-W/s,y+23,-2,y+23);
                                hills.AddBezier(-2,y+23,125,y-63,181,y+78,362,y-36);
                                hills.AddLine(362,y-36,362,210+H/s);
                                hills.AddLine(362,210+H/s,-W/s,210+H/s);
                                g.FillPath(brush,hills);
                            }
                        }
                        break;
                    case 1:
                        for(int i=0;i<4;i++)
                            Box(g,Hex(new[]{"A3C8A6","77AB8D","3B8369","155649"}[i]),164+52*i,174-i*36,54,150,6);
                        Disc(Hex("FA8649"),294,82,33);
                        if(stacked) break;
                        using(var p=new Pen(ink,3) {StartCap=LineCap.Round,EndCap=LineCap.Round}) {
                            g.DrawLine(p,38,157,88,107); g.DrawLines(p,new[]{new Point(64,107),new Point(88,107),new Point(88,131)});
                        }
                        break;
                    case 2:
                        for(int i=0;i<25;i++) Disc(Color.FromArgb(151,Color.White),12+(i*129)%335,14+(i*79)%176,2+i%2);
                        using(var p=new Pen(Hex("7465AF"),1.4f)) {
                            g.DrawEllipse(p,215,43,118,118);
                            g.DrawEllipse(p,202,30,144,144);
                        }
                        using(var b=new SolidBrush(Hex("FFC76B")))
                            g.FillPolygon(b,new[]{new Point(274,29),new Point(284,92),new Point(334,102),new Point(284,112),
                                new Point(274,175),new Point(264,112),new Point(214,102),new Point(264,92)});
                        Disc(Color.White,274,102,14);
                        break;
                    default:
                        for(int i=0;i<10;i++) {
                            double a=i*Math.PI/5;
                            Disc(Hex("ED6D87"),282+34*(float)Math.Cos(a),101+34*(float)Math.Sin(a),36);
                        }
                        Disc(Hex("FFDF74"),282,101,51);
                        Disc(ink,274,96,5); Disc(ink,290,96,5);
                        using(var pen=new Pen(ink,2.4f)) g.DrawArc(pen,271,94,22,19,20,140);
                        break;
                }
                g.Restore(state);
                if(stacked) {
                    Label(w.Expand(now),.08f,.06f,.84f,.35f,ink,true,false,true,.39f);
                    return;
                }
                bool shortBox=w.Variant<2;
                Label(w.Expand(now),.079f,shortBox?.09f:.21f,.49f,shortBox?.41f:.56f,ink,true,true,true,.43f);
            }
        }
    }
}
