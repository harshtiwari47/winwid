using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed class PhotoSet : Form
    {
        readonly List<string> photos;
        readonly Label status;
        readonly ActionButton save,remove,earlier,later;
        readonly ListBox strip;
        readonly List<Bitmap> thumbs=new List<Bitmap>();
        internal string Value { get {return string.Join("\n",photos);} }

        internal static string Collect(IEnumerable<string> current,string[] paths)
        {
            var next=current.ToList();
            if(paths.Length==0 || next.Count+paths.Length>10)
                throw new InvalidDataException("A gallery holds up to 10 photos. Remove some before adding more.");
            int size=next.Sum(s=>s.Length+1);
            foreach(string path in paths) {
                var data=WidgetStore.ReadPhoto(path);
                size+=data.Length+1;
                if(size>16*1024*1024) throw new InvalidDataException("Choose fewer or smaller photos for this gallery.");
                next.Add(data);
            }
            return string.Join("\n",next);
        }

        internal PhotoSet(string[] images)
        {
            photos=images.ToList();
            Text="WinWid   •   Photos";
            Font=Ui.Font(15);
            StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MinimizeBox=MaximizeBox=false;
            AutoScaleMode=AutoScaleMode.None;
            BackColor=Color.White;
            ClientSize=new Size(636,480);
            Ui.Label(this,"Gallery photos",24,14,370,42,23,true);
            var add=Ui.Button(this,"Add photos…",444,17,166,39,Pick);
            add.Filled=true;
            add.Glyph="plus";
            Ui.Label(this,"Use Ctrl or Shift to select several photos, or drop files here from Explorer.",26,58,584,38,14).ForeColor=Ui.Muted;
            strip=new ListBox { Bounds=new Rectangle(26,104,428,292),IntegralHeight=false,ItemHeight=71,
                DrawMode=DrawMode.OwnerDrawFixed,BorderStyle=BorderStyle.FixedSingle,AccessibleName="Photo order" };
            strip.DrawItem+=DrawThumb;
            strip.AllowDrop=true;
            strip.DragEnter+=delegate(object sender,DragEventArgs e) {
                e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop,false)?DragDropEffects.Copy:DragDropEffects.None;
            };
            strip.DragDrop+=delegate(object sender,DragEventArgs e) {
                try {
                    var paths=e.Data.GetData(DataFormats.FileDrop,false) as string[];
                    if(paths!=null) Append(paths);
                } catch(Exception ex) { Ui.Alert(ex); }
            };
            Controls.Add(strip);
            earlier=Ui.Button(this,"Move up",470,104,140,40,delegate {MoveBy(-1);});
            later=Ui.Button(this,"Move down",470,155,140,40,delegate {MoveBy(1);});
            remove=Ui.Button(this,"Remove",470,206,140,40,RemoveSelected);
            status=Ui.Label(this,"",25,414,295,42,14,true);
            CancelButton=Ui.Button(this,"Cancel",342,416,104,41,delegate{DialogResult=DialogResult.Cancel;});
            save=Ui.Button(this,"Use photos",458,416,152,41,delegate{DialogResult=DialogResult.OK;});
            save.Filled=true;
            strip.SelectedIndexChanged+=delegate{Sync();};
            Reload(0);
        }
        void DrawThumb(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=photos.Count) return;
            var g=e.Graphics;
            var r=e.Bounds;
            using(var wash=new SolidBrush((e.State & DrawItemState.Selected)!=0?Faces.Hex("EDE8FF"):Color.White))
                g.FillRectangle(wash,r);
            g.DrawImageUnscaled(thumbs[e.Index],r.X+11,r.Y+6);
            TextRenderer.DrawText(g,"Photo "+(e.Index+1),Font,new Rectangle(r.X+118,r.Y,260,r.Height),Ui.Ink,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
        }
        void Pick()
        {
            using(var file=new OpenFileDialog { Multiselect=true,AutoUpgradeEnabled=true,RestoreDirectory=true,
                Title="Add one or more photos",Filter="PNG and JPEG images|*.png;*.jpg;*.jpeg" }) {
                if(file.ShowDialog(this)!=DialogResult.OK) return;
                try { Append(file.FileNames); } catch(Exception e) {Ui.Alert(e);}
            }
        }
        internal void Append(string[] paths)
        {
            var next=Collect(photos,paths).Split('\n');
            int start=photos.Count;
            photos.Clear();
            photos.AddRange(next);
            Reload(start);
        }
        void RemoveSelected()
        {
            int i=strip.SelectedIndex;
            if(i<0) return;
            photos.RemoveAt(i);
            Reload(i);
        }
        void MoveBy(int direction)
        {
            int i=strip.SelectedIndex,j=i+direction;
            if(i<0 || j<0 || j>=photos.Count) return;
            var item=photos[i];
            photos.RemoveAt(i);
            photos.Insert(j,item);
            Reload(j);
        }
        void Sync()
        {
            int i=strip.SelectedIndex;
            earlier.Enabled=i>0;
            later.Enabled=i>=0 && i<photos.Count-1;
            remove.Enabled=i>=0;
            save.Enabled=photos.Count>=2;
            status.Text=photos.Count+" / 10 photos"+(save.Enabled?"":"    ·    Add at least two");
        }
        void Reload(int selected)
        {
            strip.BeginUpdate();
            try {
                strip.Items.Clear();
                foreach(var b in thumbs) b.Dispose();
                thumbs.Clear();
                foreach(string data in photos) {
                    var thumb=new Bitmap(92,59);
                    using(var src=Engine.Decode(data))
                    using(var g=Graphics.FromImage(thumb)) {
                        g.Clear(Ui.Canvas);
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        float f=Math.Min(92f/src.Width,59f/src.Height);
                        g.DrawImage(src,(92-src.Width*f)/2,(59-src.Height*f)/2,src.Width*f,src.Height*f);
                    }
                    thumbs.Add(thumb);
                    strip.Items.Add("Photo "+thumbs.Count);
                }
                strip.SelectedIndex=Math.Min(photos.Count-1,selected);
                Sync();
            } finally { strip.EndUpdate(); }
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) foreach(var image in thumbs) image.Dispose();
            base.Dispose(disposing);
        }
    }
}
