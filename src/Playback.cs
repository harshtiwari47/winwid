using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace WinWid
{
    internal static class Playback
    {
        internal static string[] Info={"idle","Nothing playing","Start music in a player","000"};
        internal static event Action Changed;
        internal static long ScrollStart=Widget.GetTickCount64();
        internal static System.Drawing.Bitmap Artwork;
        static string coverKey;
        static bool wantCover;
        static void RefreshArt(SynchronizationContext ui)
        {
            string key=Info[0]=="idle"?null:Info[1]+"\n"+Info[2];
            if(key==coverKey) return;
            coverKey=null;
            if(Artwork!=null) { Artwork.Dispose(); Artwork=null; }
            if(!wantCover || key==null) return;
            coverKey=key;
            ThreadPool.QueueUserWorkItem(delegate {
                System.Drawing.Bitmap frame=null;
                try {
                    var result=Engine.Media(5);
                    if(result.Length==3 && result[0]+"\n"+result[1]==key && result[2].Length!=0) frame=Engine.Decode(result[2]);
                } catch(System.IO.InvalidDataException) { return; }
                if(frame==null) return;
                ui.Post(delegate {
                    if(key!=coverKey) {frame.Dispose();return;}
                    if(Artwork!=null) Artwork.Dispose();
                    Artwork=frame;
                    if(Changed!=null) Changed();
                },null);
            });
        }
        internal static Func<byte,string[]> Request=Engine.Media;
        static readonly Queue<byte> requests=new Queue<byte>();
        static bool busy;
        static long next;
        internal static bool Available(int i) { return Info[0]!="idle" && Info[3][i]=='1'; }
        internal static byte Command(int index)
        {
            if(!Available(index)) return 0;
            return (byte)(index==1 && Info[0]=="playing"?4:index+1);
        }

        // Serialize IPC on a worker, but keep the command queue and all state
        // visible to the renderer on the UI thread. Never drop a tap during a poll.
        internal static void Update(byte command=0,bool cover=false)
        {
            wantCover|=cover;
            if(command==0 && (busy || DateTime.UtcNow.Ticks<next)) return;
            if(requests.Count>=12) return;
            requests.Enqueue(command);
            if(!busy) Run(SynchronizationContext.Current);
        }
        static void Run(SynchronizationContext ui)
        {
            busy=true;
            byte command=requests.Dequeue();
            next=DateTime.UtcNow.AddMilliseconds(850).Ticks;
            ThreadPool.QueueUserWorkItem(delegate {
                string[] data;
                try { data=Request(command); }
                catch(System.IO.InvalidDataException) { data=new[]{"idle","Media unavailable","Check your player","000"}; }
                ui.Post(delegate {
                    bool changed=!Info.SequenceEqual(data);
                    if(Info[1]!=data[1] || Info[2]!=data[2]) ScrollStart=Widget.GetTickCount64();
                    if(changed) Info=data;
                    RefreshArt(ui);
                    wantCover=false;
                    if(requests.Count!=0) Run(ui);
                    else {
                        busy=false;
                        // Some players report their old state on command completion.
                        if(command!=0) {
                            var retry=new System.Windows.Forms.Timer { Interval=145 };
                            retry.Tick+=delegate { retry.Dispose(); next=0; Update(); };
                            retry.Start();
                        }
                    }
                    if(changed && Changed!=null) Changed();
                },null);
            });
        }
    }
}
