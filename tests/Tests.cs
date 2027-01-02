using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace WinWid
{
    internal static class Tests
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            Console.WriteLine("PASS " + name);
        }

        static void DesktopVisibility()
        {
            var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pins-"+Guid.NewGuid().ToString("N"));
            var desktop=Path.Combine(dir,"desktop");
            var folder=Path.Combine(desktop,"Projects");
            Directory.CreateDirectory(folder);
            var existing=Path.Combine(desktop,"private.txt");
            var file=Path.Combine(desktop,"notes.txt");
            var nested=Path.Combine(folder,"item.txt");
            foreach(string name in new[]{file,nested,existing}) File.WriteAllText(name,"content");
            File.SetAttributes(existing,File.GetAttributes(existing)|FileAttributes.Hidden);
            Func<string,bool> hidden=path=>(File.GetAttributes(path)&FileAttributes.Hidden)!=0;
            var first=new Widget("folder","Projects",string.Join("\n",new[]{folder,file,existing,nested}));
            var second=new Widget("folder","More",folder);
            try {
                using(var pins=new DesktopPins(desktop,dir)) {
                    Check(pins.Sync(new[]{first,second}) && hidden(folder) && hidden(file) && !hidden(nested),
                        "only direct desktop pins hidden");
                    var concurrent=new DesktopPins(desktop,dir);
                    var a=System.Threading.Tasks.Task.Run(()=>pins.Sync(new[]{first,second}));
                    var b=System.Threading.Tasks.Task.Run(()=>concurrent.Sync(new[]{first,second}));
                    Check(a.Result && b.Result && hidden(file),"simultaneous journal readers preserve ownership");
                    pins.Transfer(file,delegate {Check(!hidden(file),"drag source visible for copying");},()=>new[]{first,second});
                    Check(hidden(file),"cancelled drag restores hidden state");
                    Check(pins.Sync(new[]{second}) && hidden(folder) && !hidden(file) && hidden(existing),
                        "restore last pin only and leave originally hidden items alone");
                    using(var recovered=new DesktopPins(desktop,dir)) recovered.Sync(new Widget[0]);
                    Check(!hidden(folder),"restart ledger restores unpinned desktop items");
                    pins.Sync(new[]{second});
                    pins.Sync(new[]{first});
                    File.Move(file,file+".saved");
                    File.WriteAllText(file,"replacement");
                    File.SetAttributes(file,FileAttributes.Hidden);
                    pins.Sync(new Widget[0]);
                    Check(hidden(file),"replacement identity keeps its own attributes");
                    File.Delete(file);
                    File.Move(file+".saved",file);
                }
                Check(!hidden(folder) && File.ReadAllText(file)=="content","exit restores icons with paths intact");
            } finally {
                foreach(string name in new[]{file,existing,nested,Path.Combine(dir,"desktop-pins.txt")}) File.Delete(name);
                Directory.Delete(folder);Directory.Delete(desktop);Directory.Delete(dir);
            }
        }

        static void LocalSecurity()
        {
            string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"safe-"+Guid.NewGuid().ToString("N"));
            string path=Path.Combine(dir,"data.txt");
            LocalFiles.Protect(dir);
            try {
                Check(Directory.GetAccessControl(dir).AreAccessRulesProtected,"private data directory");
                LocalFiles.Write(path,s=>s.WriteByte(7));
                LocalFiles.Write(path,s=>s.WriteByte(7));
                Check(File.GetAccessControl(path).GetAccessRules(true,true,typeof(System.Security.Principal.SecurityIdentifier)).Count==3,
                    "workspace inherits private permissions");
                try {LocalFiles.Write(path,s=>{s.WriteByte(9);throw new IOException("interrupted");});} catch(IOException) {}
                bool blocked=false;
                using(var reading=LocalFiles.Read(path)) {
                    try {LocalFiles.Write(path,s=>s.WriteByte(10));} catch(IOException) {blocked=true;}
                }
                Check(blocked,"locked destination prevents replacement");
                Check(File.ReadAllBytes(path).Single()==7 && Directory.GetFiles(dir).Length==1,"failed atomic write preserves data and cleans temp");
                bool rejected=false;
                try {WidgetStore.ReadBytes(path,0);} catch(InvalidDataException) {rejected=true;}
                Check(rejected,"bounded input stream");
                rejected=false;
                using(var bad=new MemoryStream(new byte[]{42})) {
                    try {Engine.Verify(bad);} catch(InvalidDataException) {rejected=true;}
                }
                Check(rejected,"reject mismatched engine digest");
                var updates=new Updates(dir,false);
                updates.Automatic=false;
                Check(!new Updates(dir,false).Automatic,"remember opt-out across launches");
                updates.Automatic=true;
                Check(new Updates(dir,false).Automatic,"restore automatic checks");
                File.Delete(Path.Combine(dir,"updates.txt"));
                string link=Environment.GetEnvironmentVariable("WINWID_TEST_JUNCTION");
                if(!string.IsNullOrEmpty(link)) {
                    rejected=false;
                    try {using(var local=new LocalFiles(Path.Combine(link,"test.png"))) {}} catch(IOException){rejected=true;}
                    Check(rejected && !FilePins.Available(link),"reject junction and child paths");
                }
            } finally {File.Delete(path);Directory.Delete(dir);}
        }

        static Version Release(string tag,bool preview)
        {
            var json="{\"tag_name\":\""+tag+"\",\"draft\":false,\"prerelease\":"+(preview?"true":"false")+"}";
            using(var data=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json))) return Updates.Parse(data);
        }
        static void Main(string[] args)
        {
            if(args.Contains("--check-github")) {Console.WriteLine("Latest stable release "+Updates.Fetch());return;}
            Check(Release("v0.24.0",false)>new Version("0.9.2"),"numeric update comparison");
            foreach(var tag in new[]{"v1.2.3","v1.2.3-beta","v1.2.3/other","https://invalid.example","v1.2.3.4"}) {
                bool rejected=false;
                try {Release(tag,tag=="v1.2.3");} catch(InvalidDataException) {rejected=true;}
                Check(rejected,"reject untrusted or preview tag "+tag);
            }
            CheckLayout();
            LocalSecurity();
            RunTests();
        }

        static void CheckLayout()
        {
            var rows=new Widget("note","Tasks","one\n \r\ntwo",1);
            Check(rows.Lines.SequenceEqual(new[]{"one","two"}) && ReferenceEquals(rows.Lines,rows.Lines),"reuse note rows");
            var previous=rows.Copy();
            rows.Content="three\none\ntwo";
            Check(rows.Lines.First()=="three" && previous.Lines.Length==2,"invalidate note rows after edit");
            var area=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            var size=new Size(360,180);
            var initial=Widget.OpenSpot(new Widget[0],size);
            Check(initial==Placement.Fit(new Rectangle(area.Right-size.Width-44,area.Top+44,size.Width,size.Height),area),"first placement");
            var occupied=new Widget("clock","First"){Bounds=initial};
            var nextSpot=Widget.OpenSpot(new[]{occupied},size);
            Check(!Rectangle.Inflate(initial,12,12).IntersectsWith(nextSpot),"placement respects existing padding");
        }

        static void RunTests()
        {
            DesktopVisibility();
            var start = new Rectangle(-1040, 120, 360, 180);
            Check(Placement.Drag(start, Grip.Move, 100, -30) == new Rectangle(-940, 90, 360, 180), "move");
            Check(Placement.Drag(start, Grip.TopLeft, -20, 0) == new Rectangle(-1060, 120, 380, 180), "top left");
            Check(Placement.Drag(start, Grip.TopRight, 20, 0) == new Rectangle(-1040, 120, 380, 180), "top right");
            Check(Placement.Drag(start, Grip.BottomLeft, 0, 20) == new Rectangle(-1040, 120, 360, 200), "bottom left");
            Check(Placement.Drag(start, Grip.BottomRight, 5000, 0).Width == 960 &&
                Placement.Drag(start, Grip.BottomRight, -5000, 0).Width == 240, "resize limits");
            Check(Placement.Drag(start,Grip.Right,20,90)==new Rectangle(-1040,120,380,180) &&
                Placement.Drag(start,Grip.Left,-30,90)==new Rectangle(-1070,120,390,180),"resize width only");
            Check(Placement.Drag(start,Grip.Bottom,100,20)==new Rectangle(-1040,120,360,200) &&
                Placement.Drag(start,Grip.Top,100,-20)==new Rectangle(-1040,100,360,200),"resize height only");
            Check(Placement.Fit(start, new Rectangle(-1920, 0, 1920, 1080)) == start, "negative monitor origin");
            Check(Placement.Fit(start, new Rectangle(0, 0, 1920, 1080)).Left == 0, "disconnected display");
            Rectangle screen = new Rectangle(-1900,-100,1800,1000);
            Check(Placement.Preset(screen,new Size(360,180),0).Location == screen.Location &&
                Placement.Preset(screen,new Size(360,180),4).Location == new Point(-1180,310) &&
                Placement.Preset(screen,new Size(360,180),8).Location == new Point(-460,720), "presets on left display");
            Check(Placement.At(screen,new Size(360,180),12,34).Location == new Point(-1888,-66), "monitor-relative offsets");
            for (int i = 0; i < 9; i++)
                Check(screen.Contains(Placement.Preset(screen,new Size(960,480),i)), "preset " + i + " stays in work area");
            Check(Placement.At(screen,new Size(360,180),-99,99999).Location == new Point(-1900,720), "clamp X/Y");
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid() + ".test");
            try
            {
                var store = new LayoutStore(path);
                store.Save(start);
                Check(new LayoutStore(path).Read(Rectangle.Empty) == start, "fresh store restore");
                store.Save(Rectangle.Empty);
                Check(store.Read(start) == start, "invalid dimensions");
                File.WriteAllText(path, "invalid");
                Check(store.Read(start) == start, "corrupt record");
                store.Save(start);
                Check(store.Read(Rectangle.Empty) == start, "atomic overwrite");
                var data = new WidgetStore(path + ".json");
                var items = data.Load(path);
                Check(items.Count == 1 && items[0].Bounds == start, "clock migration");
                var widget = new Widget("html", "World clock", Studio.Example);
                items.Add(widget);
                data.Save(items);
                Check(data.Load(path)[1].Content == Studio.Example, "save custom HTML");
                WidgetStore.Export(path + ".still", widget);
                var copy = WidgetStore.Import(path + ".still");
                Check(copy.Content == widget.Content && copy.Id != widget.Id, "package round trip and fresh ID");
                File.WriteAllText(path + ".html",Studio.Example);
                Check(WidgetStore.Import(path + ".html").Content == widget.Content, "single-file HTML import");
                File.WriteAllText(path + ".html",new string('x',65537));
                bool rejected = false;
                try { WidgetStore.Import(path + ".html"); } catch (InvalidDataException) { rejected = true; }
                Check(rejected, "oversized HTML rejected");
                Check(Engine.Tokens().Length == 34,"34 live values");
                Check(new Widget("text","Title","{time}").Period==60 &&
                    new Widget("text","Title","Plain text").Period==0 &&
                    new Widget("text","Title","{ram}").Period==5, "adaptive refresh periods");
                var legacyWidget = new Widget("html","Older template","<script>test</script>");
                using (var stream = File.Create(path+".json"))
                    new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Workspace)).WriteObject(
                        stream, new Workspace { Version=1,Items=new System.Collections.Generic.List<Widget>{legacyWidget} });
                var paused=data.Load(path)[0];
                Check(paused.Kind=="legacy" && paused.Content==legacyWidget.Content,"legacy code paused and preserved");
                bool unsafePath=false;
                try { WidgetStore.Export(path+".html",widget); } catch (InvalidDataException) { unsafePath=true; }
                Check(unsafePath,"unsupported export extension refused");
                var styled=new Widget("cpu","Processor") { Radius=0, Border=4, BorderColor=0x1267bb, Scale=120,
                    Background=0xfefefe, Foreground=0x201805, Family=3,Style=4 };
                WidgetStore.Export(path+".winwid",styled);
                var decoded=WidgetStore.Import(path+".winwid");
                Check(decoded.Style==4 && decoded.Family==3 && decoded.Radius==0 && decoded.Foreground==0x201805 &&
                    decoded.Background==0xfefefe && decoded.BorderColor==0x1267bb && decoded.Scale==120,"style package round trip");
                foreach (var bad in new[] {"<script>no</script>", "<main><p onload=\"no\">x</p></main>",
                    "<main style=\"background:url(x)\"><p>x</p></main>"})
                {
                    File.WriteAllText(path+".html",bad);
                    bool blocked=false;
                    try { WidgetStore.Import(path+".html"); } catch (InvalidDataException) { blocked=true; }
                    Check(blocked,"unsafe template refused");
                }
                var picture=WidgetStore.Import(Path.GetFullPath("installer/Logo.png"));
                using(var solid=new Bitmap(47,29)) {
                    using(var g=Graphics.FromImage(solid)) g.Clear(Color.White);
                    solid.Save(path+".png",ImageFormat.Png);
                }
                var white=WidgetStore.Import(path+".png");
                white.Width=381;
                white.Height=173;
                foreach(int rounding in new[]{0,24,82}) {
                    white.Radius=rounding;
                    using(var image=Faces.Render(white,white.Bounds.Size,DateTime.Now,false)) {
                        bool clean=true;
                        for(int y=0;y<image.Height;y++) for(int x=0;x<image.Width;x++) {
                            var pixel=image.GetPixel(x,y);
                            if(pixel.A>10 && pixel.R<248) clean=false;
                            if(rounding==0 && pixel.A!=255) clean=false;
                        }
                        Check(clean && image.GetPixel(380,86).A==255 && image.GetPixel(190,172).A==255,
                            "no zero-border fringe at radius "+rounding);
                    }
                }
                white.Border=4;
                white.Opacity=50;
                using(var image=Faces.Render(white,white.Bounds.Size,DateTime.Now,false))
                    Check(Math.Abs(image.GetPixel(120,80).A-128)<3,"photo opacity");
                white.Opacity=null;
                white.BorderColor=0x3f22dd;
                using(var image=Faces.Render(white,white.Bounds.Size,DateTime.Now,false))
                    Check(image.GetPixel(2,86).B==221 && image.GetPixel(8,86).R==255,"explicit border color and thickness");
                picture.Height=333;
                WidgetStore.Export(path+".still",picture);
                var restored=WidgetStore.Import(path+".still");
                Check(restored.Height==333 && restored.Content==picture.Content,"photo export with independent height");
                using (var example=Faces.Render(restored,new Size(240,333),DateTime.Now,false))
                    Check(example.Height==333,"portrait photo");
                var fixedTime = new DateTime(2026,9,30,14,9,1);
                var effect=new Widget("counter","Books") { Opacity=40, Effect=1, Gradient=0x011B4A, Count=25 };
                var workspace=new Workspace();
                workspace.Items.Add(effect);
                workspace.Items.Add(restored);
                WidgetStore.ExportWorkspace(path+".winwid-backup",workspace);
                var loaded=WidgetStore.ReadBackup(path+".winwid-backup");
                Check(loaded.Items[0].Count==25 && loaded.Items[0].Opacity==40 && loaded.Items[0].Gradient==0x011B4A &&
                      loaded.Items[1].Content==restored.Content,"workspace backup round trip");
                using(var f=Faces.Render(effect,effect.Bounds.Size,fixedTime,false))
                    Check(Math.Abs(f.GetPixel(32,40).A-102)<3 && f.GetPixel(32,40)!=f.GetPixel(310,40),"gradient and opacity");
                effect.Opacity=0;
                using(var f=Faces.Render(effect,effect.Bounds.Size,fixedTime,false))
                    Check(f.GetPixel(32,40).A==0 && f.GetPixel(80,131).A>0,"transparent background retains controls");
                for(int finish=Widget.FirstMaterial;finish<Widget.Finishes.Length;finish++) {
                    effect.Effect=finish;
                    using(var f=Faces.Render(effect,effect.Bounds.Size,fixedTime,false))
                        Check(f.GetPixel(32,40).A==0,"transparent "+Widget.Finishes[finish]);
                }
                var media=Engine.Media(0);
                Check(media.Length==6 && media[3].Length==3,"Windows media query returned a valid state");
                var stopwatch=new Widget("stopwatch","Test");
                stopwatch.TimerAction(1,1000);
                stopwatch.TimerAction(2,3662000);
                stopwatch.TimerAction(1,3663000);
                Check(stopwatch.Lap==3661000 && stopwatch.ReadTime(4000000)==3662000 &&
                    Widget.Duration(stopwatch.Lap/1000)=="01:01:01","lap hours and pause");
                stopwatch.TimerAction(0,4000000);
                Check(stopwatch.Lap==0 && stopwatch.Elapsed==0 && !stopwatch.Running,"reset stopwatch");
                var pomo=new Widget("pomodoro","Timer");
                pomo.TimerAction(1,1000);
                Check(pomo.ReadTime(1501000)==Widget.Focus && pomo.ReadTime(1801000)==0,"focus and break cycle");
                pomo.TimerAction(2,1001);
                Check(pomo.Elapsed==Widget.Focus && pomo.Running,"skip to break");
                var slides=new Widget("gallery","Slide show",picture.Content+"\n"+white.Content){Interval=5};
                WidgetStore.Export(path+".winwid",slides);
                slides=WidgetStore.Import(path+".winwid");
                Check(slides.Slides.Length==2 && slides.Interval==5 && slides.Slides[1]==white.Content,"embedded gallery round trip");
                Check(slides.SlideIndex(fixedTime)==0 && slides.SlideIndex(fixedTime.AddSeconds(4))==0 &&
                    slides.SlideIndex(fixedTime.AddSeconds(5))==1,"first slide gets its full interval");
                using(var a=Faces.Render(slides,slides.Bounds.Size,fixedTime,false))
                using(var b=Faces.Render(slides,slides.Bounds.Size,fixedTime.AddSeconds(5),false))
                    Check(a.GetPixel(170,90)!=b.GetPixel(170,90),"photo switches on interval");
                var invalidSlides=slides.Copy();
                invalidSlides.Content="file://bad\nhttps://invalid";
                WidgetStore.Export(path+".winwid",invalidSlides);
                rejected=false;
                try { WidgetStore.Import(path+".winwid"); } catch(InvalidDataException) { rejected=true; }
                Check(rejected,"gallery file and web references rejected");
                var music=new Widget("media","Test");
                Check(Faces.Hit(music,music.Bounds.Size,new Point(181,145))==-1,"idle media controls hidden");
                using(var sheet=new Bitmap(1140,1330))
                using(var canvas=Graphics.FromImage(sheet)) {
                    canvas.Clear(Color.WhiteSmoke);
                    int idx=0;
                    foreach(string kind in new[]{"media","water","stopwatch","pomodoro","gallery","note"})
                    foreach(var sample in Widget.Gallery().Where(w=>w.Kind==kind)) {
                        if(kind=="water") sample.Count=5;
                        if(kind=="media") Playback.Info=new[]{"playing","Across the valley","Studio sample","111"};
                        using(var frame=Faces.Render(sample,new Size(360,200),fixedTime,false))
                            canvas.DrawImageUnscaled(frame,10+idx%3*380,10+idx/3*220);
                        idx++;
                    }
                    sheet.Save("bin/variants.png",ImageFormat.Png);
                }
                Playback.Info=new[]{"idle","Nothing playing","Start music in a player","000"};
                Check(Faces.Travel(120,500,30)==0 && Faces.Travel(120,3500,30)==60 &&
                    Faces.Travel(120,5500,30)==120 && Faces.Travel(120,11000,30)==0,"marquee waits, scrolls and returns");
                Playback.Info=new[]{"playing","A long song title that should remain readable on every player design","Second artist and someone else","111","85","217"};
                foreach(var player in Widget.Gallery().Where(w=>w.Kind=="media")) {
                    var sz=new Size(290,206);
                    Playback.ScrollStart=Widget.GetTickCount64();
                    using(var a=Faces.Render(player,sz,fixedTime,false)){
                        Playback.ScrollStart-=4000;
                        using(var b=Faces.Render(player,sz,fixedTime,false)){
                            int changes=0;
                            for(int y=0;y<134;y+=2) for(int x=0;x<290;x+=2)
                                if(a.GetPixel(x,y)!=b.GetPixel(x,y)) changes++;
                            Check(player.Marquee && changes>40,"moving title on "+player.Name);
                        }
                    }
                }
                Playback.Info=new[]{"playing","Nightfall","Luna","111","85","217"};
                var samples=Widget.Gallery().Where(x=>x.Kind=="dial" || x.Kind=="pet" || x.Name=="Soft hours" || (x.Kind!="quote" && x.Variant>=3)).ToArray();
                Check(samples.Length==10,"ten new reference designs");
                using(var sheet=new Bitmap(1280,610))
                using(var canvas=Graphics.FromImage(sheet)) {
                    canvas.Clear(Color.FromArgb(209,214,226));
                    int idx=0;
                    foreach(var sample in samples) {
                        if(sample.Kind=="pomodoro") sample.Elapsed=755000;
                        if(sample.Kind=="pet"){sample.PersonalAction(0); sample.FedAt-=9000; sample.Name="Mika";}
                        using(var frame=Faces.Render(sample,sample.Bounds.Size,fixedTime,false)) {
                            float scale=Math.Min(230f/frame.Width,370f/frame.Height);
                            int width=(int)(frame.Width*scale),height=(int)(frame.Height*scale);
                            canvas.DrawImage(frame,idx%5*256+(256-width)/2,idx/5*305+(305-height)/2,width,height);
                            if(sample.Kind=="media") Check(!sample.Marquee,"short music title stays still");
                        }
                        if(sample.Kind=="gallery") sample.Content=slides.Content;
                        WidgetStore.Export(path+".winwid",sample);
                        var imported=WidgetStore.Import(path+".winwid");
                        Check(imported.Variant==sample.Variant && imported.Kind==sample.Kind && imported.FedAt==sample.FedAt &&
                            imported.FocusMinutes==sample.FocusMinutes,"round trip "+sample.Name);
                        idx++;
                    }
                    sheet.Save("bin/showcase.png",ImageFormat.Png);
                }
                var animation=WidgetStore.Import(Path.GetFullPath("assets/orbit.gif"));
                Check(animation.Animated && animation.AnimationClip.Index(0)!=animation.AnimationClip.Index(150),
                    "GIF frame timing");
                WidgetStore.Export(path+".winwid",animation);
                var loop=WidgetStore.Import(path+".winwid");
                Check(loop.Animated && loop.Content==animation.Content,"animated package round trip");
                using(var firstFrame=new Bitmap(loop.AnimationClip.Frame(0)))
                using(var later=new Bitmap(loop.AnimationClip.Frame(12))) {
                    int different=0;
                    for(int y=0;y<later.Height;y+=3)
                        for(int x=0;x<later.Width;x+=3) if(firstFrame.GetPixel(x,y)!=later.GetPixel(x,y)) different++;
                    Check(different>30,"GIF advances visible pixels");
                }
                var original=loop.AnimationClip;
                var duplicate=loop.Copy();
                duplicate.AnimationClip.Frame(1);
                duplicate.ReleaseAnimation();
                Check(duplicate.Clip==null && original.Shown==12,"animation copy owns separate frames");
                loop.ReleaseAnimation();
                Check(original.Shown==-1 && loop.Clip==null,"release animation buffers");
                var dial=new Widget("room","Room dial"){Count=68};
                WidgetStore.Export(path+".winwid",dial);
                dial=WidgetStore.Import(path+".winwid");
                var designs=Widget.Gallery();
                foreach(var control in designs.Where(w=>w.Kind=="controls" || w.Kind=="charge")) {
                    var customPanel=control.Copy();
                    customPanel.Family=2;
                    customPanel.Style=3;
                    WidgetStore.Export(path+".winwid",customPanel);
                    var imported=WidgetStore.Import(path+".winwid");
                    Check(imported.Kind==control.Kind && imported.Family==2 && imported.Style==3,"controls round trip "+control.Name);
                    using(var a=Faces.Render(control,control.Bounds.Size,DateTime.Now,false))
                    using(var b=Faces.Render(imported,control.Bounds.Size,DateTime.Now,false)) {
                        int differences=0;
                        for(int x=0;x<a.Width;x+=2) for(int y=0;y<a.Height;y+=2)
                            if(a.GetPixel(x,y)!=b.GetPixel(x,y)) differences++;
                        Check(differences>60,"custom typography changes rendered pixels "+control.Name);
                    }
                    foreach(var sz in new[]{new Size(240,100),new Size(240,960),new Size(960,100),control.Bounds.Size}) {
                        for(int i=0;i<control.Actions.Length;i++) {
                            var tile=Faces.ControlBox(control,sz,i);
                            var center=new Point(tile.Left+tile.Width/2,tile.Top+tile.Height/2);
                            Check(tile.Width>0 && tile.Height>0 && new Rectangle(Point.Empty,sz).Contains(tile) &&
                                Faces.Hit(control,sz,center)==i,"control hit "+i+" "+sz);
                        }
                    }
                }
                Check(QuickPanel.Destination(2)=="ms-settings:notifications" && QuickPanel.Destination(3)=="ms-settings:" &&
                    QuickPanel.Destination(4)=="ms-settings:powersleep" && QuickPanel.Destination(5)==null,"settings destinations bounded");
                foreach(var sticker in designs.Where(w=>w.IsSticker && w.Content.Length>0)) {
                    WidgetStore.Export(path+".winwid",sticker);
                    var stickerCopy=WidgetStore.Import(path+".winwid");
                    using(var image=Faces.Render(stickerCopy,new Size(240,160),DateTime.Now,false))
                        Check(stickerCopy.IsSticker && image.GetPixel(4,80).A==0 && image.GetPixel(120,80).A>0,"transparent sticker "+copy.Name);
                }
                var notePreview=designs.First(w=>w.Kind=="note");
                foreach(var dimensions in new[]{new Size(312,340),new Size(360,180),new Size(240,100)}) {
                    notePreview.Bounds=new Rectangle(Point.Empty,dimensions);
                    var addBox=Faces.NoteBox(notePreview,dimensions,0);
                    var rowBox=Faces.NoteBox(notePreview,dimensions,1);
                    Check(addBox.Bottom<rowBox.Top && rowBox.Height>=24 &&
                        Faces.Hit(notePreview,dimensions,new Point(rowBox.X+14,rowBox.Y+9))==1,"note spacing and target "+dimensions);
                }
                var occupied=new Rectangle(490,0,950,900);
                var dashboard=Nexus.Fit(new Size(1440,900),new[]{occupied});
                Check(!occupied.IntersectsWith(dashboard) && dashboard.Height>dashboard.Width &&
                    new Rectangle(0,0,1440,900).Contains(dashboard),"Nexus moves to an open vertical area");
                var orbit=designs.Single(w=>w.Name=="In orbit");
                orbit.Bounds=new Rectangle(0,0,449,294);
                using(var image=Faces.Render(orbit,orbit.Bounds.Size,fixedTime,false))
                    Check(orbit.AnimationClip.CoverFrame(0,449,294).Height==294 && image.GetPixel(220,293).A==255,
                        "non-widescreen animation reaches the bottom edge");
                using(var startFrame=new Bitmap(orbit.AnimationClip.Frame(0,523)))
                using(var laterFrame=new Bitmap(orbit.AnimationClip.Frame(25,523)))
                    Check(startFrame.GetPixel(430,102)!=laterFrame.GetPixel(430,102),"satellite moves over cached planet");
                var loopTest=designs.Single(w=>w.Name=="Fireflies");
                loopTest.Bounds=new Rectangle(0,0,548,281);
                using(var direct=Faces.Render(loopTest,loopTest.Bounds.Size,fixedTime,false))
                    Check(direct.GetPixel(0,0).A==0 && direct.GetPixel(274,140).A==255,"optimized animation keeps rounded alpha");
                foreach(var scene in new[]{1,2,3}) {
                    var sz=new Size(512,288);
                    using(var art=new WallpaperArt(scene,sz))
                    using(var frame=new Bitmap(sz.Width,sz.Height))
                    using(var canvas=Graphics.FromImage(frame)) {
                        art.Draw(canvas,new Point(100,100),1000,fixedTime);
                        using(var before=new Bitmap(frame)) {
                            art.Draw(canvas,new Point(400,160),1000,fixedTime);
                            int changed=0;
                            for(int x=0;x<frame.Width;x+=2) for(int y=0;y<frame.Height;y+=2)
                                if(before.GetPixel(x,y)!=frame.GetPixel(x,y)) changed++;
                            Check(changed>90,"wallpaper responds to cursor "+scene);
                        }
                    }
                }
                using(var example=Faces.Render(designs.First(w=>w.Kind=="folder"),new Size(480,381),fixedTime,false))
                    example.Save("bin/folder.png",ImageFormat.Png);
                var hello=designs.Single(w=>w.Name=="Glass hello");
                WidgetStore.Export(path+".winwid",hello);
                var lettering=WidgetStore.Import(path+".winwid");
                Check(lettering.GlassInk && lettering.Family==8 && lettering.Opacity==0,"glass lettering round trip");
                using(var canvas=new Bitmap(960,540,PixelFormat.Format32bppPArgb))
                using(var art=new WallpaperArt(3,canvas.Size))
                using(var g=Graphics.FromImage(canvas))
                using(var ink=Faces.Render(lettering,new Size(530,260),fixedTime,false)) {
                    art.Draw(g,new Point(800,250),1000,fixedTime);
                    g.DrawImageUnscaled(ink,215,140);
                    canvas.Save("bin/hello20.png",ImageFormat.Png);
                }
                var floating=designs.Single(w=>w.Name=="Floating text");
                floating.Variant=2;
                WidgetStore.Export(path+".winwid",floating);
                var customText=WidgetStore.Import(path+".winwid");
                Check(customText.Family==1 && customText.Style==3 && customText.Variant==2 && customText.Opacity==0,
                    "transparent text round trip");
                Check(designs.Length==94 && !designs.Any(w=>w.Kind=="room"),"room retired from new designs");
                foreach(string name in Widget.Packs.Skip(Widget.MaterialPackOffset)) {
                    var pack=designs.Where(w=>w.Label==name).ToArray();
                    Check(pack.Length==5,"five designs for "+name);
                    foreach(var item in pack) {
                        WidgetStore.Export(path+".winwid",item);
                        var restoredDesign=WidgetStore.Import(path+".winwid");
                        Check(Widget.Finishes[restoredDesign.Effect]==name && restoredDesign.Opacity==item.Opacity &&
                            restoredDesign.Gradient==item.Gradient,"material survives export "+restoredDesign.Name);
                        using(var preview=Faces.Render(restoredDesign,restoredDesign.Bounds.Size,fixedTime,false))
                            Check(preview.GetPixel(0,0).A==0,"transparent corners for "+restoredDesign.Name);
                    }
                }
                dial.PersonalAction(1);
                dial.PersonalAction(2);
                Check(dial.Theme==1 && dial.Count==69,"room target and unit change");
                var pet=samples.First(w=>w.Kind=="pet");
                pet.PersonalAction(0);
                Check(Math.Abs(pet.FedAt-Widget.UnixNow)<3,"log meal timestamp");
                foreach(var stack in samples.Where(w=>w.Kind=="gallery")) {
                    using(var frame=Faces.Render(stack,stack.Bounds.Size,fixedTime,false))
                    using(var next=Faces.Render(stack,stack.Bounds.Size,fixedTime.AddSeconds(stack.Interval),false)) {
                        int changes=0;
                        for(int x=60;x<250;x+=5) for(int y=90;y<260;y+=5)
                            if(frame.GetPixel(x,y)!=next.GetPixel(x,y)) changes++;
                        Check(changes>100,"rotating embedded photos on "+stack.Name);
                    }
                }
                var matrix=samples.First(w=>w.Kind=="pomodoro");
                matrix.TimerAction(0,1000);
                for(int i=0;i<7;i++) matrix.TimerAction(2,1000);
                Check(matrix.RoundAt(matrix.Elapsed)==3 && matrix.RestLength(matrix.Elapsed)==900000 &&
                      matrix.PhaseTime(matrix.Elapsed)==matrix.Work,"long break after fourth focus");
                matrix.TimerAction(2,1000);
                Check(matrix.Elapsed==0,"loop returns to first session");
                Playback.Info=new[]{"idle","Nothing playing","Start music in a player","000"};
                var arc=Widget.Gallery()[8];
                foreach(int ms in new[]{0,1,100,200,500,750,1000,2000,23999,24001,60000,86399999})
                    foreach(var size in new[]{new Size(784,344),new Size(240,960),new Size(960,100),new Size(360,180)})
                        using(var frame=Faces.Render(arc,size,fixedTime.Date.AddMilliseconds(ms),false))
                            if(frame.GetPixel(size.Width/2,size.Height/2).A==0) throw new Exception("Missing day arc frame");
                Check(true,"day arc renders across midnight in gallery and desktop sizes");
                Check(new Widget("text","Name","{weekday} {time}:{seconds}").Expand(fixedTime) == "Wednesday 14:09:01",
                    "live value substitution");
                foreach (var template in Widget.Gallery())
                {
                    using (var face = Faces.Render(template,new Size(240,120),fixedTime,false))
                        Check(template.Opacity==0 ? face.GetPixel(20,10).A==0 &&
                            Enumerable.Range(0,120).Any(y=>Enumerable.Range(0,240).Any(x=>face.GetPixel(x,y).A>0)) : face.GetPixel(120,60).A > 0, "render " + template.Name);
                    foreach (var size in new[]{new Size(240,960),new Size(960,100),new Size(420,250),new Size(240,100)}) {
                        template.Width=size.Width;
                        template.Height=size.Height;
                        template.Style=4;
                        using(var face=Faces.Render(template,size,fixedTime,false)) {
                            if(template.Kind=="countdown"){
                                Check(face.GetPixel(size.Width-18,size.Height-15).B>100,
                                    "mountains reach frame edge at "+size);
                                face.Save("bin/countdown-"+size.Width+"x"+size.Height+".png",ImageFormat.Png);
                            }
                        }
                    }
                }
            }
            finally { foreach (string ext in new[] { "", ".still", ".winwid", ".html", ".json", ".png", ".winwid-backup" }) File.Delete(path + ext); }

            var time = new DateTime(2026, 9, 30, 18, 58, 28);
            using (var frame = ClockFace.Render(new Size(360,180), time))
            using (var edit = Faces.Render(Widget.Gallery()[0],new Size(360,180),time.AddHours(-9),true))
            using (var next = ClockFace.Render(new Size(360,180), time.AddSeconds(1)))
            {
                Check(frame.GetPixel(0, 0).A == 0 && frame.GetPixel(180, 10).A == 218, "per-pixel alpha");
                int digits = 0, changed = 0;
                for (int y = 65; y < 155; ++y)
                    for (int x = 20; x < 335; ++x)
                    {
                        var pixel = frame.GetPixel(x, y);
                        if (x < 270 && pixel.R > 220) digits++;
                        if (x > 275 && pixel != next.GetPixel(x, y)) changed++;
                    }
                Check(digits > 1000 && changed > 20, "visible hour and minute glyphs and advancing seconds");
                frame.Save("bin/clock.png", ImageFormat.Png);
                edit.Save("bin/edit.png", ImageFormat.Png);
            }
            var timer = Stopwatch.StartNew();
            for (int i = 0; i < 120; ++i)
                using (var frame = ClockFace.Render(new Size(360,180), time.AddSeconds(i))) { }
            Console.WriteLine("120 frames in {0} ms", timer.ElapsedMilliseconds);
        }
    }
}
