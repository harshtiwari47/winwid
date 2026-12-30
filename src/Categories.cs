using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed partial class Manager
    {
        readonly Panel rail=new Panel {BackColor=Color.White};
        readonly Panel personal=new Panel {AutoScroll=true,BackColor=Color.White};
        string selected="All widgets";

        void SelectPack(string name)
        {
            selected=name;
            ShowPage(false);
        }

        void Sidebar()
        {
            rail.SuspendLayout();
            rail.Controls.Remove(personal);
            while(rail.Controls.Count>0) rail.Controls[0].Dispose();
            int scroll=-personal.AutoScrollPosition.Y;
            personal.AutoScrollPosition=Point.Empty;
            while(personal.Controls.Count>0) personal.Controls[0].Dispose();
            Ui.Label(rail,"COLLECTIONS",21,17,160,26,12,true).ForeColor=Ui.Muted;
            int y=51;
            foreach(string pack in Widget.Packs) {
                CategoryRow(rail,pack,y,pack==Widget.Packs[0] ? gallery.Length+host.Catalog.Library.Count :
                    gallery.Count(w=>w.Label==pack));
                y+=45;
            }
            Ui.Label(rail,"MY CATEGORIES",21,y+15,168,24,12,true).ForeColor=Ui.Muted;
            Ui.Button(rail,"＋  New category",15,y+48,178,36,delegate { CategoryDialog(null,null,null,this); });
            personal.Bounds=new Rectangle(0,y+93,rail.Width,Math.Max(42,rail.Height-y-102));
            rail.Controls.Add(personal);
            y=0;
            foreach(string pack in host.Catalog.Categories) {
                CategoryRow(personal,pack,y,host.Catalog.Library.Count(w=>w.Pack==pack));
                y+=45;
            }
            if(y==0) Ui.Label(personal,"Save designs here to\nreuse them later.",20,2,172,56,13).ForeColor=Ui.Muted;
            personal.AutoScrollPosition=new Point(0,scroll);
            rail.ResumeLayout();
        }

        void CategoryRow(Panel owner,string pack,int y,int count)
        {
            var b=Ui.Button(owner,pack,12,y,180,40,delegate { SelectPack(pack); });
            b.AccessibleName=pack;
            b.Selected=selected==pack;
            b.Badge=count.ToString();
            b.Font=Ui.Font(14,b.Selected);
        }

        bool CategoryDialog(string oldName,Widget original,Widget design,Form owner)
        {
            bool saving=design!=null, renaming=oldName!=null;
            using(var dialog=new Form {Text="WinWid",BackColor=Ui.Canvas,Font=Ui.Font(15),
                ClientSize=new Size(412,210),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false})
            {
                Ui.Label(dialog,saving?"Save to category":renaming?"Rename category":"New category",21,10,362,45,23,true);
                Ui.Label(dialog,saving?"Choose a category or type a new name.":"Category name",23,58,370,24,14).ForeColor=Ui.Muted;
                var field=new ComboBox {Bounds=new Rectangle(26,88,360,31),MaxLength=28,AccessibleName="Category name"};
                if(saving) field.Items.AddRange(host.Catalog.Categories.ToArray());
                field.Text=oldName??(saving?(original!=null?original.Pack:host.Catalog.Categories.Contains(selected)?selected:"My widgets"):"");
                dialog.Controls.Add(field);
                dialog.CancelButton=Ui.Button(dialog,"Cancel",149,145,100,40,delegate{ dialog.DialogResult=DialogResult.Cancel; });
                var ok=Ui.Button(dialog,saving||renaming?"Save":"Create",259,145,127,40,delegate{
                    string name=field.Text.Trim();
                    if(!saving && !renaming && host.Catalog.Categories.Contains(name)) {
                        Ui.Alert(new Exception("A category with this name already exists.")); return;
                    }
                    try {
                        host.EditLibrary(oldName,name,original,design);
                        selected=name;
                        dialog.DialogResult=DialogResult.OK;
                    } catch(Exception e) { Ui.Alert(e); }
                });
                ok.Filled=true;
                dialog.AcceptButton=ok;
                if(dialog.ShowDialog(owner)!=DialogResult.OK) return false;
                if(!saving) SelectPack(selected);
                return true;
            }
        }

        void CategoryOptions()
        {
            var menu=new ContextMenuStrip {Font=Font};
            menu.Items.Add("Rename category…",null,delegate { CategoryDialog(selected,null,null,this); });
            menu.Items.Add("Delete category…",null,delegate {
                if(MessageBox.Show(this,"Delete “"+selected+"” and its saved designs? Desktop copies will stay in place.",
                    "Delete category",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                try { host.EditLibrary(selected,null,null,null); SelectPack(Widget.Packs[0]); }
                catch(Exception e) { Ui.Alert(e); }
            });
            menu.Closed+=delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(categoryMenu,new Point(0,categoryMenu.Height));
        }

        void SavedOptions(Widget item,Control target)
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
            menu.Show(target,new Point(0,target.Height));
        }
    }
}
