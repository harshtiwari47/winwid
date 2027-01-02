using System;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

namespace WinWid
{
    internal static class Bench
    {
        static void Measure(string name,int n,Action action)
        {
            action();
            var trials=new double[5];
            for(int i=0;i<trials.Length;i++) {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                var watch=Stopwatch.StartNew();
                for(int j=0;j<n;j++) action();
                trials[i]=watch.Elapsed.TotalMilliseconds;
            }
            Array.Sort(trials);
            Console.WriteLine("{0} x{1}: {2:F2} ms median",name,n,trials[2]);
        }
        [STAThread] static void Main()
        {
            var screen=Screen.PrimaryScreen.WorkingArea;
            Console.WriteLine(screen);
            var crowded=Enumerable.Range(0,19).Select(i=>new Widget("clock","Clock"){
                Bounds=new Rectangle(screen.X+i%5*screen.Width/5,screen.Y+i/5*screen.Height/4,960,700)
            }).ToArray();
            Measure("OpenSpot crowded",20,()=>Widget.OpenSpot(crowded,new Size(360,180)));
            var note=new Widget("note","Today",string.Join("\n",Enumerable.Repeat("Some text",40)),1);
            Measure("Note row layout",2000,()=>Faces.NoteBox(note,note.Bounds.Size,2));
            var sample=Widget.Gallery().First(w=>w.IsSticker && w.Content.Length!=0);
            using(var bytes=new System.IO.MemoryStream()) {
                new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Widget)).WriteObject(bytes,sample);
                var package=bytes.ToArray();
                Measure("Built-in sticker validation",5,()=>Engine.Package(package));
            }
            var cpu=new Widget("cpu","CPU");
            Measure("CPU frame",60,()=>{using(var frame=Faces.Render(cpu,cpu.Bounds.Size,DateTime.Now,false)) {}});
            var clock=new Widget("clock","Clock");
            Measure("Clock frame",60,()=>{using(var frame=Faces.Render(clock,clock.Bounds.Size,DateTime.Now,false)) {}});
        }
    }
}
