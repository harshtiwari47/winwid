using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed partial class Manager
    {
        readonly Panel collections=new Panel();
        string selected=Widget.Packs[0];
        bool custom;
        static readonly string[] PersonalIcons={"folder","heart","spark","image","moon","sorbet","bolt","minimal","system","colors"};
        static readonly string[] PersonalNames={"Folder","Heart","Sparkles","Picture","Moon","Sorbet","Lightning","Shapes","Pulse","Palette"};
        static readonly string[] BuiltInIcons={"gallery","stack","minimal","system","moon","sorbet","bolt"};

        sealed class Collection
        {
            internal string Name,Icon;
            internal int Count;
            internal bool Custom;
        }

        Collection[] Available()
        {
            var defaults=Widget.Packs.Select((name,i)=>new Collection {
                Name=name,Icon=BuiltInIcons[i],Count=i==0?gallery.Length+host.Catalog.Library.Count:gallery.Count(w=>w.Label==name)
            });
            var personal=host.Catalog.Categories.Select((name,i)=>new Collection {
                Name=name,Icon=PersonalIcons[host.Catalog.CategoryIcons[i]],Count=host.Catalog.Library.Count(w=>w.Pack==name),Custom=true
            });
            // Keep user collections adjacent to the core filters, even in a small window.
            return defaults.Take(4).Concat(personal).Concat(defaults.Skip(4)).ToArray();
        }

        void SelectPack(string name,bool personal=false)
        {
            selected=name;
            custom=personal;
            ShowPage(false);
        }

        static Color LabelTint(string icon)
        {
            switch(icon) {
                case "stack": case "sorbet": return Faces.Hex("FFF0DA");
                case "minimal": case "bolt": return Faces.Hex("DCF8EE");
                case "system": case "image": return Faces.Hex("E2EEFF");
                case "folder": case "heart": return Faces.Hex("FDE6F4");
                default: return Faces.Hex("EBE7FF");
            }
        }

        ActionButton CollectionButton(Control parent,Collection c,int x,int y,int width,Action action)
        {
            var b=Ui.Button(parent,c.Name,x,y,width,44,action);
            b.AccessibleName=c.Name;
            b.Tint=LabelTint(c.Icon);
            b.Glyph=c.Icon;
            b.Selected=selected==c.Name && custom==c.Custom;
            b.Badge=c.Count.ToString();
            return b;
        }

        static int LabelWidth(Collection c,Font font)
        {
            return Math.Min(222,TextRenderer.MeasureText(c.Name,font).Width+88);
        }

        void CollectionStrip()
        {
            collections.SuspendLayout();
            while(collections.Controls.Count>0) collections.Controls[0].Dispose();
            var all=Available();
            var active=all.FirstOrDefault(c=>c.Name==selected && c.Custom==custom);
            if(active==null) { selected=Widget.Packs[0]; custom=false; active=all[0]; }
            int x=0;
            const int gap=9, moreWidth=116;
            using(var font=Ui.Font(14,true)) {
                bool overflow=all.Sum(c=>LabelWidth(c,font)+gap)-gap>collections.Width;
                int limit=collections.Width-(overflow?moreWidth+gap:0);
                var visible=all.ToList();
                if(overflow) {
                    int used=0;
                    visible.Clear();
                    foreach(var c in all) {
                        int slot=LabelWidth(c,font)+gap;
                        if(used+slot-gap>limit) break;
                        visible.Add(c);
                        used+=slot;
                    }
                    if(!visible.Contains(active)) {
                        int slot=LabelWidth(active,font);
                        while(visible.Count>1 && used+slot>limit) {
                            used-=LabelWidth(visible.Last(),font)+gap;
                            visible.RemoveAt(visible.Count-1);
                        }
                        visible.Add(active);
                    }
                }
                foreach(var c in visible) {
                    int width=LabelWidth(c,font);
                    CollectionButton(collections,c,x,0,width,delegate { SelectPack(c.Name,c.Custom); });
                    x+=width+gap;
                }
                if(overflow) {
                    var more=Ui.Button(collections,"More  +"+(all.Length-visible.Count),x,0,moreWidth,44,ChooseCollection);
                    more.AccessibleName="More categories";
                    more.Glyph="gallery";
                }
            }
            collections.ResumeLayout();
        }

        void ChooseCollection()
        {
            using(var dialog=new Form { Text="WinWid",BackColor=Ui.Canvas,Font=Ui.Font(15),
                ClientSize=new Size(482,486),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false })
            {
                Ui.Label(dialog,"Browse categories",20,9,320,46,22,true);
                dialog.CancelButton=Ui.Button(dialog,"Close",367,15,91,36,delegate{ dialog.DialogResult=DialogResult.Cancel; });
                Ui.Label(dialog,"Find a category",21,58,255,23,13,true);
                var find=new TextBox { Bounds=new Rectangle(24,86,434,30),AccessibleName="Find a category",MaxLength=28 };
                var list=new Panel {Bounds=new Rectangle(24,128,434,338),AutoScroll=true};
                dialog.Controls.Add(find);
                dialog.Controls.Add(list);
                var all=Available();
                Collection choice=null;
                Action filter=delegate {
                    list.SuspendLayout();
                    list.AutoScrollPosition=Point.Empty;
                    while(list.Controls.Count>0) list.Controls[0].Dispose();
                    int y=0;
                    foreach(var c in all.Where(p=>p.Name.IndexOf(find.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0)) {
                        CollectionButton(list,c,0,y,410,delegate { choice=c; dialog.DialogResult=DialogResult.OK; });
                        y+=51;
                    }
                    if(y==0) Ui.Label(list,"No matching categories.",0,12,410,38,15);
                    list.ResumeLayout(true);
                };
                find.TextChanged+=delegate { filter(); };
                find.KeyDown+=(sender,e)=>{
                    if(e.KeyCode==Keys.Enter && list.Controls[0] is ActionButton) {
                        e.SuppressKeyPress=true;
                        ((ActionButton)list.Controls[0]).PerformClick();
                    }
                };
                filter();
                dialog.Shown+=delegate { find.Focus(); };
                if(dialog.ShowDialog(this)==DialogResult.OK && choice!=null) SelectPack(choice.Name,choice.Custom);
            }
        }

        bool CategoryDialog(string oldName,Widget original,Widget design,Form owner)
        {
            bool saving=design!=null, renaming=oldName!=null;
            using(var dialog=new Form {Text="WinWid",BackColor=Ui.Canvas,Font=Ui.Font(15),
                ClientSize=new Size(482,302),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false})
            {
                Ui.Label(dialog,saving?"Save to category":renaming?"Edit category":"New category",21,10,362,45,23,true);
                Ui.Label(dialog,saving?"Choose a category or type a new name.":"Category name",23,58,370,24,14).ForeColor=Ui.Muted;
                var field=new ComboBox {Bounds=new Rectangle(26,88,429,31),MaxLength=28,AccessibleName="Category name"};
                if(saving) field.Items.AddRange(host.Catalog.Categories.ToArray());
                field.Text=oldName??(saving?(original!=null?original.Pack:custom?selected:"My widgets"):"");
                dialog.Controls.Add(field);
                Ui.Label(dialog,"Category icon",23,130,340,24,14,true);
                var options=new ActionButton[PersonalIcons.Length];
                int icon=0;
                Action<int> selectIcon=i=>{
                    icon=i;
                    for(int n=0;n<options.Length;n++) {
                        options[n].Selected=i==n;
                        options[n].Invalidate();
                    }
                };
                for(int n=0;n<options.Length;n++){
                    int index=n;
                    var button=Ui.Button(dialog,"",26+n*44,164,39,41,delegate { selectIcon(index); });
                    button.Glyph=PersonalIcons[n];
                    button.AccessibleName=PersonalNames[n]+" icon";
                    options[n]=button;
                }
                Action syncIcon=delegate {
                    int i=host.Catalog.Categories.IndexOf(field.Text.Trim());
                    if(i>=0) selectIcon(host.Catalog.CategoryIcons[i]);
                };
                selectIcon(0);
                syncIcon();
                if(saving) field.TextChanged+=delegate { syncIcon(); };
                dialog.CancelButton=Ui.Button(dialog,"Cancel",218,237,100,40,delegate{ dialog.DialogResult=DialogResult.Cancel; });
                var ok=Ui.Button(dialog,saving||renaming?"Save":"Create",328,237,127,40,delegate{
                    string name=field.Text.Trim();
                    if(!saving && !renaming && host.Catalog.Categories.Contains(name)) {
                        Ui.Alert(new Exception("A category with this name already exists.")); return;
                    }
                    try {
                        if(!host.Catalog.Categories.Contains(name) && Widget.Packs.Contains(name,StringComparer.OrdinalIgnoreCase))
                            throw new InvalidOperationException("This name is already used by a built-in collection.");
                        host.EditLibrary(oldName,name,original,design,icon);
                        custom=true;
                        selected=name;
                        dialog.DialogResult=DialogResult.OK;
                    } catch(Exception e) { Ui.Alert(e); }
                });
                ok.Filled=true;
                dialog.AcceptButton=ok;
                if(dialog.ShowDialog(owner)!=DialogResult.OK) return false;
                if(!saving) SelectPack(selected,true);
                return true;
            }
        }

        void CategoryOptions()
        {
            var menu=new ContextMenuStrip {Font=Font};
            menu.Items.Add("Edit name or icon…",null,delegate { CategoryDialog(selected,null,null,this); });
            menu.Items.Add("Delete category…",null,delegate {
                if(MessageBox.Show(this,"Delete “"+selected+"” and its saved designs? Desktop copies will stay in place.",
                    "Delete category",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                try { host.EditLibrary(selected,null,null,null); SelectPack(Widget.Packs[0]); }
                catch(Exception e) { Ui.Alert(e); }
            });
            menu.Closed+=delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(categoryMenu,new Point(0,categoryMenu.Height));
        }

        void SavedOptions(Widget item,Point anchor)
        {
            var menu=new ContextMenuStrip {Font=Font};
            menu.Items.Add("Edit or move design…",null,delegate { Configure(null,item.Copy(),item); });
            menu.Items.Add("Remove saved design",null,delegate {
                if(MessageBox.Show(this,"Remove this design from “"+item.Pack+"”? Desktop copies will stay in place.",
                    "Remove design",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                try { host.EditLibrary(null,null,item,null); Rebuild(); }
                catch(Exception e) { Ui.Alert(e); }
            });
            menu.Closed+=delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(grid,anchor);
        }
    }
}
