using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace WinWid
{
    internal static class Tests
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            Console.WriteLine("PASS " + name);
        }

        static void Main()
        {
            var start = new Rectangle(-1040, 120, 360, 180);
            Check(Placement.Drag(start, Grip.Move, 100, -30) == new Rectangle(-940, 90, 360, 180), "move");
            Check(Placement.Drag(start, Grip.TopLeft, -20, 0) == new Rectangle(-1060, 120, 380, 180), "top left");
            Check(Placement.Drag(start, Grip.TopRight, 20, 0) == new Rectangle(-1040, 120, 380, 180), "top right");
            Check(Placement.Drag(start, Grip.BottomLeft, 0, 20) == new Rectangle(-1040, 120, 360, 200), "bottom left");
            Check(Placement.Drag(start, Grip.BottomRight, 5000, 0).Width == 960 &&
                Placement.Drag(start, Grip.BottomRight, -5000, 0).Width == 240, "resize limits");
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
                picture.Height=333;
                WidgetStore.Export(path+".still",picture);
                var restored=WidgetStore.Import(path+".still");
                Check(restored.Height==333 && restored.Content==picture.Content,"photo export with independent height");
                using (var example=Faces.Render(restored,new Size(240,333),DateTime.Now,false))
                    Check(example.Height==333,"portrait photo");
                var fixedTime = new DateTime(2026,9,30,14,9,1);
                Check(new Widget("text","Name","{weekday} {time}:{seconds}").Expand(fixedTime) == "Wednesday 14:09:01",
                    "live value substitution");
                foreach (var template in Widget.Gallery())
                {
                    using (var face = Faces.Render(template,new Size(240,120),fixedTime,false))
                        Check(face.GetPixel(120,60).A > 0, "render " + template.Kind);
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
            finally { foreach (string ext in new[] { "", ".still", ".winwid", ".html", ".json" }) File.Delete(path + ext); }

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
