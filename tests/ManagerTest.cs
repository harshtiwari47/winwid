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
        [System.Runtime.InteropServices.DllImport("user32")]
        static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr w,IntPtr l);

        [System.Runtime.InteropServices.DllImport("user32")]
        static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, uint flags);

        // Opt-in benchmark. Include native child paints and force each scroll
        // position to finish before measuring the next one. No frame-rate cap.
        static void ScrollBenchmark(Manager manager)
        {
            var grid=manager.Controls.OfType<Panel>().Single(p=>p.AutoScroll);
            int limit=grid.VerticalScroll.Maximum-grid.ClientSize.Height+1;
            Check(limit>0 && manager.WindowState!=FormWindowState.Minimized,"scrollable window");
            Console.WriteLine("Viewport {0}, scroll extent {1}, child controls {2}",grid.ClientSize,limit,
                grid.Controls.Cast<Control>().Sum(c=>1+c.Controls.Count));
            for(int pass=0;pass<3;pass++) {
                var samples=new double[80];
                var watch=new Stopwatch();
                for(int i=1;i<=samples.Length;i++) {
                    int y=limit*(40-Math.Abs(i-40))/40;
                    watch.Restart();
                    grid.AutoScrollPosition=new Point(0,y);
                    if(!RedrawWindow(grid.Handle,IntPtr.Zero,IntPtr.Zero,0x180)) throw new Exception("Paint failed");
                    samples[i-1]=watch.Elapsed.TotalMilliseconds;
                }
                Array.Sort(samples);
                Console.WriteLine("Pass {0}: total {1:F1} ms, median {2:F2} ms, p95 {3:F2} ms, worst {4:F2} ms",
                    pass+1,samples.Sum(),samples[39],samples[75],samples[79]);
                Wait(140);
            }
        }

        static AccessibleObject CardButton(Manager manager,string name)
        {
            var grid=manager.Controls.OfType<GalleryPanel>().Single().AccessibilityObject;
            return Enumerable.Range(0,grid.GetChildCount()).Select(grid.GetChild).FirstOrDefault(a=>a.Name==name);
        }

        static void TestWidgetHeader(Manager manager)
        {
            var tabs=manager.Controls.OfType<ActionButton>().Where(b=>b.Tab).OrderBy(b=>b.Left).ToArray();
            Check(tabs.Length==2 && tabs[0].Text=="Gallery" && tabs[1].Text.StartsWith("On desktop"),
                "only gallery and desktop tabs");
            var original=manager.Size;
            foreach(int width in new[]{834,855,902,925,1010}) {
                manager.ClientSize=new Size(width,640);
                Check(tabs[1].Right<=Button(manager,"Import").Left,"widget header fits at "+width);
                if(width==834) { Wait(90); Shot(manager,"gallery-small"); }
            }
            manager.Size=original;
            tabs[1].PerformClick();
            Check(tabs[1].Selected && !tabs[0].Selected,"open desktop widgets");
            tabs[0].PerformClick();
            Check(tabs[0].Selected && !tabs[1].Selected,"return to widget gallery");
            Wait(90);
        }

        static void TestInteraction(WidgetHost host,string directory)
        {
            var counter=Widget.Gallery().Single(w=>w.Kind=="counter");
            host.Manager.Add(counter);
            var controls=host.Session(counter).Controls;
            Check(controls!=null && Desktop.IsWindowVisible(controls.Handle),"visible desktop controls");
            Action<int> click=i=>{
                var box=Faces.ActionBounds(counter.Bounds.Size,i);
                IntPtr point=(IntPtr)((box.Left+box.Width/2)|((box.Top+box.Height/2)<<16));
                SendMessage(controls.Handle,0x201,(IntPtr)1,point);
                SendMessage(controls.Handle,0x202,IntPtr.Zero,point);
            };
            click(2); click(2); click(0);
            Check(counter.Count==1 && controls.Hit(new Point(15,15))==-1,"counter buttons and click-through area");
            Wait(1250);
            Check(new WidgetStore(Path.Combine(directory,"widgets.json")).Load("").Last().Count==1,"saved counter");
            click(1);
            Check(counter.Count==0,"counter reset");
            host.Change(counter,null);
            var water=Widget.Gallery().First(w=>w.Kind=="water");
            host.Manager.Add(water);
            for(int i=0;i<10;i++) host.Interact(water,2);
            Check(water.Count==8,"bounded water tracker");
            host.Change(water,null);
            var watch=Widget.Gallery().First(w=>w.Kind=="stopwatch");
            host.Manager.Add(watch);
            controls=host.Session(watch).Controls;
            click(1); Wait(360); click(2); click(1);
            Check(!watch.Running && watch.Elapsed>=300 && watch.Lap>0,"desktop start, lap and pause");
            click(0);
            Check(watch.Elapsed==0 && watch.Lap==0,"desktop stopwatch reset");
            host.Change(watch,null);
            var pomodoro=Widget.Gallery().First(w=>w.Kind=="pomodoro");
            host.Manager.Add(pomodoro);
            controls=host.Session(pomodoro).Controls;
            click(1); click(2);
            Check(pomodoro.Running && pomodoro.Elapsed>=Widget.Focus,"desktop Pomodoro break");
            click(0);
            Check(!pomodoro.Running && pomodoro.Elapsed==0,"desktop Pomodoro reset");
            host.Change(pomodoro,null);
            var media=Widget.Gallery().First(w=>w.Kind=="media");
            bool playing=true;
            int queries=0,commands=0;
            using(var started=new ManualResetEvent(false))
            using(var release=new ManualResetEvent(false)) {
                Playback.Request=cmd=>{
                    if(cmd==0 && Interlocked.Increment(ref queries)==1){ started.Set(); release.WaitOne(3000); }
                    if(cmd!=0) {commands++; playing=cmd==2;}
                    return new[]{playing?"playing":"paused","Test","Test artist","010"};
                };
                Playback.Info=new[]{"playing","Test","Test artist","010"};
                host.Manager.Add(media);
                controls=host.Session(media).Controls;
                Check(controls!=null && started.WaitOne(1500),"media widget and background player query");
                Check(controls.Hit(new Point(67,155))==-1,"unsupported previous track hidden");
                click(1);
                release.Set();
                Wait(450);
                Check(commands==1 && Playback.Info[0]=="paused" && Playback.Command(1)==2,"pause click during a pending media poll");
                click(1);
                Wait(450);
                Check(commands==2 && Playback.Info[0]=="playing" && Playback.Command(1)==4,"resume click reflects player state");
                host.Change(media,null);
                Playback.Request=Engine.Media;
                Playback.Info=new[]{"idle","Nothing playing","Start music in a player","000"};
            }
            var note=Widget.Gallery()[2];
            host.Manager.Add(note);
            controls=host.Session(note).Controls;
            Check(controls.Hit(new Point(318,28))==0 && controls.Hit(new Point(70,62))==1,"sticky add and row targets");
            host.Manager.BeginInvoke(new Action(delegate {
                var dialog=Application.OpenForms.OfType<NoteItems>().Single();
                dialog.Controls.OfType<TextBox>().Single().Text="Review the list";
                Button(dialog,"Save item").PerformClick();
            }));
            host.Interact(note,0);
            note=host.Items.Last();
            Check(note.Lines.Last()=="Review the list","add sticky item");
            host.Manager.BeginInvoke(new Action(delegate {
                var dialog=Application.OpenForms.OfType<NoteItems>().Single();
                dialog.Controls.OfType<CheckBox>().Single().Checked=true;
                Button(dialog,"Save item").PerformClick();
            }));
            host.Interact(note,1);
            note=host.Items.Last();
            Check(note.Lines[0].StartsWith("✓ "),"mark sticky item complete");
            host.Manager.BeginInvoke(new Action(delegate {
                var dialog=Application.OpenForms.OfType<NoteItems>().Single();
                Button(dialog,"Delete").PerformClick();
            }));
            host.Interact(note,1);
            note=host.Items.Last();
            Check(note.Lines.Length==3 && note.Lines.Last()=="Review the list","delete sticky item");
            host.Change(note,null);
            var first=Path.GetFullPath("installer/Logo.png");
            var second=Path.GetFullPath("bin/settings.png");
            using(var set=new PhotoSet(new string[0])) {
                set.Show(host.Manager);
                set.Append(new[]{first});
                Check(!Button(set,"Use photos").Enabled,"single selection retained while adding more");
                set.Append(new[]{second,first});
                Button(set,"Move up").PerformClick();
                Check(set.Value.Split('\n').Length==3 && set.Value.StartsWith(WidgetStore.ReadPhoto(second)),"append batch and reorder photos");
                Shot(set,"photo-set");
                Button(set,"Remove").PerformClick();
                Check(Button(set,"Use photos").Enabled && set.Value.Split('\n').Length==2,"remove one photo");
                set.Close();
            }
            foreach(var sample in Widget.Gallery().Where(w=>w.Kind=="gallery")) using(var gallery=new Studio(sample,false)) {
                gallery.LoadGallery(new[]{first});
                gallery.LoadGallery(new[]{second});
                gallery.Result.Validate();
                Check(gallery.Result.Slides.Length==2,"successive selection on "+sample.Name);
            }
            using(var focus=new Studio(Widget.Gallery().First(w=>w.Kind=="pomodoro" && w.Variant==3),false)){
                focus.Show(host.Manager);
                focus.Controls.OfType<NumericUpDown>().Single(n=>n.AccessibleName=="Focus").Value=42;
                Check(focus.Result.FocusMinutes==42 && focus.Result.LongMinutes==15,"custom focus duration");
                Shot(focus,"focus-settings");
                focus.Close();
            }
            using(var studio=new Studio(Widget.Gallery().First(w=>w.Kind=="gallery"),false)){
                studio.Show(host.Manager);
                studio.LoadGallery(new[]{Path.GetFullPath("bin/gallery.png"),Path.GetFullPath("bin/settings.png")});
                studio.Controls.OfType<NumericUpDown>().Single(n=>n.AccessibleName=="Slide interval in seconds").Value=12;
                Check(studio.Result.Interval==12 && studio.Result.Slides.Length==2,"multiple photos and custom interval");
                Shot(studio,"gallery-editor");
                studio.Close();
            }
            host.Manager.ShowPage(false);
        }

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
            CardButton(host.Manager,"Position "+host.Items[0].Name).DoDefaultAction();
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
                load>=0 && load<=100 && CardButton(manager,"Add CPU usage")!=null,"live CPU sample in System");
            Shot(manager,"system");
            Button(manager,"Minimalistic").PerformClick();
            Check(CardButton(manager,"Add Quiet hours")!=null && CardButton(manager,"Add CPU usage")==null,"category filter");
            Shot(manager,"minimal");
            manager.BeginInvoke(new Action(delegate {
                var dialog=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="WinWid");
                dialog.Controls.OfType<ComboBox>().Single().Text="Focus";
                Button(dialog,"Heart icon").PerformClick();
                Shot(dialog,"category-edit");
                Button(dialog,"Create").PerformClick();
            }));
            Button(manager,"＋  New category").PerformClick();
            Check(host.Catalog.Categories.Single()=="Focus","create personal category");
            Check(host.Catalog.CategoryIcons.Single()==1 && Button(manager,"Focus").Glyph=="heart","personal label and custom icon");
            manager.BeginInvoke(new Action(delegate {
                var studio=Application.OpenForms.OfType<Studio>().Single();
                var fields=studio.Controls.OfType<NumericUpDown>();
                var choices=studio.Controls.OfType<ComboBox>();
                studio.Controls.OfType<TextBox>().Single(c=>c.AccessibleName=="Widget name").Text="Study time";
                studio.Controls.OfType<TextBox>().Single(c=>c.AccessibleName=="Content").Text="Focus   /   {time}";
                choices.Single(c=>c.AccessibleName=="Background finish").SelectedIndex=1;
                choices.Single(c=>c.AccessibleName=="Font style").SelectedIndex=2;
                Check(fields.Single(c=>c.AccessibleName=="Corner radius (px)").Enabled,"radius editable in automatic mode");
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
            Check(saved.Pack=="Focus" && saved.Radius==32 && saved.Effect==1 && saved.Style==2 &&
                saved.Border==3 && saved.Scale==90 && host.Items.Count==1,"save reusable styled design");
            var savedGrid=manager.Controls.OfType<GalleryPanel>().Single();
            var addButton=CardButton(manager,"Add Study time");
            var bounds=savedGrid.RectangleToClient(addButton.Bounds);
            var center=new IntPtr(((bounds.Y+bounds.Height/2)<<16)|(bounds.X+bounds.Width/2));
            SendMessage(savedGrid.Handle,0x201,(IntPtr)1,center);
            SendMessage(savedGrid.Handle,0x202,IntPtr.Zero,center);
            Check(host.Items.Count==2 && host.Items.Last().Id!=saved.Id && host.Items.Last().Border==3,"independent desktop copy");
            host.Change(host.Items.Last(),null);
            host.EditLibrary("Focus","Study",null,null);
            Check(host.Catalog.Library.Single().Pack=="Study","rename personal category");
            manager.ShowPage(false);
            Button(manager,"All widgets").PerformClick();
            var old=manager.ClientSize;
            manager.ClientSize=new Size(850,625);
            for(int i=1;i<128;i++) {
                host.Catalog.Categories.Add("Collection "+i);
                host.Catalog.CategoryIcons.Add(i%10);
            }
            manager.Rebuild();
            Check(Button(manager,"More categories")!=null,"compact overflow for 128 labels");
            manager.BeginInvoke(new Action(delegate {
                var dialog=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="WinWid");
                var filter=dialog.Controls.OfType<TextBox>().Single();
                filter.Text="Collection 12";
                Shot(dialog,"more");
                filter.Text="Collection 127";
                Button(dialog,"Collection 127").PerformClick();
            }));
            Button(manager,"More categories").PerformClick();
            var current=Button(manager,"Collection 127");
            Check(current!=null && current.Selected && current.Parent.ClientRectangle.Contains(current.Bounds),
                "searched category stays visible at narrow width");
            Shot(manager,"overflow");
            Button(manager,"All widgets").PerformClick();
            host.Catalog.Categories.RemoveRange(1,127);
            host.Catalog.CategoryIcons.RemoveRange(1,127);
            manager.ClientSize=old;
            manager.Rebuild();
            Shot(manager,"collections");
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
                    if(Environment.GetCommandLineArgs().Contains("--scroll")) {
                        ScrollBenchmark(host.Manager);
                        return 0;
                    }
                    Shot(host.Manager,"gallery");
                    TestWidgetHeader(host.Manager);
                    host.Manager.BeginInvoke(new Action(delegate {
                        var settings=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="WinWid settings");
                        Shot(settings,"settings");
                        Button(settings,"Done").PerformClick();
                    }));
                    Button(host.Manager,"Settings").PerformClick();
                    using(var clock=new Studio(Widget.Gallery()[0],false,host.Items,s=>false))
                    {
                        clock.Show(host.Manager);
                        Wait(100);
                        Shot(clock,"clock-editor");
                        var radius=clock.Controls.OfType<NumericUpDown>().Single(n=>n.AccessibleName=="Corner radius (px)");
                        Check(!Button(clock,"Auto radius").Bounds.IntersectsWith(clock.Controls.OfType<Label>()
                            .Single(c=>c.Text=="Corner radius (px)").Bounds),"radius and Auto do not overlap");
                        clock.Controls.OfType<ComboBox>().Single(n=>n.AccessibleName=="Background finish").SelectedIndex=2;
                        Check(clock.Result.Effect==2,"live glass style");
                        radius.Value=0;
                        Check(clock.Result.Radius==0 && radius.Enabled,"directly enter square corners");
                        Button(clock,"Auto radius").PerformClick();
                        Check(!clock.Result.Radius.HasValue && radius.Enabled && radius.Value==24,"restore auto without disabling input");
                        clock.Close();
                    }
                    var grid=host.Manager.Controls.OfType<GalleryPanel>().Single();
                    Check(grid.Controls.Count==0,"gallery renders without per-card child windows");
                    var add=CardButton(host.Manager,"Add Counter");
                    var p=add.Bounds;
                    Check(p.Width>=32 && grid.AccessibilityObject.HitTest(p.Left+12,p.Top+12).Name==add.Name,
                        "add action matches its painted target");
                    grid.Refresh();
                    int paints=grid.RenderCount;
                    for(int i=0;i<20;i++) grid.Refresh();
                    Check(grid.RenderCount==paints,"twenty repaints reuse cached cards");
                    grid.AutoScrollPosition = new Point(0,grid.VerticalScroll.Maximum);
                    Wait(150);
                    Check(grid.AutoScrollPosition.Y<0 && add.State==AccessibleStates.Offscreen,"fast scroll reaches the last row");
                    Shot(host.Manager,"gallery-more");
                    grid.AutoScrollPosition = Point.Empty;
                    TestCategories(host);
                    TestInteraction(host,directory);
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
                    Check(restored.Catalog.Library.Single().Radius==32 && restored.Catalog.Categories.Single()=="Study" &&
                        restored.Catalog.CategoryIcons.Single()==1,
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
                if(Directory.Exists(directory)) File.Delete(Path.Combine(directory,"widgets.json"));
                if(Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
            }
        }
    }
}
