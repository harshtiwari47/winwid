using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace WinWid
{
    internal static class ManagerTest
    {
        static void Wait(int ms)
        {
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(20); }
        }
        static void Shot(Form form, string name)
        {
            using (var bitmap = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                bitmap.Save(Path.Combine("bin", name + ".png"), ImageFormat.Png);
            }
        }
        static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            Console.WriteLine("PASS " + label);
        }

        static ActionButton Button(Control parent, string name)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is ActionButton && (child.Text == name || child.AccessibleName == name))
                    return (ActionButton)child;
                var nested = Button(child,name);
                if (nested != null) return nested;
            }
            return null;
        }

        [System.Runtime.InteropServices.DllImport("user32")]
        static extern bool GetWindowRect(IntPtr hwnd, out Rectangle edges);

        static void TestPosition(WidgetHost host, Rectangle expected)
        {
            host.Manager.BeginInvoke(new Action(delegate {
                var dialog = Application.OpenForms.OfType<PositionDialog>().Single();
                Button(dialog,"Center").PerformClick();
                Check(dialog.Result == Placement.Preset(Screen.PrimaryScreen.WorkingArea,new Size(360,180),4),"center button");
                Shot(dialog,"position");
                var fields = dialog.Controls.OfType<NumericUpDown>().ToArray();
                fields.Single(f => f.AccessibleName == "X from left").Value = 121;
                fields.Single(f => f.AccessibleName == "Y from top").Value = 87;
                Button(dialog,"Save position").PerformClick();
            }));
            Button(host.Manager,"Position").PerformClick();
            Wait(160);
            var item = host.Items[0];
            Rectangle edges;
            Check(item.Bounds == expected && GetWindowRect(host.Session(item).Surface.Handle, out edges) &&
                edges.Location == expected.Location, "saved X/Y applied to native window");
        }

        static void TestCategories(WidgetHost host)
        {
            var manager=host.Manager;
            Button(manager,"System").PerformClick();
            Wait(1350);
            int load;
            Check(int.TryParse(Engine.Expand("{cpu}",DateTime.Now).TrimEnd('%'),out load) &&
                load>=0 && load<=100 && Button(manager,"Add CPU usage")!=null,"live CPU sample in System");
            Shot(manager,"system");
            Button(manager,"Minimalistic").PerformClick();
            Check(Button(manager,"Add Quiet hours")!=null && Button(manager,"Add CPU usage")==null,"category filter");
            Shot(manager,"minimal");
            manager.BeginInvoke(new Action(delegate {
                var dialog=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="WinWid");
                dialog.Controls.OfType<ComboBox>().Single().Text="Focus";
                Button(dialog,"Create").PerformClick();
            }));
            Button(manager,"＋  New category").PerformClick();
            Check(host.Catalog.Categories.Single()=="Focus","create personal category");
            manager.BeginInvoke(new Action(delegate {
                var studio=Application.OpenForms.OfType<Studio>().Single();
                var fields=studio.Controls.OfType<NumericUpDown>();
                var choices=studio.Controls.OfType<ComboBox>();
                studio.Controls.OfType<TextBox>().Single(c=>c.AccessibleName=="Widget name").Text="Study time";
                studio.Controls.OfType<TextBox>().Single(c=>c.AccessibleName=="Content").Text="Focus   /   {time}";
                choices.Single(c=>c.AccessibleName=="Font family").SelectedIndex=4;
                choices.Single(c=>c.AccessibleName=="Font style").SelectedIndex=2;
                studio.Controls.OfType<CheckBox>().Single().Checked=false;
                fields.Single(c=>c.AccessibleName=="Corner radius (px)").Value=32;
                fields.Single(c=>c.AccessibleName=="Border (px)").Value=3;
                fields.Single(c=>c.AccessibleName=="Text size (%)").Value=90;
                Shot(studio,"customize");
                studio.BeginInvoke(new Action(delegate {
                    var dialog=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="WinWid");
                    Button(dialog,"Save").PerformClick();
                }));
                Button(studio,"Save to category…").PerformClick();
            }));
            Button(manager,"Create widget").PerformClick();
            var saved=host.Catalog.Library.Single();
            Check(saved.Pack=="Focus" && saved.Radius==32 && saved.Family==4 && saved.Style==2 &&
                saved.Border==3 && saved.Scale==90 && host.Items.Count==1,"save reusable styled design");
            Button(manager,"Add Study time").PerformClick();
            Check(host.Items.Count==2 && host.Items.Last().Id!=saved.Id && host.Items.Last().Border==3,"independent desktop copy");
            host.Change(host.Items.Last(),null);
            host.EditLibrary("Focus","Study",null,null);
            Check(host.Catalog.Library.Single().Pack=="Study","rename personal category");
            manager.ShowPage(false);
            Button(manager,"All widgets").PerformClick();
        }
        [STAThread]
        static int Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            int result = 1;
            var start = new System.Windows.Forms.Timer { Interval = 1 };
            start.Tick += delegate { start.Stop(); result = Test(); Application.ExitThread(); };
            start.Start();
            Application.Run();
            start.Dispose();
            return result;
        }
        static int Test()
        {
            var expected = Placement.At(Screen.PrimaryScreen.WorkingArea,new Size(360,180),121,87);
            var directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-"+Guid.NewGuid().ToString("N"));
            try
            {
                using (var host = new WidgetHost(directory))
                {
                    host.OpenManager();
                    Wait(200);
                    Shot(host.Manager,"gallery");
                    var grid=host.Manager.Controls.OfType<Panel>().Single(p=>p.AutoScroll);
                    grid.AutoScrollPosition = new Point(0,grid.VerticalScroll.Maximum);
                    Wait(120);
                    Shot(host.Manager,"gallery-more");
                    grid.AutoScrollPosition = Point.Empty;
                    TestCategories(host);
                    host.Manager.Add(Widget.Gallery()[1]);
                    host.Manager.Add(Widget.Gallery()[2]);
                    var custom = new Widget("text","First","Today is {weekday}",3);
                    host.Manager.Add(custom);
                    host.Manager.Add(new Widget("html","Local time",Studio.Example));
                    Wait(2900);
                    var shell = Desktop.Discover(false);
                    Check(host.Items.Count == 5 && host.Items.All(w => host.Session(w).Surface != null &&
                        shell.Contains(host.Session(w).Surface.Handle)), "5 simultaneous desktop surfaces");
                    Check(host.Items.Last().Template.lines.Length==2,"validated markup");
                    Shot(host.Manager,"desktop");
                    TestPosition(host, expected);
                    var replacement = custom.Copy();
                    replacement.Content = "Hello";
                    host.Change(custom,replacement);
                    Check(host.Items[3].Content == "Hello","edit widget");
                    var imported = WidgetStore.Import(Path.Combine("examples", "Daylight.html"));
                    host.Manager.Add(imported);
                    Check(host.Session(imported).Surface != null,"template added");
                    host.Change(imported,null);
                    using (var photo = new Studio(Widget.Gallery()[6],false))
                    {
                        photo.Show(host.Manager);
                        photo.LoadPhoto(Path.GetFullPath("installer/Logo.png"));
                        photo.Controls.OfType<NumericUpDown>().Single(n=>n.AccessibleName=="Height (px)").Value=320;
                        Wait(180);
                        Shot(photo,"photo");
                        host.Manager.Add(photo.Result);
                        var placed = host.Session(photo.Result);
                        Rectangle r;
                        Check(placed.Surface != null && GetWindowRect(placed.Surface.Handle,out r) &&
                            r.Height-r.Top==320 && r.Width-r.Left==360,"independent photo height on desktop");
                        host.Change(photo.Result,null);
                        photo.Close();
                    }
                    host.Change(replacement,null);
                    Check(host.Items.Count == 4,"remove widget");
                    using (var studio = new Studio(null,false))
                    {
                        studio.Show(host.Manager);
                        Wait(100);
                        Shot(studio,"studio");
                        studio.BeginInvoke(new Action(delegate {
                            var dialog = Application.OpenForms.OfType<PositionDialog>().Single();
                            Button(dialog,"Bottom left").PerformClick();
                            Button(dialog,"Use position").PerformClick();
                        }));
                        Button(studio,"Position…").PerformClick();
                        Check(studio.Positioned && studio.Result.Bounds == Placement.Preset(Screen.PrimaryScreen.WorkingArea,new Size(360,180),6),
                            "choose location when creating a widget");
                        var kind = studio.Controls.OfType<ComboBox>().First(c=>c.AccessibleName=="Widget type");
                        kind.SelectedIndex=2;
                        Wait(160);
                        Shot(studio,"html");
                        Check(studio.Result.Template.lines.Length==2,"studio native preview");
                        studio.Close();
                    }
                    host.Manager.Close();
                    Check(!host.Manager.Visible,"close manager to tray");
                    host.OpenManager();
                    Check(host.Manager.Visible,"reopen manager");
                    Wait(150);
                }
                using (var restored = new WidgetHost(directory))
                {
                    Check(restored.Catalog.Library.Single().Radius==32 && restored.Catalog.Categories.Single()=="Study",
                        "saved designs and categories survive restart");
                    restored.EditLibrary("Study",null,null,null);
                    Check(restored.Catalog.Library.Count==0 && restored.Items.Count==4,"remove category independently");
                    Check(restored.Items.Count == 4 && restored.Items.Last().Content == Studio.Example, "saved widget collection reload");
                    Check(restored.Items[0].Bounds == expected,"position restored after restart");
                    Wait(1400);
                    Check(restored.Session(restored.Items.Last()).Surface != null, "template reloaded");
                    foreach (var item in restored.Items.ToArray()) restored.Change(item,null);
                    Check(restored.Items.Count == 0,"remove last widget");
                }
                using (var empty = new WidgetHost(directory))
                    Check(empty.Items.Count == 0,"empty desktop survives restart");
                return 0;
            }
            catch (Exception e) { Console.WriteLine(e); return 1; }
            finally {
                File.Delete(Path.Combine(directory,"widgets.json"));
                if(Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
            }
        }
    }
}
