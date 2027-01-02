using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using System.Collections.Generic;

namespace WinWid
{
    internal sealed class Studio : Form
    {
        internal const string Example = @"<main style=""background:#183d45; border-radius:22px"">
  <small style=""color:#acf0c1"">{weekday}, {date}</small>
  <h1>{time}:{seconds}</h1>
</main>";
        internal Widget Result { get; private set; }
        internal bool Positioned { get; private set; }
        readonly TextBox title, content;
        readonly Label caption, help, themeLabel, feedback, photoInfo;
        readonly ComboBox theme;
        readonly NumericUpDown width, height, interval;
        readonly Label every;
        readonly DateTimePicker deadline;
        readonly EditorPreview preview;
        readonly ActionButton choose, values;
        readonly Timer timer = new Timer { Interval = 1000 };
        readonly Dictionary<string,string> drafts = new Dictionary<string,string> {
            {"text","Good {greeting}\n{time}"},{"html",Example},{"photo",""},{"gallery",""},{"gif",""},{"folder",""}
        };
        bool switching;
        Font contentFont;

        internal Studio(Widget draft, bool editing, IEnumerable<Widget> others = null, Func<Studio,bool> saveDesign = null, bool library = false)
        {
            Result = draft ?? new Widget("text","My widget",drafts["text"],2);
            bool legacy = Result.Kind == "legacy";
            if (legacy) Result.Kind = "html";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ShowInTaskbar = MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "WinWid   •   Widget studio";
            BackColor = Color.White;
            ClientSize = new Size(982,642);
            DoubleBuffered=true;
            Font = Ui.Font(15);
            Ui.Label(this,library ? "Edit saved design" : editing ? "Edit widget" : draft == null ? "Create widget" : "Add widget",70,12,360,45,25,true);
            summary=Ui.Label(this,"",450,16,501,36,14,true);
            summary.TextAlign=ContentAlignment.MiddleRight;
            summary.ForeColor=Ui.Muted;
            preview=new EditorPreview {Source=Result,Bounds=new Rectangle(28,86,444,233)};
            Controls.Add(preview);
            Ui.Label(this,"Widget name",26,333,212,23,14,true);
            title = new TextBox { Bounds = new Rectangle(41,369,418,28),BorderStyle=BorderStyle.None,
                MaxLength=48,Text=Result.Name,AccessibleName="Widget name" };
            Controls.Add(title);
            caption=Ui.Label(this,"",26,407,141,34,14,true);
            content = new TextBox { Multiline=true,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true,BorderStyle=BorderStyle.None,
                Bounds=new Rectangle(40,464,424,75),AccessibleName="Content" };
            Controls.Add(content);
            deadline = new DateTimePicker { Bounds=new Rectangle(29,456,442,29), AccessibleName="Target date" };
            if (Result.Kind=="countdown") deadline.Value=Result.Deadline;
            Controls.Add(deadline);
            choose=Ui.Button(this,"Choose image…",28,451,182,42,ChoosePhoto);
            choose.Glyph="image";
            photoInfo=Ui.Label(this,"",223,449,250,48,13);
            photoInfo.ForeColor=Ui.Muted;
            themeLabel=Ui.Label(this,"Color",516,515,161,34,14,true);
            theme = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(712,519,232,32),AccessibleName="Color or photo fit" };
            Controls.Add(theme);
            values=Ui.Button(this,"Insert live value  ▾",296,407,176,34,InsertValue);
            help=Ui.Label(this,"",27,497,445,64,13);
            help.ForeColor=Ui.Muted;
            feedback=Ui.Label(this,"",27,548,448,21,12);
            feedback.ForeColor=Color.Firebrick;
            every=Ui.Label(this,"Change every (seconds)",28,503,213,38,14,true);
            interval=new NumericUpDown { Minimum=5,Maximum=86400,Value=Result.Kind=="gallery"?Result.Interval:15,
                AccessibleName="Slide interval in seconds",Bounds=new Rectangle(270,511,149,29),BorderStyle=BorderStyle.None };
            interval.ValueChanged+=delegate{Result.SlideStart=default(DateTime); Result.Interval=(int)interval.Value; UpdateDraft();};
            Controls.Add(interval);
            MakeAppearance();
            width=Number("Width (px)",526,160,185,240,960,Result.Width,i=>{});
            height=Number("Height (px)",754,160,186,100,960,Result.Height,i=>{});
            width.Increment=height.Increment=10;
            presets=new[] {SizePreset("Compact",28,268,134),SizePreset("Wide",180,456,180),SizePreset("Square",332,300,300)};
            var position=Ui.Button(this,"Position…",28,585,134,41,delegate {
                UpdateDraft();
                var start=Result.Copy();
                if (!editing && !Positioned) start.Bounds=Widget.OpenSpot(others ?? new Widget[0],start.Bounds.Size);
                using (var dialog=new PositionDialog(start,others,false))
                {
                    if (dialog.ShowDialog(this)!=DialogResult.OK) return;
                    Positioned=true;
                    Result.Bounds=dialog.Result;
                    width.Value=Result.Width;
                    height.Value=Result.Height;
                    location.Text="X "+Result.X+"    Y "+Result.Y+"   (desktop)";
                }
            });
            position.Glyph="move";
            location=Ui.Label(this,editing ? "Current position" : "Automatic",173,585,194,41,14);
            location.ForeColor=Ui.Muted;
            CancelButton=Ui.Button(this,"Cancel",665,585,92,41,delegate {DialogResult=DialogResult.Cancel;});
            if(saveDesign!=null)
            {
                var save=Ui.Button(this,library?"Save design":"Save to category…",449,585,201,41,delegate {
                    if(ValidDraft() && saveDesign(this)) DialogResult=DialogResult.Retry;
                });
                save.Filled=library;
                save.Glyph="save";
            }
            var primary=Ui.Button(this,editing && !library ? "Save changes" : "Add to desktop",770,585,183,41,Save);
            primary.Filled=!library;
            primary.Glyph=editing?"save":"plus";
            if (draft==null)
            {
                var kind = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,
                    Bounds=new Rectangle(259,369,205,32), AccessibleName="Widget type" };
                kind.Items.AddRange(new[]{"Text & live values","Photo frame","HTML / CSS template","Photo gallery","Animated GIF","File holder"});
                kind.SelectedIndex=0;
                kind.SelectedIndexChanged += delegate {
                    switching=true;
                    drafts[Result.Kind]=Result.Content;
                    Result.Kind=new[]{"text","photo","html","gallery","gif","folder"}[kind.SelectedIndex];
                    Result.Content=drafts[Result.Kind];
                    Result.Variant=Result.Kind=="text"?alignment.SelectedIndex:0;
                    if(Result.Kind!="text") Result.GlassInk=false;
                    if(Result.Kind!="text" && opacity.Value==0) opacity.Value=100;
                    Result.Theme=Result.Kind=="photo" || Result.Kind=="gallery" || Result.Kind=="gif"?0:2;
                    Result.Interval=Result.Kind=="gallery"?(int)interval.Value:0;
                    Setup();
                };
                title.Width=187;
                Ui.Label(this,"Widget type",246,333,209,23,14,true);
                Controls.Add(kind);
                kind.BringToFront();
            }
            foreach(Control c in Controls) {
                var picker=c as ComboBox;
                if(picker!=null) picker.FlatStyle=FlatStyle.Flat;
                if(c is TextBox || c is NumericUpDown || c is ComboBox) {
                    c.GotFocus+=delegate { Invalidate(); };
                    c.LostFocus+=delegate { Invalidate(); };
                }
            }
            title.TextChanged+=delegate { UpdateDraft(); };
            content.TextChanged+=delegate { UpdateDraft(); };
            theme.SelectedIndexChanged+=delegate {
                if(!switching && (Result.Kind=="quote" || Result.Kind=="text")) Result.Foreground=theme.SelectedIndex==5?0xFFFFFF:0x242528;
                if(!switching && Result.Kind!="gif" && Result.Kind!="photo" && Result.Kind!="gallery") Result.Background=null;
                UpdateDraft();
            };
            deadline.ValueChanged+=delegate { UpdateDraft(); };
            width.ValueChanged+=delegate { UpdateDraft(); };
            height.ValueChanged+=delegate { UpdateDraft(); };
            if(Result.Kind=="pomodoro") {
                var fields=new NumericUpDown[4];
                int[] defaults=Result.Classic?new[]{25,5,5,1}:new[]{Result.FocusMinutes,Result.BreakMinutes,Result.LongMinutes,Result.Rounds};
                for(int j=0;j<4;j++) {
                    fields[j]=Number(new[]{"Focus","Break","Long break","Sessions"}[j],39+j*114,486,78,1,j==3?8:60,defaults[j],i=>{
                        Result.FocusMinutes=(int)fields[0].Value;
                        Result.BreakMinutes=(int)fields[1].Value;
                        Result.LongMinutes=(int)fields[2].Value;
                        Result.Rounds=(int)fields[3].Value;
                        Result.Elapsed=Result.Lap=0;
                        Result.TimerAction(0,Widget.GetTickCount64());
                    });
                }
            }
            Setup();
            if (legacy) feedback.Text="Scripts are paused. Replace the source with a supported template.";
            timer.Tick+=delegate {
                if(Result.Kind=="media") Playback.Update(0,Result.Variant==3);
                timer.Interval=Result.Animated?40:Result.Kind=="media" && Result.Marquee?40:1000;
                preview.Pulse();
            };
            timer.Start();
        }
        readonly Label location,summary;
        readonly ActionButton[] presets;
        NumericUpDown radius;
        ActionButton autoRadius;
        bool syncingRadius,isPhoto;
        Label typography;
        readonly List<Control> fontFields=new List<Control>();

        ActionButton SizePreset(string name,int x,int w,int h)
        {
            var button=Ui.Button(this,name,x,450,140,41,delegate { width.Value=w; height.Value=h; });
            button.Tag=new Size(w,h);
            return button;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Icons.Draw(g,"spark",28,18,31,Ui.Accent);
            Icons.Draw(g,"shape",518,89,24,Ui.Accent);
            if(typography!=null && typography.Visible) Icons.Draw(g,isPhoto?"image":"type",518,288,24,Ui.Accent);
            Icons.Draw(g,"colors",518,411,24,Ui.Accent);
            using(var rule=new Pen(Ui.Border)) {
                g.DrawLine(rule,0,67,Width,67);
                g.DrawLine(rule,0,570,Width,570);
                g.DrawLine(rule,494,89,494,548);
            }
            foreach(Control c in Controls) {
                if(!c.Visible || !(c is TextBox || c is ComboBox || c is NumericUpDown)) continue;
                Rectangle box=Rectangle.Inflate(c.Bounds,8,6);
                if(c==title || c==content) box=new Rectangle(28,box.Top,c==title && title.Width<200?214:444,box.Height);
                using(var shape=ClockFace.Rounded(box,9))
                using(var pen=new Pen(c.ContainsFocus?Ui.Accent:Ui.Border,c.ContainsFocus?1.6f:1f))
                    g.DrawPath(pen,shape);
            }
        }
        ComboBox style,effect,family,alignment;
        ActionButton transparent,glassInk;
        NumericUpDown opacity;
        ActionButton gradient;
        NumericUpDown scale;
        ActionButton ink,background,borderInk;

        static string Swatch(string name,int? color)
        {
            return name+"  "+(color.HasValue ? "#"+color.Value.ToString("X6") : "Auto");
        }

        ComboBox Choice(string label,int x,int width,string[] options,int value,Action<int> change)
        {
            fontFields.Add(Ui.Label(this,label,x-10,321,width+15,24,13,true));
            var field=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,
                Bounds=new Rectangle(x,356,width,30),AccessibleName=label };
            fontFields.Add(field);
            field.Items.AddRange(options);
            field.SelectedIndex=value;
            field.SelectedIndexChanged+=delegate { change(field.SelectedIndex); UpdateDraft(); };
            Controls.Add(field);
            return field;
        }

        NumericUpDown Number(string label,int x,int y,int width,int min,int max,int value,Action<int> change)
        {
            var captionLabel=Ui.Label(this,label,x-10,y-35,label=="Corner radius (px)"?132:width+15,23,13,true);
            if(y==356) fontFields.Add(captionLabel);
            var field=new NumericUpDown { Bounds=new Rectangle(x,y,width,30),AccessibleName=label,
                Minimum=min,Maximum=max,Value=value,BorderStyle=BorderStyle.None };
            field.ValueChanged+=delegate { change((int)field.Value); UpdateDraft(); };
            Controls.Add(field);
            return field;
        }

        ActionButton ColorChoice(int x,string name,Func<int?> current,Action<int> set)
        {
            var button=Ui.Button(this,name,x,454,137,40,delegate {
                using(var chooser=new ColorDialog {FullOpen=true,Color=Faces.Rgb(current()??0x252833)}) {
                    if(chooser.ShowDialog(this)!=DialogResult.OK) return;
                    set(chooser.Color.ToArgb()&0xffffff);
                    UpdateDraft();
                }
            });
            button.Font=Ui.Font(13,true);
            button.AccessibleName=name;
            return button;
        }

        void MakeAppearance()
        {
            Ui.Label(this,"Size & shape",550,82,215,36,18,true);
            typography=Ui.Label(this,"Typography",550,281,244,36,18,true);
            Ui.Label(this,"Colors & background",550,405,360,36,18,true);
            themeLabel.SetBounds(516,321,161,24);
            theme.SetBounds(526,356,148,30);
            family=Choice("Font family",526,148,Widget.Fonts,Result.Family,i=>Result.Family=i);
            family.DropDownWidth=200;
            alignment=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Text alignment",
                Bounds=new Rectangle(169,411,102,28)};
            alignment.Items.AddRange(new[]{"Center","Left","Right"});
            alignment.SelectedIndex=Result.Kind=="text"?Result.Variant:0;
            alignment.SelectedIndexChanged+=delegate{Result.Variant=alignment.SelectedIndex;UpdateDraft();};
            Controls.Add(alignment);
            transparent=Ui.Button(this,"Transparent",815,408,136,32,delegate {
                if(Result.Kind=="photo") {
                    Result.Variant=Result.IsSticker?0:1;
                    if(Result.IsSticker) {theme.SelectedIndex=1;radius.Value=0;Result.Radius=0;}
                    UpdateDraft();
                    return;
                }
                opacity.Value=opacity.Value==0?100:0;
                if(!Result.Foreground.HasValue) Result.Foreground=opacity.Value==0?0xFFFFFF:0x242528;
                else if(opacity.Value!=0 && Result.Foreground==0xFFFFFF && Result.Theme!=5 && !Result.Background.HasValue)
                    Result.Foreground=null;
                UpdateDraft();
            });
            transparent.Font=Ui.Font(13,true);
            glassInk=Ui.Button(this,"Glass ink",676,284,91,32,delegate {
                Result.GlassInk=!Result.GlassInk;
                UpdateDraft();
            });
            glassInk.Font=Ui.Font(13,true);
            style=Choice("Font style",710,112,Widget.Styles,Result.Style,i=>Result.Style=i);
            scale=Number("Text size (%)",858,356,82,60,160,Result.Scale==0?100:Result.Scale,i=>Result.Scale=i);
            fontFields.Add(scale);
            scale.Increment=5;
            radius=Number("Corner radius (px)",526,239,185,0,480,Result.Radius??24,i=>{
                if(!syncingRadius) Result.Radius=i;
            });
            radius.TextChanged+=delegate {
                int v;
                if(!syncingRadius && radius.ContainsFocus && int.TryParse(radius.Text,out v) && v>=0 && v<=480) {
                    Result.Radius=v;
                    UpdateDraft();
                }
            };
            autoRadius=Ui.Button(this,"Auto",657,196,62,27,delegate {
                Result.Radius=Result.Radius.HasValue?(int?)null:(int)radius.Value;
                UpdateDraft();
            });
            autoRadius.AccessibleName="Auto radius";
            autoRadius.Font=Ui.Font(12,true);
            var border=Number("Border (px)",754,239,186,0,16,Result.Border,i=>Result.Border=i);
            background=ColorChoice(518,"Fill color",()=>Result.Background,c=>Result.Background=c);
            ink=ColorChoice(666,"Text color",()=>Result.Foreground,c=>Result.Foreground=c);
            borderInk=ColorChoice(814,"Border color",()=>Result.BorderColor,c=>Result.BorderColor=c);
            Ui.Label(this,"Finish",516,497,128,23,13,true);
            effect=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Bounds=new Rectangle(524,529,140,28), DropDownWidth=172,
                AccessibleName="Background finish" };
            effect.Items.AddRange(Widget.Finishes);
            effect.SelectedIndex=Result.Effect;
            Controls.Add(effect);
            opacity=Number("Opacity (%)",687,532,108,0,100,Result.Opacity??(Result.Kind=="clock" && !Result.Background.HasValue?85:100),i=>Result.Opacity=i);
            opacity.Increment=5;
            gradient=ColorChoice(814,"Gradient end color",()=>Result.Gradient??0x7958ED,c=>Result.Gradient=c);
            gradient.Top=517;
            effect.SelectedIndexChanged+=delegate {
                Result.Effect=effect.SelectedIndex;
                if(opacity.Value==100) {
                    if(Result.Effect==2) opacity.Value=65;
                    else if(Result.Effect==4 || Result.Effect==6) opacity.Value=85;
                }
                UpdateDraft();
            };
            Ui.Button(this,"Reset style",834,83,117,35,delegate {
                Result.GlassInk=false;
                family.SelectedIndex=0;
                if(Result.Kind=="text") alignment.SelectedIndex=0;
                style.SelectedIndex=0;
                effect.SelectedIndex=0;
                opacity.Value=Result.Kind=="clock"?85:100;
                Result.Opacity=Result.Gradient=null;
                scale.Value=100;
                border.Value=0;
                Result.Radius=null;
                Result.Foreground=Result.Background=null;
                Result.BorderColor=0xff834d;
                UpdateDraft();
            });
        }

        void Setup()
        {
            switching=true;
            string k=Result.Kind;
            bool gallery=k=="gallery";
            interval.Visible=every.Visible=gallery;
            choose.Text=k=="gif"?"Choose GIF…":gallery?"Manage photos…":"Choose image…";
            bool photo=k=="photo" || k=="gif" || gallery, html=k=="html", paper=k=="text" || k=="note" || k=="quote";
            content.Visible=html || paper;
            deadline.Visible=k=="countdown";
            choose.Visible=photo;
            values.Visible=k=="text" || k=="quote" || html;
            photoInfo.Visible=photo;
            foreach(var button in presets) button.Visible=!(photo || html || paper || k=="countdown" || k=="pomodoro");
            help.Visible=!(html || paper || gallery);
            help.SetBounds(27,k=="pomodoro"?515:497,445,k=="pomodoro"?32:64);
            typography.Width=k=="text"?125:244;
            typography.Text=k=="gif"?"Animation":photo?"Photo frame":"Typography";
            isPhoto=photo;
            foreach(var c in fontFields) c.Visible=!photo;
            bool text=k=="text";
            glassInk.Visible=alignment.Visible=text;
            transparent.Visible=text || k=="photo";
            themeLabel.Visible=photo;
            theme.SetBounds(paper?793:526,paper?288:356,148,30);
            ink.Visible=!photo;
            borderInk.Left=photo?741:814;
            background.Width=borderInk.Width=photo?210:137;
            themeLabel.Text="Image fit";
            themeLabel.Top=321;
            theme.AccessibleName=paper?"Text color preset":"Image fit";
            caption.Width=k=="pomodoro"?415:text?116:180;
            caption.Text=k=="pomodoro"?"Session length in minutes" : gallery ? "Slide show" : k=="note" ? "One item per line" : k=="gif" ? "Animated GIF" : photo ? "Picture" : html ? "Template" : paper ? "Content" : k=="countdown" ? "Target date" : "Quick sizes";
            int pixels=html?14:16;
            if(contentFont==null || contentFont.Size!=pixels) {
                var old=contentFont;
                content.Font=contentFont=Ui.Font(pixels);
                if(old!=null) old.Dispose();
            }
            content.MaxLength=html ? 65536 : 500;
            content.Text=photo || k=="folder" ? "" : Result.Content.Replace("\r\n","\n").Replace("\n","\r\n");
            theme.Visible=paper || photo;
            theme.Items.Clear();
            theme.Items.AddRange(photo ? new[]{"Fill & crop","Fit inside"} : Faces.Themes);
            theme.SelectedIndex=Result.Theme;
            help.Text=k=="controls" ? "Click Wi-Fi or Bluetooth to switch it on or off. Right-click Wi-Fi for the full network name and network settings." :
                k=="charge" ? "Shows battery level and charging status. Click the bar to open Windows power settings." :
                k=="folder" ? "Pinned desktop icons hide until unpinned. Hover and click the title to rename the holder. Exports omit file paths." : k=="gif" ? "Choose a local animated GIF up to 8 MiB, 960 px per side, 160 frames and 16 million total pixels. The animation loops automatically." : photo ? "Fill crops the edges to cover the frame. Fit shows the full image. Exported widgets include a copy of your photo." :
                html ? "Use main with h1, p or small. Inline styles accept hex colors, pixel sizes and font weight. Scripts and links are disabled." :
                k=="text" ? "Use Insert live value to add the time, date, calendar progress, memory usage or battery level at the cursor." :
                k=="note" ? "Use + on the desktop to add the newest item at the top. Use the arrows to browse pages." :
                k=="countdown" ? "Choose an event name and date. After the event the widget shows the days since it happened." :
                k=="counter" ? "Use −, Reset and + on the desktop to update your count." :
                k=="water" ? "Track up to eight glasses. Press Reset on the desktop to start over." :
                k=="pomodoro" ? "The last session gets a long break. Changing timing resets the timer." :
                k=="pet" ? "Use your pet’s name as the widget name. Log each meal on your desktop to see the time since feeding." :
                k=="room" ? "A manual temperature target. Use − and + to change it and the center button to switch units. No thermostat connection." :
                k=="stopwatch" ? "Start and pause on the desktop. Lap saves the current split. Reset clears both times." :
                k=="media" ? "Shows the current Windows media session. Use the desktop buttons to go back, play or pause, and skip." :
                "Change width and height separately. Choose Position to place this widget on a display.";
            Invalidate();
            switching=false;
            UpdateDraft();
        }

        internal void LoadPhoto(string file)
        {
            Result.Content=Result.Kind=="gif"?WidgetStore.ReadGif(file):WidgetStore.ReadPhoto(file);
            UpdateDraft();
        }

        internal void LoadGallery(string[] files)
        {
            SetGallery(PhotoSet.Collect(Result.Slides,files));
        }
        void SetGallery(string contentValue)
        {
            Result.Content=contentValue;
            Result.SlideStart=default(DateTime);
            UpdateDraft();
        }
        void ChoosePhoto()
        {
            if(Result.Kind=="gallery") {
                using(var dialog=new PhotoSet(Result.Slides))
                    if(dialog.ShowDialog(this)==DialogResult.OK) SetGallery(dialog.Value);
                return;
            }
            bool gif=Result.Kind=="gif";
            using(var file=new OpenFileDialog { Title=gif?"Choose an animated GIF":"Choose a photo",Filter=gif?"Animated GIF|*.gif":"Images|*.png;*.jpg;*.jpeg", RestoreDirectory=true }) {
                if(file.ShowDialog(this)!=DialogResult.OK) return;
                try { LoadPhoto(file.FileName); } catch(Exception e) { Ui.Alert(e); }
            }
        }

        void InsertValue()
        {
            var menu=new ContextMenuStrip {Font=Font};
            string[] names={"Clock","Calendar","Progress & greeting","System"};
            ToolStripMenuItem group=null;
            int i=0,j=0;
            foreach(string token in Engine.Tokens())
            {
                if (i==0 || i==10 || i==24 || i==27)
                {
                    group=new ToolStripMenuItem(names[j++]);
                    menu.Items.Add(group);
                }
                string insert=token;
                group.DropDownItems.Add(token+"    "+Engine.Expand(token,DateTime.Now),null,delegate {
                    content.Focus();
                    content.SelectedText=insert;
                });
                i++;
            }
            menu.Closed+=delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(values,new Point(0,values.Height));
        }

        void UpdateDraft()
        {
            if (switching || syncingRadius) return;
            Result.Name=title.Text.Trim();
            Result.Width=(int)width.Value;
            Result.Height=(int)height.Value;
            Result.Theme=theme.SelectedIndex;
            if (Result.Kind=="countdown") Result.Content=deadline.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            else if (Result.Kind=="quote" || Result.Kind=="text" || Result.Kind=="note" || Result.Kind=="html")
                Result.Content=content.Text.Replace("\r\n","\n");
            bool picture=Result.Kind=="photo";
            photoInfo.Text=Result.Kind=="gif"?(Result.Animated?"Animation included. Choose another GIF to replace it.":"Choose a local animated GIF."):Result.Kind=="gallery"?(Result.Content.Length==0?"Select 2 to 10 local PNG or JPEG images.":Result.Slides.Length+" photos included. Add, remove or reorder them.") : picture ? (Result.Content.Length==0 ? "Choose a local PNG or JPEG up to 20 MiB." :
                Result.IsSticker?"Transparent frame. Choose a PNG with clear edges for a cutout.":"Photo attached. A copy is saved with your widget.") : "";
            summary.Text=Result.Category+"     /     "+Result.Width+" × "+Result.Height+" px";
            foreach(var button in presets) {
                button.Selected=Result.Bounds.Size.Equals(button.Tag);
                button.Invalidate();
            }
            feedback.Text="";
            if (Result.Kind=="html")
            {
                try { var layout=Result.Template; }
                catch (Exception e) { feedback.Text=e.Message; }
            }
            if(!Result.Radius.HasValue) {
                syncingRadius=true;
                try { radius.Value=Faces.AutoRadius(Result); }
                finally { syncingRadius=false; }
            }
            autoRadius.Selected=!Result.Radius.HasValue;
            autoRadius.Invalidate();
            background.Swatch=Result.Background.HasValue?Faces.Rgb(Result.Background.Value):Ui.Canvas;
            ink.Swatch=Result.Foreground.HasValue?Faces.Rgb(Result.Foreground.Value):Ui.Ink;
            borderInk.Swatch=Faces.Rgb(Result.BorderColor);
            background.Text=Swatch("Fill",Result.Background);
            ink.Text=Swatch("Text",Result.Foreground);
            borderInk.Text=Swatch("Edge",Result.BorderColor);
            glassInk.Selected=Result.GlassInk;
            glassInk.Invalidate();
            transparent.Selected=Result.Kind=="photo"?Result.IsSticker:Result.Opacity==0;
            transparent.Invalidate();
            preview.Period=Result.Period;
            gradient.Visible=Result.Effect==1 || Result.Effect>=Widget.FirstMaterial;
            gradient.AccessibleName=Result.Effect==1?"Gradient end color":"Material accent color";
            gradient.Text=Swatch(Result.Effect==1?"End":"Tint",Result.Gradient??0x7958ED);
            gradient.Swatch=Faces.Rgb(Result.Gradient??0x7958ED);
            preview.ResetFrame();
        }

        bool ValidDraft()
        {
            UpdateDraft();
            try { Result.Validate(); return true; } catch(Exception e) { Ui.Alert(e); return false; }
        }

        void Save()
        {
            if(!ValidDraft()) return;
            DialogResult=DialogResult.OK;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                timer.Dispose();
                Result.ReleaseAnimation();
                if(contentFont!=null) { contentFont.Dispose(); contentFont=null; }
            }
            base.Dispose(disposing);
        }
    }
}
