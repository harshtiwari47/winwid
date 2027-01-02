using System;
using System.Drawing;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed partial class Manager
    {
        void OpenSettings()
        {
            using(var page=new Form {Text="WinWid settings",BackColor=Color.White,Font=Ui.Font(14),
                ClientSize=new Size(590,535),StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false})
            {
                page.Paint+=(s,e)=>{
                    Icons.Draw(e.Graphics,"settings",25,22,30,Ui.Accent);
                    Icons.Draw(e.Graphics,"folder",26,91,24,Ui.Accent);
                    Icons.Draw(e.Graphics,"minimal",26,258,24,Ui.Accent);
                    Icons.Draw(e.Graphics,"gallery",26,406,24,Ui.Accent);
                    using(var p=new Pen(Ui.Border)) foreach(var y in new[]{71,240,389}) e.Graphics.DrawLine(p,26,y,562,y);
                };
                Ui.Label(page,"Settings",65,12,345,48,24,true);
                page.CancelButton=Ui.Button(page,"Done",468,18,93,37,delegate{ page.Close(); });
                Ui.Label(page,"Your workspace",60,84,400,36,18,true);
                Ui.Label(page,"On desktop   "+host.Items.Count+"       Categories   "+host.Catalog.Categories.Count+
                    "       Saved designs   "+host.Catalog.Library.Count,26,119,540,24,14);
                Ui.Label(page,"Backups include notes and photos. File pins stay on this PC.",26,144,540,25,14).ForeColor=Ui.Muted;
                var export=Ui.Button(page,"Export workspace",28,182,205,40,delegate {
                    using(var file=new SaveFileDialog {Filter="WinWid backup|*.winwid-backup",
                        FileName="WinWid-"+DateTime.Now.ToString("yyyy-MM-dd")+".winwid-backup",RestoreDirectory=true}) {
                        if(file.ShowDialog(page)!=DialogResult.OK) return;
                        try { WidgetStore.ExportWorkspace(file.FileName,host.Catalog); }
                        catch(Exception e){ Ui.Alert(e); return; }
                        MessageBox.Show(page,"Your workspace backup is ready.","WinWid");
                    }
                });
                export.Glyph="save";
                export.Filled=true;
                Ui.Button(page,"Restore backup…",244,182,188,40,delegate {
                    using(var file=new OpenFileDialog { Filter="WinWid backup|*.winwid-backup",RestoreDirectory=true }) {
                        if(file.ShowDialog(page)!=DialogResult.OK) return;
                        try {
                            var state=WidgetStore.ReadBackup(file.FileName);
                            if(MessageBox.Show(page,"Replace this workspace with "+state.Items.Count+" desktop widgets and "+
                                state.Library.Count+" saved designs? File holders will start empty. Your previous layout will be saved under Data\\Backups.",
                                "Restore workspace",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                                MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                            host.RestoreWorkspace(state);
                            ShowPage(true);
                            page.Close();
                        } catch(Exception e){ Ui.Alert(e); }
                    }
                }).Glyph="import";
                Ui.Label(page,"Privacy",60,252,430,36,18,true);
                Ui.Label(page,"WinWid stores your layout and photos in %LOCALAPPDATA%\\WinWid\\Data. "+
                    "It sends no analytics. Windows supplies system readings and media details. "+
                    "Backups exclude pinned paths, track details and cover art.",26,288,535,90,14).ForeColor=Ui.Muted;
                Ui.Label(page,"About WinWid",60,400,420,36,18,true);
                Ui.Label(page,"Version "+Application.ProductVersion+"    ·    Windows x64    ·    MIT license",26,439,536,27,14,true);
                Ui.Label(page,"By Harsh Tiwari and WinWid contributors. Third-party notices are included in the installation folder.",26,468,528,48,14).ForeColor=Ui.Muted;
                page.ShowDialog(this);
            }
        }
    }
}
