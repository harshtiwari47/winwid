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

namespace Still
{
    [DataContract]
    internal sealed class Widget
    {
        [DataMember] public string Kind, Name, Content;
        [DataMember] public int Theme;
        [DataMember] public string Id;
        [DataMember] public int X, Y, Width, Height;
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
                new Widget("world", "World clock")
            };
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
                !new[] { "clock", "note", "calendar", "countdown", "year", "text", "html", "legacy", "analog", "photo", "week", "memory", "day", "world" }.Contains(Kind) ||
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

        static bool Bidi(char c) { return c >= 0x202a && c <= 0x202e || c >= 0x2066 && c <= 0x2069; }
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
        [DataMember] public int Version = 2;
        [DataMember] public List<Widget> Items = new List<Widget>();
    }

    internal sealed class WidgetStore
    {
        internal readonly string FileName;
        internal WidgetStore(string fileName) { FileName = fileName; }

        internal List<Widget> Load(string legacy)
        {
            if (!File.Exists(FileName))
            {
                var clock = Widget.Gallery()[0];
                clock.Bounds = new LayoutStore(legacy).Read(Placement.Default);
                return new List<Widget> { clock };
            }
            var state = Engine.Workspace(ReadBytes(FileName, 64*1024*1024));
            if (state == null || state.Version != 2 || state.Items == null || state.Items.Count > 20)
                throw new InvalidDataException("Unknown workspace format.");
            foreach (Widget w in state.Items) w.Validate();
            if (state.Items.Select(w => w.Id).Distinct().Count() != state.Items.Count)
                throw new InvalidDataException("Duplicate widget IDs.");
            return state.Items;
        }

        internal void Save(List<Widget> items)
        {
            if (items.Count > 20) throw new InvalidDataException("This version supports up to 20 widgets.");
            foreach (Widget item in items) item.Validate();
            Write(FileName, new Workspace { Items = items });
        }

        internal static void Export(string path, Widget w)
        {
            CheckLocal(path);
            if (!string.Equals(Path.GetExtension(path),".still",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Use the .still file extension.");
            if (w.Kind == "legacy") throw new InvalidDataException("Convert the disabled widget to a safe template first.");
            var copy = w.Copy();
            copy.X = copy.Y = 0;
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
            else if (ext == ".still") w = Engine.Package(ReadBytes(path,7*1024*1024));
            else throw new InvalidDataException("Unsupported file type.");
            if (w == null) throw new InvalidDataException("Empty widget.");
            w.Validate();
            w.Id = Guid.NewGuid().ToString("N");
            w.X = w.Y = 0;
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
