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
        readonly NumericUpDown width, height;
        readonly DateTimePicker deadline;
        readonly Preview preview;
        readonly ActionButton choose, values;
        readonly Timer timer = new Timer { Interval = 1000 };
        readonly Dictionary<string,string> drafts = new Dictionary<string,string> {
            {"text","Good {greeting}\n{time}"},{"html",Example},{"photo",""}
        };
        bool switching;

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
            BackColor = Ui.Canvas;
            ClientSize = new Size(930,620);
            Font = Ui.Font(15);
            Ui.Label(this,library ? "Edit saved design" : editing ? "Edit widget" : draft == null ? "Create widget" : "Add widget",25,15,348,45,27,true);
            Ui.Label(this,"Widget name",27,72,230,24,14,true);
            title = new TextBox { Bounds = new Rectangle(30,102,391,30),MaxLength=48,Text=Result.Name,AccessibleName="Widget name" };
            Controls.Add(title);
            caption = Ui.Label(this,"",27,145,135,28,14,true);
            content = new TextBox { Multiline=true,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true,
                Bounds=new Rectangle(30,181,391,164),AccessibleName="Content" };
            Controls.Add(content);
            deadline = new DateTimePicker { Bounds = new Rectangle(30,181,391,29), AccessibleName="Target date" };
            if (Result.Kind=="countdown") deadline.Value=Result.Deadline;
            Controls.Add(deadline);
            choose=Ui.Button(this,"Choose image…",30,186,180,42,ChoosePhoto);
            photoInfo=Ui.Label(this,"",27,237,385,66,14);
            photoInfo.ForeColor=Ui.Muted;
            themeLabel=Ui.Label(this,"Color",27,357,128,23,14,true);
            theme = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(30,385,130,32),AccessibleName="Color or photo fit" };
            Controls.Add(theme);
            width=Dimension("Width (px)",181,240,Result.Width);
            height=Dimension("Height (px)",313,100,Result.Height);
            Ui.Label(this,"Preview",452,72,180,24,14,true);
            values=Ui.Button(this,"Insert live value  ▾",721,57,178,38,InsertValue);
            preview=new Preview { Bounds=new Rectangle(454,102,445,202),BackColor=Faces.Hex("E3E8F0"),
                Draw = px => Faces.Render(Result,px,DateTime.Now,false) };
            Controls.Add(preview);
            help=Ui.Label(this,"",28,420,391,66,13);
            help.ForeColor=Ui.Muted;
            feedback=Ui.Label(this,"",28,485,391,47,13);
            feedback.ForeColor=Color.Firebrick;
            MakeAppearance();
            Ui.Button(this,"Position…",30,550,123,42,delegate {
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
            location=Ui.Label(this,editing ? "Current position" : "Automatic",160,550,177,42,14);
            location.ForeColor=Ui.Muted;
            CancelButton=Ui.Button(this,"Cancel",603,550,98,42,delegate {DialogResult=DialogResult.Cancel;});
            if(saveDesign!=null)
                Ui.Button(this,library?"Save design":"Save to category…",402,550,185,42,delegate {
                    if(ValidDraft() && saveDesign(this)) DialogResult=DialogResult.Retry;
                }).Filled=library;
            Ui.Button(this,editing && !library ? "Save changes" : "Add to desktop",714,550,185,42,Save).Filled=!library;
            if (draft==null)
            {
                var kind = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,
                    Bounds=new Rectangle(178,146,243,32), AccessibleName="Widget type" };
                kind.Items.AddRange(new[]{"Text & live values","Photo frame","HTML / CSS template"});
                kind.SelectedIndex=0;
                kind.SelectedIndexChanged += delegate {
                    drafts[Result.Kind]=Result.Content;
                    Result.Kind=new[]{"text","photo","html"}[kind.SelectedIndex];
                    Result.Content=drafts[Result.Kind];
                    Result.Theme=Result.Kind=="photo"?0:2;
                    Setup();
                };
                Controls.Add(kind);
                kind.BringToFront();
            }
            title.TextChanged+=delegate { UpdateDraft(); };
            content.TextChanged+=delegate { UpdateDraft(); };
            theme.SelectedIndexChanged+=delegate {
                if(!switching && Result.Kind!="photo") Result.Background=null;
                UpdateDraft();
            };
            deadline.ValueChanged+=delegate { UpdateDraft(); };
            width.ValueChanged+=delegate { UpdateDraft(); };
            height.ValueChanged+=delegate { UpdateDraft(); };
            Setup();
            if (legacy) help.Text="Scripts are paused. Replace the old source with a WinWid template. Cancel keeps the original.";
            timer.Tick+=delegate { preview.Pulse(); };
            timer.Start();
        }
        readonly Label location;
        ComboBox family,style;
        NumericUpDown scale;
        ActionButton ink,background,borderInk;

        static string Swatch(string name,int? color)
        {
            return name+"  "+(color.HasValue ? "#"+color.Value.ToString("X6") : "Auto");
        }

        ComboBox Choice(string label,int x,int width,string[] options,int value,Action<int> change)
        {
            Ui.Label(this,label,x-3,357,width,24,13,true);
            var field=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,
                Bounds=new Rectangle(x,385,width,30),AccessibleName=label };
            field.Items.AddRange(options);
            field.SelectedIndex=value;
            field.SelectedIndexChanged+=delegate { change(field.SelectedIndex); UpdateDraft(); };
            Controls.Add(field);
            return field;
        }

        NumericUpDown Number(string label,int x,int y,int width,int min,int max,int value,Action<int> change)
        {
            Ui.Label(this,label,x-3,y-27,width,23,13,true);
            var field=new NumericUpDown { Bounds=new Rectangle(x,y,width,30),AccessibleName=label,
                Minimum=min,Maximum=max,Value=value };
            field.ValueChanged+=delegate { change((int)field.Value); UpdateDraft(); };
            Controls.Add(field);
            return field;
        }

        ActionButton ColorChoice(int x,string name,Func<int?> current,Action<int> set)
        {
            var button=Ui.Button(this,name,x,495,141,36,delegate {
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
            Ui.Label(this,"Appearance",451,315,220,34,18,true);
            family=Choice("Font family",454,171,Widget.Families,Result.Family,i=>Result.Family=i);
            style=Choice("Font style",636,140,Widget.Styles,Result.Style,i=>Result.Style=i);
            scale=Number("Text size (%)",787,385,112,60,160,Result.Scale==0?100:Result.Scale,i=>Result.Scale=i);
            scale.Increment=5;
            var radius=Number("Corner radius (px)",454,452,151,0,480,Result.Radius??24,i=>Result.Radius=i);
            var border=Number("Border (px)",616,452,104,0,16,Result.Border,i=>Result.Border=i);
            var auto=new CheckBox { Text="Auto radius",Bounds=new Rectangle(746,447,150,32),Checked=!Result.Radius.HasValue };
            radius.Enabled=!auto.Checked;
            auto.CheckedChanged+=delegate {
                radius.Enabled=!auto.Checked;
                Result.Radius=auto.Checked?(int?)null:(int)radius.Value;
                UpdateDraft();
            };
            Controls.Add(auto);
            background=ColorChoice(454,"Fill color",()=>Result.Background,c=>Result.Background=c);
            ink=ColorChoice(606,"Text color",()=>Result.Foreground,c=>Result.Foreground=c);
            borderInk=ColorChoice(758,"Border color",()=>Result.BorderColor,c=>Result.BorderColor=c);
            Ui.Button(this,"Reset style",785,315,114,33,delegate {
                family.SelectedIndex=style.SelectedIndex=0;
                scale.Value=100;
                border.Value=0;
                auto.Checked=true;
                Result.Foreground=Result.Background=null;
                Result.BorderColor=0xff834d;
                UpdateDraft();
            });
        }

        NumericUpDown Dimension(string name,int x,int min,int value)
        {
            Ui.Label(this,name,x-3,357,111,23,14,true);
            var field = new NumericUpDown { Bounds=new Rectangle(x,385,108,30),Minimum=min,Maximum=960,
                Value=value,Increment=10,AccessibleName=name };
            Controls.Add(field);
            return field;
        }

        void Setup()
        {
            switching=true;
            string k=Result.Kind;
            bool photo=k=="photo", html=k=="html", paper=k=="text" || k=="note";
            content.Visible=html || paper;
            deadline.Visible=k=="countdown";
            choose.Visible=photo;
            values.Visible=k=="text" || html;
            photoInfo.Visible=!(html || paper || k=="countdown");
            caption.Text=photo ? "Picture" : html ? "Template" : paper ? "Content" : k=="countdown" ? "Target date" : "Design";
            content.Font=html ? new Font("Consolas",14,GraphicsUnit.Pixel) : Ui.Font(16);
            content.MaxLength=html ? 65536 : 500;
            content.Text=photo ? "" : Result.Content.Replace("\r\n","\n").Replace("\n","\r\n");
            theme.Visible=themeLabel.Visible=paper || photo;
            themeLabel.Text=photo ? "Image fit" : "Color";
            theme.Items.Clear();
            theme.Items.AddRange(photo ? new[]{"Fill & crop","Fit inside"} : Faces.Themes);
            theme.SelectedIndex=Result.Theme;
            help.Text=photo ? "Fill crops the edges to cover the frame. Fit shows the full image. Exported widgets include a copy of your photo." :
                html ? "Use main with h1, p or small. Inline styles accept hex colors, pixel sizes and font weight. Scripts and links are disabled." :
                k=="text" ? "Use Insert live value to add the time, date, calendar progress, memory usage or battery level at the cursor." :
                k=="note" ? "The preview shows how much text fits. Increase the height for longer notes." :
                k=="countdown" ? "Choose an event name and date. After the event the widget shows the days since it happened." :
                "Change width and height separately. Choose Position to place this widget on a display.";
            family.Enabled=style.Enabled=scale.Enabled=ink.Enabled=!photo;
            switching=false;
            UpdateDraft();
        }

        internal void LoadPhoto(string file)
        {
            Result.Content=WidgetStore.ReadPhoto(file);
            UpdateDraft();
        }

        void ChoosePhoto()
        {
            using (var file=new OpenFileDialog { Title="Choose a photo",Filter="Images|*.png;*.jpg;*.jpeg", RestoreDirectory=true })
            {
                if (file.ShowDialog(this)!=DialogResult.OK) return;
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
            if (switching) return;
            Result.Name=title.Text.Trim();
            Result.Width=(int)width.Value;
            Result.Height=(int)height.Value;
            Result.Theme=theme.SelectedIndex;
            if (Result.Kind=="countdown") Result.Content=deadline.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            else if (Result.Kind=="text" || Result.Kind=="note" || Result.Kind=="html")
                Result.Content=content.Text.Replace("\r\n","\n");
            bool picture=Result.Kind=="photo";
            photoInfo.Text=picture ? (Result.Content.Length==0 ? "Choose a local PNG or JPEG up to 20 MiB." :
                "Photo attached. A scaled copy is saved in your layout, so you can move the original.") : Result.Category;
            feedback.Text="";
            if (Result.Kind=="html")
            {
                try { var layout=Result.Template; }
                catch (Exception e) { feedback.Text=e.Message; }
            }
            background.Text=Swatch("Fill",Result.Background);
            ink.Text=Swatch("Text",Result.Foreground);
            borderInk.Text=Swatch("Edge",Result.BorderColor);
            preview.Design=Result.Bounds.Size;
            preview.Period=Result.Period;
            preview.Invalidate();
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
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
