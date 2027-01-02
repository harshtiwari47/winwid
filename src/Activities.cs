using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed partial class Widget
    {
        string galleryData;
        string[] photos;
        internal string[] Slides {
            get {
                if(galleryData!=Content || photos==null) {
                    galleryData=Content;
                    photos=Content.Length==0?new string[0]:Content.Split(new[]{'\n'},11);
                }
                return photos;
            }
        }
        internal DateTime SlideStart;
        internal long SlideIndex(DateTime now)
        {
            if(SlideStart==default(DateTime) || now<SlideStart) SlideStart=now;
            return (now-SlideStart).Ticks/TimeSpan.TicksPerSecond/Math.Max(5,Interval);
        }

        [DllImport("kernel32")] internal static extern long GetTickCount64();
        internal const int Focus=1500000, Cycle=1800000;
        internal bool Classic { get {return FocusMinutes==0 && BreakMinutes==0 && LongMinutes==0 && Rounds==0;} }
        internal int Work {get{return Classic?Focus:FocusMinutes*60000;}}
        internal int Pair {get{return Classic?Cycle:Work+BreakMinutes*60000;}}
        internal int CycleLength {get{return Classic?Cycle:Pair*(Rounds-1)+Work+LongMinutes*60000;}}
        internal int RoundAt(long time) { return Classic?0:Math.Min(Rounds-1,(int)(time/Pair)); }
        internal long PhaseTime(long time) { return time-RoundAt(time)*Pair; }
        internal int RestLength(long time) {return Classic?300000:(RoundAt(time)==Rounds-1?LongMinutes:BreakMinutes)*60000;}
        internal static long UnixNow {get{return DateTimeOffset.UtcNow.ToUnixTimeSeconds();}}
        internal void PersonalAction(int index) {
            if(Kind=="pet") { if(index==0) FedAt=UnixNow; return; }
            if(index==1) Theme=1-Theme;
            else Count=Math.Max(50,Math.Min(90,Count+(index==0?-1:1)));
        }
        long started;
        internal bool CompactFocus {get{return Kind=="pomodoro" && Variant>=3 && Height*10<Width*7;}}
        internal bool TimerFace { get {return Kind=="stopwatch" || Kind=="pomodoro";} }
        internal bool Running { get {return started!=0;} }
        internal long ReadTime(long now) {
            long ms=Elapsed+(Running?Math.Max(0,now-started):0);
            return Kind=="pomodoro"?ms%CycleLength:Math.Min(359999999,ms);
        }
        internal void TickTimer(long now)
        {
            if(!Running) return;
            Elapsed=ReadTime(now);
            started=Kind=="stopwatch" && Elapsed==359999999 ? 0 : now;
        }
        internal void TimerAction(int index,long now)
        {
            TickTimer(now);
            if(index==0) { started=Elapsed=Lap=0; }
            else if(index==1) started=Running?0:now;
            else if(Kind=="pomodoro") {
                long offset=PhaseTime(Elapsed);
                Elapsed=(Elapsed-offset+(offset<Work?Work:Work+RestLength(Elapsed)))%CycleLength;
            }
            else Lap=Elapsed;
        }
        internal static string Duration(long seconds) {
            return (seconds>=3600?(seconds/3600).ToString("00")+":":"")+
                (seconds/60%60).ToString("00")+":"+(seconds%60).ToString("00");
        }
        internal static string SplitTime(long ms) { return Duration(ms/1000)+"."+(ms%1000/10).ToString("00"); }
        internal int NotePage;
        internal int LastNotePage { get { return Math.Max(0,Lines.Length-1)/Faces.Rows(this); } }
        internal int NoteStart { get { return Math.Min(NotePage,LastNotePage)*Faces.Rows(this); } }
        string noteSource;
        string[] noteLines;
        internal string[] Lines {
            get {
                if(noteLines==null || noteSource!=Content) {
                    noteLines=Content.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
                        .Where(s=>!string.IsNullOrWhiteSpace(s)).ToArray();
                    noteSource=Content;
                }
                return noteLines;
            }
        }
        internal string[] Actions {
            get {
                if(Kind=="controls") return new[]{"Wi-Fi","Bluetooth","Do not disturb…","Settings…","Power & battery…"};
                if(Kind=="charge") return new[]{"Power & battery…"};
                if(Kind=="note") return new[]{"Manage items…"};
                if(Kind=="pet") return new[]{"Log meal"};
                if(Kind=="room") return new[]{"Cooler",Theme==0?"Show Celsius":"Show Fahrenheit","Warmer"};
                if(TimerFace) return new[]{"Reset",Running?"Pause":"Start",Kind=="pomodoro"?"Skip":"Lap"};
                if(Kind=="media") return new[]{"Previous track",Playback.Info[0]=="playing"?"Pause":"Play","Next track"};
                return new[]{"Subtract one","Reset","Add one"};
            }
        }
    }

    internal sealed class NoteItems : Form
    {
        readonly ListBox list;
        readonly TextBox entry;
        readonly CheckBox done;
        readonly ActionButton remove;
        readonly Widget draft;
        readonly Label warning;
        internal NoteItems(Widget note,int selected)
        {
            draft=note;
            Text="WinWid   •   "+note.Name;
            BackColor=Color.White;
            Font=Ui.Font(15);
            ClientSize=new Size(555,403);
            FormBorderStyle=FormBorderStyle.FixedDialog;
            StartPosition=FormStartPosition.CenterScreen;
            MaximizeBox=MinimizeBox=false;
            Ui.Label(this,"Note items",26,14,300,44,23,true);
            Ui.Button(this,"New item",404,18,126,36,delegate {list.ClearSelected(); LoadEntry();}).Glyph="plus";
            list=new ListBox { Bounds=new Rectangle(26,67,504,145),IntegralHeight=false,HorizontalScrollbar=true,
                BorderStyle=BorderStyle.FixedSingle,AccessibleName="Note items",Font=Ui.Font(17) };
            list.Items.AddRange(note.Lines);
            entry=new TextBox { Bounds=new Rectangle(26,229,504,34),MaxLength=500,AccessibleName="Item text" };
            done=new CheckBox {Text="Completed",Bounds=new Rectangle(26,266,190,31)};
            Controls.AddRange(new Control[]{list,entry,done});
            warning=Ui.Label(this,"Select an item to edit it or add a new one.",26,299,504,27,13);
            warning.ForeColor=Ui.Muted;
            remove=Ui.Button(this,"Delete",26,341,98,40,delegate{Commit(true);});
            CancelButton=Ui.Button(this,"Cancel",288,341,103,40,delegate{DialogResult=DialogResult.Cancel;});
            var save=Ui.Button(this,"Save item",402,341,128,40,delegate{Commit(false);});
            save.Filled=true;
            AcceptButton=save;
            list.SelectedIndexChanged+=delegate {LoadEntry();};
            list.SelectedIndex=selected;
            LoadEntry();
            Shown+=delegate{entry.Focus();};
        }

        void LoadEntry()
        {
            string text=(string)list.SelectedItem??"";
            done.Checked=text.StartsWith("✓ ",StringComparison.Ordinal);
            entry.Text=done.Checked?text.Substring(2):text;
            remove.Enabled=list.SelectedIndex>=0;
            entry.Focus();
        }

        void Commit(bool delete)
        {
            int i=list.SelectedIndex;
            var lines=draft.Lines.ToList();
            if(delete && i>=0) lines.RemoveAt(i);
            else {
                string value=entry.Text.Trim();
                if(value.Length==0){warning.Text="Enter item text first.";return;}
                if(done.Checked) value="✓ "+value;
                if(i<0) {lines.Insert(0,value);i=0;} else lines[i]=value;
            }
            var updated=string.Join("\n",lines);
            if(updated.Length>500){warning.Text="Shorten your note to 500 characters.";return;}
            draft.Content=updated;
            draft.NotePage=Math.Min(draft.LastNotePage,i/Faces.Rows(draft));
            try { draft.Validate(); DialogResult=DialogResult.OK; }
            catch(Exception e) {warning.Text=e.Message;}
        }
    }
}
