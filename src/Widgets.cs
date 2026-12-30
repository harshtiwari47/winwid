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
    internal sealed class Widget
    {
        [DataMember] public string Kind, Name, Content;
        [DataMember] public int Theme;
        [DataMember] public string Id;
        [DataMember] public int X, Y, Width, Height;
        [DataMember] public string Pack = "";
        [DataMember] public int? Radius, Background, Foreground;
        [DataMember] public int Border, BorderColor = 0xFF834D, Family, Style, Scale;
        internal static readonly string[] Families = { "Original", "Segoe UI", "Arial", "Georgia", "Consolas", "Trebuchet MS", "Verdana", "Times New Roman" };
        internal static readonly string[] Styles = { "Original", "Regular", "Bold", "Italic", "Bold italic" };
        internal static readonly string[] Packs = { "All widgets", "Default", "Minimalistic", "System" };
        internal string Label {
            get {
                if (!string.IsNullOrEmpty(Pack)) return Pack;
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
                    case "analog": case "clock": return 1;
                    case "day": case "world": return 60;
                    case "memory": return 5;
                    case "cpu": return 1;
                    case "battery": return 60;
                    case "html": case "text": return Engine.Period(Content);
                    case "note": case "legacy": case "photo": return 0;
                    default: return 86400;
                }
            }
        }
        internal Rectangle Bounds {
            get { return new Rectangle(X, Y, Width, Height); }
            set { X = value.X; Y = value.Y; Width = value.Width; Height = value.Height; }
        }

        internal Widget Copy() { return (Widget)MemberwiseClone(); }

        internal Widget(string kind, string name, string content = "", int theme = 0)
        {
            Kind = kind; Name = name; Content = content; Theme = theme;
            Id = Guid.NewGuid().ToString("N");
            Width = 360; Height = 180;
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
                MinimalText("Quiet hours","{time}",0xF9F8F3,0x212A28,1),
                MinimalText("Date stamp","{weekdayShort}  /  {day} {monthShort}",0x253432,0xE7FFC3,4),
                MinimalText("Daylight","{dayProgress}\nof today",0xFBE2D7,0x813C28,3),
                MinimalText("System line","CPU {cpu}   RAM {ram}",0x22232C,0xDBE5FF,4)
            };
        }

        static Widget MinimalText(string name, string text, int bg, int fg, int family)
        {
            return new Widget("text",name,text) { Minimal=true, Background=bg, Foreground=fg,
                Family=family, Radius=14, Height=144 };
        }

        internal string Category
        {
            get
            {
                switch (Kind) {
                    case "clock": return "Clock";
                    case "calendar": return "Calendar";
                    case "note": return "Note";
                    case "countdown": return "Countdown";
                    case "year": return "Progress";
                    case "html": return "HTML template";
                    case "legacy": return "Disabled template";
                    case "photo": return "Image";
                    case "world": return "Time zones";
                    case "analog": return "Clock";
                    case "day": return "Day progress";
                    case "week": return "Calendar";
                    case "memory": return "System RAM";
                    case "cpu": return "Processor load";
                    case "battery": return "Battery and power";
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
                !new[] { "clock", "note", "calendar", "countdown", "year", "text", "html", "legacy", "analog", "photo", "week", "memory", "day", "world", "cpu", "battery" }.Contains(Kind) ||
                Radius < 0 || Radius > 480 || Border < 0 || Border > 16 || Family < 0 || Family >= Families.Length ||
                Style < 0 || Style >= Styles.Length || (Scale != 0 && (Scale < 60 || Scale > 160)) ||
                BorderColor < 0 || BorderColor > 0xffffff || Background < 0 || Background > 0xffffff || Foreground < 0 || Foreground > 0xffffff ||
                string.IsNullOrWhiteSpace(Name) || Name.Length > 48 || Name.Any(char.IsControl) ||
                Content == null || Content.Length > (Kind == "photo" ? 5300000 : Kind == "legacy" ? 65536 : Kind == "html" ? 8192 : 500) ||
                (Kind != "photo" && Content.Any(c => (char.IsControl(c) && c != '\t' && c != '\r' && c != '\n') || Bidi(c))) || Name.Any(Bidi) ||
                Theme < 0 || Theme >= 6 || Width < 240 || Width > 960 || Height < 100 || Height > 960 ||
                X < -100000 || X > 100000 || Y < -100000 || Y > 100000)
                throw new InvalidDataException("Unsupported or invalid widget.");
            if ((Kind == "html" || Kind == "note" || Kind == "text") && string.IsNullOrWhiteSpace(Content))
                throw new InvalidDataException("Add some content first.");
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
        [DataMember] public List<Widget> Items = new List<Widget>();
        [DataMember] public List<string> Categories = new List<string>();
        [DataMember] public List<Widget> Library = new List<Widget>();

        internal void Check()
        {
            if (Version!=3 || Items==null || Categories==null || Library==null)
                throw new InvalidDataException("Unknown workspace format.");
            if (Items.Count>20 || Library.Count>80 || Categories.Count>32)
                throw new InvalidDataException("WinWid supports 20 desktop widgets, 80 saved designs and 32 categories.");
            var names = new HashSet<string>(Widget.Packs,StringComparer.OrdinalIgnoreCase);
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
            Save(new Workspace { Items = items, Categories=State.Categories, Library=State.Library });
        }

        internal void Save(Workspace next)
        {
            next.Check();
            Write(FileName, next);
            State = next;
        }

        internal static void Export(string path, Widget w)
        {
            CheckLocal(path);
            if (!new[]{".winwid",".still"}.Contains(Path.GetExtension(path).ToLowerInvariant()))
                throw new InvalidDataException("Use the .winwid file extension.");
            if (w.Kind == "legacy") throw new InvalidDataException("Convert the disabled widget to a safe template first.");
            var copy = w.Copy();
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
            if (ext == ".html" || ext == ".htm" || IsPhoto(ext))
            {
                var name = Path.GetFileNameWithoutExtension(path);
                bool photo = IsPhoto(ext);
                string value = photo ? ReadPhoto(path) : new UTF8Encoding(false,true).GetString(ReadBytes(path,8192)).TrimStart('\uFEFF');
                w = new Widget(photo ? "photo" : "html",name.Substring(0,Math.Min(name.Length,48)),value);
                if (photo) w.Height = 240;
            }
            else if (ext == ".still" || ext == ".winwid") w = Engine.Package(ReadBytes(path,7*1024*1024));
            else throw new InvalidDataException("Unsupported file type.");
            if (w == null) throw new InvalidDataException("Empty widget.");
            w.Validate();
            w.Id = Guid.NewGuid().ToString("N");
            w.X = w.Y = 0;
            w.Pack = "";
            return w;
        }

        static bool IsPhoto(string ext) { return ext == ".png" || ext == ".jpg" || ext == ".jpeg"; }
        internal static string ReadPhoto(string path)
        {
            if (!IsPhoto(Path.GetExtension(path).ToLowerInvariant())) throw new InvalidDataException("Choose JPEG or PNG.");
            return Engine.Photo(ReadBytes(path,20*1024*1024));
        }
        static string CheckLocal(string path)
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
                if (new FileInfo(tmp).Length > (state is Workspace ? 64L : 7L)*1024*1024)
                    throw new InvalidDataException("Storage limit reached. Choose a smaller photo.");
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }
}
