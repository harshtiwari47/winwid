using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace WinWid
{
    [DataContract]
    internal sealed partial class Widget
    {
        [DataMember] public string Kind, Name, Content;
        [DataMember] public int Theme;
        [DataMember] public string Id;
        [DataMember] public int X, Y, Width, Height;
        [DataMember] public string Pack = "";
        [DataMember] public int? Radius, Background, Foreground;
        [DataMember] public int Border, BorderColor = 0xFF834D, Family=0, Style, Scale;
        [DataMember] public int Effect, Count, Variant, Interval;
        [DataMember] public long Elapsed, Lap, FedAt;
        [DataMember] public int FocusMinutes, BreakMinutes, LongMinutes, Rounds;
        internal bool Marquee;
        [DataMember] public int? Opacity, Gradient;
        internal bool Interactive { get { return Kind=="controls" || Kind=="charge" || Kind=="room" || Kind=="pet" || TimerFace || Kind=="note" || Kind=="media" || Kind=="counter" || Kind=="water"; } }
        internal static readonly string[] Fonts = { Ui.Typeface, "Georgia", "Consolas", "Arial", "Trebuchet MS", "Cambria", "Verdana", "Times New Roman", "Segoe Script" };
        internal Font Type(float pixels,bool strong=false,bool crossed=false)
        {
            var style=Style==0?(strong?FontStyle.Bold:FontStyle.Regular):(FontStyle)(Style-1);
            string face=Family==0 && Style==0 && !strong?Ui.Body:Fonts[Family];
            return new Font(face,pixels,crossed?style|FontStyle.Strikeout:style,GraphicsUnit.Pixel);
        }
        internal static readonly string[] Styles = { "Original", "Regular", "Bold", "Italic", "Bold italic" };
        internal static readonly string[] Packs = { "All widgets", "Default", "Minimalistic", "System", "Midnight", "Sorbet", "Neon",
            "Neumorphism", "Glassmorphism", "Skeuomorphism", "Liquid glass" };
        internal const int FirstMaterial=3;
        internal const int MaterialPackOffset=7;
        internal static readonly string[] Finishes=new[]{"Solid","Gradient","Glass"}.Concat(Packs.Skip(MaterialPackOffset)).ToArray();
        [DataMember] public string Collection;
        [DataMember] public bool Personal;
        [DataMember] public bool GlassInk;
        internal string Label {
            get {
                if (!string.IsNullOrEmpty(Pack)) return Pack;
                if (Collection!=null) return Collection;
                if (Kind=="memory" || Kind=="cpu" || Kind=="battery") return "System";
                return Minimal ? "Minimalistic" : "Default";
            }
        }
        internal bool Minimal;
        NativeLayout layout;
        string parsed;
        internal NativeLayout Template {
            get {
                if (parsed != Content) { layout = Engine.Layout(Content); parsed = Content; }
                return layout;
            }
        }
        internal int Period {
            get {
                switch (Kind) {
                    case "gallery": return Interval;
                    case "dial": return Variant==1?60:1;
                    case "room": return 0;
                    case "pet": return 60;
                    case "stopwatch": case "pomodoro": case "analog": case "clock": case "media": return 1;
                    case "counter": case "water": return 0;
                    case "day": case "world": return 60;
                    case "memory": return 5;
                    case "cpu": return 1;
                    case "controls": case "charge": return 5;
                    case "battery": return 60;
                    case "quote": case "html": case "text": return Engine.Period(Content);
                    case "gif": case "note": case "legacy": case "photo": return 0;
                    default: return 86400;
                }
            }
        }
        internal long PreviewBucket(int period)
        {
            if(Kind=="controls") return GetTickCount64()/5000+QuickPanel.Revision;
            if(Kind=="gif") return AnimationIndex;
            if(Marquee) return GetTickCount64()/33;
            if(Kind=="gallery") return SlideIndex(DateTime.Now);
            return period==0?0:DateTime.Now.Ticks/TimeSpan.TicksPerSecond/period;
        }
        internal Rectangle Bounds {
            get { return new Rectangle(X, Y, Width, Height); }
            set { X = value.X; Y = value.Y; Width = value.Width; Height = value.Height; }
        }

        internal Widget Copy()
        {
            var copy=(Widget)MemberwiseClone();
            copy.Lift=0;
            copy.ReleaseAnimation();
            return copy;
        }

        internal Widget(string kind, string name, string content = "", int theme = 0)
        {
            Kind = kind; Name = name; Content = content; Theme = theme;
            Id = Guid.NewGuid().ToString("N");
            Width = 360; Height = 180;
        }

        static Widget Material(int effect,string kind,string name,int fill,int ink,int accent)
        {
            return new Widget(kind,name) {
                Collection=Packs[MaterialPackOffset+effect-FirstMaterial],Effect=effect,Height=204,
                Background=fill,Foreground=ink,Gradient=accent,Radius=effect==5?19:32,
                Opacity=effect==4?85:effect==6?88:100
            };
        }

        internal static Widget[] Gallery()
        {
            return new[] {
                new Widget("clock", "Digital clock"),
                new Widget("calendar", "Calendar"),
                new Widget("note", "Sticky note", "Pick up flowers\nBook train tickets\nCall Alex", 1),
                new Widget("countdown", "New year", new DateTime(DateTime.Today.Year + 1, 1, 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                new Widget("year", "Year progress"),
                new Widget("text", "Daily greeting", "Good {greeting}\n{weekday}, {date}", 2),
                new Widget("photo", "Photo frame") { Height = 240 },
                new Widget("analog", "Analog clock") { Width = 264, Height = 264 },
                new Widget("day", "Day arc"),
                new Widget("memory", "Memory usage"),
                new Widget("week", "This week"),
                new Widget("world", "World clock"),
                new Widget("cpu","CPU usage"),
                new Widget("battery","Battery"),
                new Widget("counter","Counter") {Background=0x302364,Effect=1,Gradient=0x7741CB},
                Design("media","Now playing",0,0x132232,0x214352),
                Design("media","Vinyl club",1,0x542346,0xAC4450),
                Design("media","Soundwave",2,0x16172C,0x38285B),
                Design("water","Water tracker",0,0x064263,0x116BA0),
                Design("water","Eight drops",1,0x0E3245,0x066361),
                Design("water","Blue lagoon",2,0x172759,0x304C98),
                Design("stopwatch","Stopwatch",0,0x171928,0x283A5C),
                Design("stopwatch","Track day",1,0x172B27,0x1D4A46),
                Design("stopwatch","Split time",2,0x362042,0x782A57),
                Design("pomodoro","Pomodoro",0,0x73283A,0xC65345),
                Design("pomodoro","Focus orbit",1,0x283160,0x5F42AB),
                Design("pomodoro","Quiet focus",2,0x133839,0x296559),
                new Widget("gallery","Photo reel") {Interval=15, Height=230},
                new Widget("gallery","Instant prints") {Interval=30, Variant=1, Width=285, Height=300},
                new Widget("gallery","Side by side") {Interval=60, Variant=2, Width=420, Height=230},
                new Widget("media","Cover player") {Variant=3,Width=308,Height=376,Radius=41,Background=0x15333E,Gradient=0x421D49,Effect=1},
                new Widget("gallery","Memory Lane") {Variant=3,Width=316,Height=356,Interval=30,Radius=52,Background=0xFFFEFB},
                new Widget("gallery","Midnight prints") {Variant=4,Width=316,Height=356,Interval=30,Radius=52,Background=0x121317},
                new Widget("pomodoro","Focus matrix") {Variant=3,Width=360,Height=358,Radius=32,Background=0x19191C,FocusMinutes=25,BreakMinutes=5,LongMinutes=15,Rounds=4},
                new Widget("pomodoro","Ember focus") {Variant=4,Width=332,Height=332,Radius=44,Background=0x08080B,FocusMinutes=25,BreakMinutes=5,LongMinutes=15,Rounds=4},
                new Widget("dial","Frost clock") {Width=296,Height=296,Background=0xE8EBF2,Radius=42},
                new Widget("dial","Segment clock") {Variant=1,Width=296,Height=296,Background=0xEBEDF4,Radius=42},
                new Widget("dial","Roman clock") {Variant=2,Width=296,Height=296,Background=0xE8EBF2,Radius=42},
                new Widget("pet","Meal tracker") {Width=308,Height=308,Radius=46,Background=0xCC3DB7,Effect=1,Gradient=0xF277BE},
                MinimalText("Quiet hours","{time}",0xF9F8F3,0x212A28),
                MinimalText("Date stamp","{weekdayShort}  /  {day} {monthShort}",0x253432,0xE7FFC3),
                MinimalText("Daylight","{dayProgress}\nof today",0xFBE2D7,0x813C28),
                MinimalText("System line","CPU {cpu}   RAM {ram}",0x22232C,0xDBE5FF),
                Themed("Midnight","clock","After hours",0x101834,0xDAE6FF),
                Themed("Midnight","world","Night flights",0x231B43,0xDDCAFF),
                Themed("Midnight","text","Moonlit date",0x141F32,0x8DE5EB,"{weekday}\n{day} {month}"),
                Themed("Sorbet","week","Peach week",0xFFE4DB,0x672E42),
                Themed("Sorbet","day","Sunrise",0xFFF0BD,0x87351E),
                Themed("Sorbet","text","Mint greeting",0xBCF5DB,0x204D4D,"Good {greeting}\n{time12}"),
                Themed("Neon","cpu","Electric pulse",0x0B1923,0x51FBEB),
                Themed("Neon","year","Laser year",0x181427,0xC8FF55),
                Themed("Neon","text","Signal",0x201128,0xFF81CB,"{time}:{seconds}"),

                Material(3,"clock","Soft hours",0xDFE7F2,0x283B5B,0x5263EF),
                Material(4,"week","Violet week",0x473483,0xFFFFFF,0xE68AAA),
                Material(5,"cpu","Studio meter",0x4A2D21,0xFFE6B5,0xD99756),
                Material(6,"day","Tidal day",0x084A89,0xFFFFFF,0x3FF2ED),

                Material(3,"memory","Cloud memory",0xDAEBE8,0x1B4045,0x008D83),
                Material(3,"week","Porcelain week",0xF1E5DF,0x513536,0xBF5248),
                Material(3,"day","Lilac day",0xE3E2F4,0x342C5D,0x7955D4),
                Material(4,"clock","Afterglow",0x193865,0xFFFFFF,0xFC9773),
                Material(4,"year","Aurora year",0x133B50,0xFFFFFF,0x25CEAA),
                Material(4,"memory","Prism memory",0x412576,0xFFFFFF,0x679FFF),
                Material(5,"clock","Flip clock",0x1F282C,0xFFF5DC,0xCEB58A),
                Material(5,"week","Leather planner",0x6A3024,0xFFEACC,0xE5B16C),
                Material(5,"memory","Brass memory",0x163C38,0xFFF1C9,0xFCCA7A),
                Material(6,"clock","Ripple clock",0x5122A0,0xFFFFFF,0xF695FE),
                Material(6,"week","Lagoon week",0x064655,0xFFFFFF,0x55FAD1),
                Material(6,"cpu","Plasma CPU",0x28207F,0xFFFFFF,0x76B1FF),
                Material(3,"stopwatch","Slate stopwatch",0xCDD9EE,0x223858,0x4961AA),
                Material(4,"pomodoro","Twilight focus",0x3A295E,0xFFFFFF,0xDC70B2),
                Material(5,"stopwatch","Vintage timer",0x4C3024,0xFFE6B5,0xD99756),
                Material(6,"pomodoro","Current focus",0x092B58,0xFFFFFF,0x2ED7C7),

                Poster("First light","Begin again.",0,0xFFE6C2,0x442D3A),
                Poster("Little steps","Small steps still count.",1,0xD4EBD4,0x153E35),
                Poster("North star","Trust your direction.",2,0x242044,0xFCF5E5),
                Poster("Slow down","One thing at a time.",3,0xFFD7E1,0x552541),
                new Widget("gif","Upload your GIF") { Height=204, Radius=24 },
                Animation("Golden tide","tide"),Animation("In orbit","orbit"),
                Animation("Happy bloom","bloom"),Animation("Fireflies","fireflies"),
                new Widget("controls","Control Center") { Width=392,Height=240,Radius=30,Background=0x151C2D },
                new Widget("controls","Cloud controls") { Width=392,Height=240,Radius=30,Background=0xE9EEFB },
                new Widget("charge","Battery bar") { Width=350,Height=136,Radius=27,Background=0x152A28 },
                Pocket("Glass folder",0x25252C), Pocket("Blue folder",0x174EAE), Pocket("Plum folder",0x733D89),
                new Widget("text","Glass hello","hello.\n{weekday}, {date}",5) {
                    Opacity=0,Family=8,GlassInk=true,Width=420,Height=205,Radius=0
                },
                new Widget("text","Floating text","Make today count.",5) {Opacity=0,Family=1,Style=3,Height=144},
                new Widget("text","Clear time","{time}:{seconds}",5) {Opacity=0,Family=2,Style=2,Height=144}
            };
        }

        static Widget Pocket(string name,int tint)
        {
            return new Widget("folder",name) {Width=272,Height=222,Background=tint,Radius=28};
        }

        static Widget Design(string kind,string name,int variant,int start,int end)
        {
            return new Widget(kind,name) { Variant=variant,Background=start,Effect=1,Gradient=end,Height=200 };
        }

        static Widget Themed(string pack,string kind,string name,int bg,int fg,string text="")
        {
            return new Widget(kind,name,text) { Collection=pack,Background=bg,Foreground=fg,
                Radius=pack=="Sorbet"?36:18,Border=pack=="Neon"?2:0,BorderColor=fg };
        }

        static Widget MinimalText(string name, string text, int bg, int fg)
        {
            return new Widget("text",name,text) { Minimal=true, Collection="Minimalistic", Background=bg, Foreground=fg,
                Radius=14, Height=144 };
        }

        internal string Category
        {
            get
            {
                switch (Kind) {
                    case "controls": return "Quick controls";
                    case "charge": return "Battery";
                    case "folder": return "File holder";
                    case "clock": return "Clock";
                    case "calendar": return "Calendar";
                    case "note": return "Note";
                    case "countdown": return "Countdown";
                    case "year": return "Progress";
                    case "html": return "HTML template";
                    case "legacy": return "Disabled template";
                    case "gif": return "Animated GIF";
                    case "quote": return "Motivation";
                    case "photo": return "Image";
                    case "world": return "Time zones";
                    case "analog": return "Clock";
                    case "day": return "Day progress";
                    case "week": return "Calendar";
                    case "memory": return "System RAM";
                    case "cpu": return "Processor load";
                    case "battery": return "Battery and power";
                    case "counter": return "Tap to count";
                    case "water": return "Glasses of water";
                    case "media": return "Music player";
                    case "gallery": return "Photo gallery";
                    case "stopwatch": return "Stopwatch";
                    case "pomodoro": return "Pomodoro timer";
                    case "dial": return "Clock";
                    case "room": return "Temperature target";
                    case "pet": return "Pet feeding log";
                    default: return "Custom text";
                }
            }
        }

        internal DateTime Deadline {
            get { return DateTime.ParseExact(Content, "yyyy-MM-dd", CultureInfo.InvariantCulture); }
        }

        internal void Validate()
        {
            Guid id;
            if (!Guid.TryParseExact(Id, "N", out id) ||
                !new[] { "gif", "quote", "clock", "note", "calendar", "countdown", "year", "text", "html", "legacy", "analog", "photo", "week", "memory", "day", "world", "cpu", "battery", "counter", "media", "water", "stopwatch", "pomodoro", "gallery", "room", "pet", "dial", "folder", "controls", "charge" }.Contains(Kind) ||
                Radius < 0 || Radius > 480 || Border < 0 || Border > 16 || Family < 0 || Family >= Fonts.Length || (GlassInk && Kind!="text") ||
                Effect<0 || Effect>=Finishes.Length || Opacity<0 || Opacity>100 || Gradient<0 || Gradient>0xffffff ||
                Count< -999999 || Count>999999 || (Kind=="water" && (Count<0 || Count>8)) ||
                (Interactive && Kind!="note" && Content!="") ||
                FedAt<0 || FedAt>253402300799L || (Kind=="room" && (Count<50 || Count>90 || Theme>1)) ||
                Variant<0 || Variant>((Kind=="gallery" || Kind=="pomodoro")?4:(Kind=="media" || Kind=="quote")?3:2) || Elapsed<0 || Elapsed>359999999 || Lap<0 || Lap>Elapsed ||
                (!Classic && (Kind!="pomodoro" || Rounds<1 || Rounds>8 || FocusMinutes<1 || FocusMinutes>60 || BreakMinutes<1 || BreakMinutes>60 || LongMinutes<1 || LongMinutes>60)) ||
                (Kind=="pomodoro" && Elapsed>=CycleLength) ||
                Style < 0 || Style >= Styles.Length || (Scale != 0 && (Scale < 60 || Scale > 160)) ||
                BorderColor < 0 || BorderColor > 0xffffff || Background < 0 || Background > 0xffffff || Foreground < 0 || Foreground > 0xffffff ||
                string.IsNullOrWhiteSpace(Name) || Name.Length > 48 || Name.Any(char.IsControl) ||
                Content == null || Content.Length > (Kind == "gif" ? 11184812 : Kind == "gallery" ? 16*1024*1024 : Kind == "photo" ? 5300000 : Kind == "legacy" || Kind=="folder" ? 65536 : Kind == "html" ? 8192 : 500) ||
                (Kind != "gif" && Kind != "photo" && Content.Any(c => (char.IsControl(c) && c != '\t' && c != '\r' && c != '\n') || Bidi(c))) || Name.Any(Bidi) ||
                Theme < 0 || Theme >= 6 || Width < 240 || Width > 960 || Height < 100 || Height > 960 ||
                X < -100000 || X > 100000 || Y < -100000 || Y > 100000)
                throw new InvalidDataException("Unsupported or invalid widget.");
            if (Kind=="folder") FilePins.Validate(Content);
            if (Kind=="gif" && (Theme>1 || Content.Length==0)) throw new InvalidDataException("Choose an animated GIF.");
            if ((Kind == "quote" || Kind == "html" || Kind == "text") && string.IsNullOrWhiteSpace(Content))
                throw new InvalidDataException("Add some content first.");
            if (Kind=="gallery" && (Interval<5 || Interval>86400 || Theme>1 || Slides.Length<2 || Slides.Length>10 || Slides.Any(s=>s.Length==0 || s.Length>5300000)))
                throw new InvalidDataException("Choose 2 to 10 pictures and an interval from 5 to 86,400 seconds.");
            if (Kind == "photo" && (Content.Length == 0 || Theme > 1)) throw new InvalidDataException("Choose a picture first.");
            if (Kind == "html") Engine.Layout(Content);
            if (Kind == "countdown" && (Deadline.Year < 1754 || Deadline.Year > 9998)) throw new InvalidDataException("Invalid date.");
        }

        internal static bool Bidi(char c) { return c >= 0x202a && c <= 0x202e || c >= 0x2066 && c <= 0x2069; }
        internal string Expand(DateTime now) { return Engine.Expand(Content,now); }

        internal static Rectangle OpenSpot(IEnumerable<Widget> list, Size size)
        {
            var areas = list.Select(w => Placement.OnScreen(w.Bounds)).ToArray();
            Rectangle best = Placement.Default;
            int least = int.MaxValue;
            foreach (var screen in Screen.AllScreens.OrderByDescending(s => s.Primary))
            {
                Rectangle area = screen.WorkingArea;
                var fitted = Placement.Fit(new Rectangle(area.Location,size),area);
                for (int x = area.Right - fitted.Width - 44; x >= area.Left - 44; x -= 24)
                    for (int y = area.Top + 44; y <= area.Bottom - fitted.Height + 44; y += 24)
                    {
                        var candidate = Placement.Fit(new Rectangle(x, y, fitted.Width, fitted.Height), area);
                        var pad = Rectangle.Inflate(candidate, 12, 12);
                        int overlap = areas.Select(a => Rectangle.Intersect(a, pad)).Sum(r => r.Width * r.Height);
                        if (overlap == 0) return candidate;
                        if (overlap < least) { least = overlap; best = candidate; }
                    }
            }
            return best;
        }
    }

    [DataContract]
    internal sealed class Workspace
    {
        [DataMember] public int Version = 3;
        [DataMember] public int Wallpaper;
        [DataMember] public bool FitNexus;
        [DataMember] public List<Widget> Items = new List<Widget>();
        [DataMember] public List<string> Categories = new List<string>();
        [DataMember] public List<int> CategoryIcons = new List<int>();
        [DataMember] public List<Widget> Library = new List<Widget>();

        internal Workspace WithWallpaper(int scene)
        {
            var copy=(Workspace)MemberwiseClone();
            copy.Wallpaper=scene;
            return copy;
        }

        internal void Check()
        {
            if (Wallpaper<0 || Wallpaper>3 || Version!=3 || Items==null || Categories==null || Library==null)
                throw new InvalidDataException("Unknown workspace format.");
            if (Items.Count>20 || Library.Count>160 || Categories.Count>128)
                throw new InvalidDataException("WinWid supports 20 desktop widgets, 160 saved designs and 128 categories.");
            if(CategoryIcons==null || CategoryIcons.Count!=Categories.Count || CategoryIcons.Any(i=>i<0 || i>=10))
                throw new InvalidDataException("Invalid category icon.");
            // Only the original four names were reserved in older workspaces.
            var names = new HashSet<string>(Widget.Packs.Take(4),StringComparer.OrdinalIgnoreCase);
            foreach (string name in Categories)
                if (string.IsNullOrWhiteSpace(name) || name.Length>28 || name.Trim()!=name ||
                    name.Any(c=>char.IsControl(c) || Widget.Bidi(c)) || !names.Add(name))
                    throw new InvalidDataException("Choose a unique category name of 1 to 28 characters.");
            if (Library.Any(w=>!Categories.Contains(w.Pack))) throw new InvalidDataException("Select a category.");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var w in Items.Concat(Library)) {
                w.Validate();
                if (!ids.Add(w.Id)) throw new InvalidDataException("Duplicate widget IDs.");
            }
        }
    }

    internal sealed class WidgetStore
    {
        internal readonly string FileName;
        internal Workspace State = new Workspace();
        internal WidgetStore(string fileName) { FileName = fileName; }

        internal List<Widget> Load(string legacy)
        {
            if (!File.Exists(FileName))
            {
                var clock = Widget.Gallery()[0];
                clock.Bounds = new LayoutStore(legacy).Read(Placement.Default);
                State = new Workspace { Items = new List<Widget> { clock } };
                return State.Items;
            }
            var state = Engine.Workspace(ReadBytes(FileName, 64*1024*1024));
            state.Check();
            State = state;
            return state.Items;
        }

        internal void Save(List<Widget> items)
        {
            Save(new Workspace { Wallpaper=State.Wallpaper, FitNexus=State.FitNexus, Items = items, Categories=State.Categories, CategoryIcons=State.CategoryIcons, Library=State.Library });
        }

        internal void Save(Workspace next)
        {
            next.Check();
            Write(FileName, next);
            State = next;
        }

        internal static void ExportWorkspace(string path,Workspace state)
        {
            if(!string.Equals(Path.GetExtension(path),".winwid-backup",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Use the .winwid-backup file extension.");
            state.Check();
            var portable=state.WithWallpaper(state.Wallpaper);
            portable.Items=state.Items.Select(Portable).ToList();
            portable.Library=state.Library.Select(Portable).ToList();
            Write(CheckLocal(path),portable);
        }

        static Widget Portable(Widget w)
        {
            if(w.Kind!="folder") return w;
            var copy=w.Copy();
            copy.Content="";
            return copy;
        }

        internal static Workspace ReadBackup(string path)
        {
            if(!string.Equals(Path.GetExtension(path),".winwid-backup",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Select a WinWid backup.");
            var state=Engine.Workspace(ReadBytes(path,64*1024*1024));
            foreach(var w in state.Items.Concat(state.Library)) if(w.Kind=="folder") w.Content="";
            state.Check();
            return state;
        }

        internal static void Export(string path, Widget w)
        {
            CheckLocal(path);
            if (!new[]{".winwid",".still"}.Contains(Path.GetExtension(path).ToLowerInvariant()))
                throw new InvalidDataException("Use the .winwid file extension.");
            if (w.Kind == "legacy") throw new InvalidDataException("Convert the disabled widget to a safe template first.");
            var copy = w.Copy();
            if(copy.Kind=="folder") copy.Content="";
            copy.X = copy.Y = 0;
            copy.Pack = "";
            copy.Id = Guid.NewGuid().ToString("N");
            copy.Validate();
            Write(path, copy);
        }

        internal static Widget Import(string path)
        {
            Widget w;
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".gif") w = new Widget("gif","My GIF",ReadGif(path)) {Height=204};
            else if (ext == ".html" || ext == ".htm" || IsPhoto(ext))
            {
                var name = Path.GetFileNameWithoutExtension(path);
                bool photo = IsPhoto(ext);
                string value = photo ? ReadPhoto(path) : new UTF8Encoding(false,true).GetString(ReadBytes(path,8192)).TrimStart('\uFEFF');
                w = new Widget(photo ? "photo" : "html",name.Substring(0,Math.Min(name.Length,48)),value);
                if (photo) w.Height = 240;
            }
            else if (ext == ".still" || ext == ".winwid") w = Engine.Package(ReadBytes(path,24*1024*1024));
            else throw new InvalidDataException("Unsupported file type.");
            if (w == null) throw new InvalidDataException("Empty widget.");
            w.Validate();
            w.Id = Guid.NewGuid().ToString("N");
            w.X = w.Y = 0;
            w.Pack = "";
            return w;
        }

        static bool IsPhoto(string ext) { return ext == ".png" || ext == ".jpg" || ext == ".jpeg"; }
        internal static string ReadGif(string path)
        {
            return Engine.ImportGif(ReadBytes(path,8*1024*1024));
        }
        internal static string ReadPhoto(string path)
        {
            if (!IsPhoto(Path.GetExtension(path).ToLowerInvariant())) throw new InvalidDataException("Choose JPEG or PNG.");
            return Engine.Photo(ReadBytes(path,20*1024*1024));
        }
        internal static string CheckLocal(string path)
        {
            string full = Path.GetFullPath(path);
            if (full.StartsWith(@"\\") || full.IndexOf(':',2) >= 0 ||
                new DriveInfo(Path.GetPathRoot(full)).DriveType == DriveType.Network)
                throw new InvalidDataException("Choose a local file.");
            return full;
        }
        static byte[] ReadBytes(string path, int limit)
        {
            string full = CheckLocal(path);
            using (var stream = File.OpenRead(full))
            {
                if (stream.Length > limit) throw new InvalidDataException("File is too large.");
                using (var reader = new BinaryReader(stream)) return reader.ReadBytes((int)stream.Length);
            }
        }

        static void Write<T>(string path, T state)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write))
                    new DataContractJsonSerializer(typeof(T)).WriteObject(stream, state);
                if (new FileInfo(tmp).Length > (state is Workspace ? 64L : 24L)*1024*1024)
                    throw new InvalidDataException("Storage limit reached. Choose a smaller photo.");
                if (!File.Exists(path)) File.Move(tmp,path);
                else {
                    // A scanner or preview may briefly hold the previous file. Retry only
                    // sharing violations and ERROR_UNABLE_TO_REMOVE_REPLACED, never delete it.
                    for(int attempt=0;;attempt++) {
                        try { File.Replace(tmp,path,null); break; }
                        catch(IOException ex) {
                            int code=ex.HResult&0xffff;
                            if(attempt>=3 || (code!=32 && code!=1175) || !File.Exists(tmp)) throw;
                            System.Threading.Thread.Sleep(15<<attempt);
                        }
                    }
                }
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }
}
