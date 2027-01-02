using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace WinWid
{
    // Journal an identity before hiding it. Restoration uses that same file handle
    // for the identity check and attribute write, never a second lookup by name.
    internal sealed class DesktopPins : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Basic {internal long Created,Access,Modified,Changed;internal uint Attributes;}
        [DllImport("kernel32",SetLastError=true)]
        static extern bool SetFileInformationByHandle(SafeFileHandle file,int kind,ref Basic basic,int bytes);
        [DllImport("shell32",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern void SHChangeNotify(int change,uint flags,string path,IntPtr data);
        readonly string root,ledger;
        readonly Dictionary<string,string> owned=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

        internal DesktopPins(string desktop,string directory)
        {
            root=desktop;
            ledger=Path.Combine(directory,"desktop-pins.txt");
        }
        void Read()
        {
            owned.Clear();
            if(!File.Exists(ledger)) return;
            var bytes=WidgetStore.ReadBytes(ledger,1024*1024);
            var text=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');
            foreach(string line in text.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)) {
                int split=line.IndexOf('\t');
                if(split!=24 || !line.Take(24).All(Uri.IsHexDigit)) throw new IOException("Invalid pin journal.");
                string path=line.Substring(split+1);
                if(OnDesktop(path)) owned[path]=line.Substring(0,split);
            }
        }
        bool OnDesktop(string path)
        {
            return !string.IsNullOrEmpty(root) && FilePins.ValidPath(path) &&
                string.Equals(Path.GetDirectoryName(path),root,StringComparison.OrdinalIgnoreCase);
        }
        void Record()
        {
            var data=Encoding.UTF8.GetBytes(string.Join("\r\n",owned.Select(p=>p.Value+"\t"+p.Key)));
            if(data.Length>1024*1024) throw new IOException("Pin journal is full.");
            LocalFiles.Write(ledger,s=>s.Write(data,0,data.Length));
        }
        void Apply(string path,bool hide)
        {
            string previous;
            bool ours=owned.TryGetValue(path,out previous);
            if(!hide && !ours) return;
            using(var local=new LocalFiles(path)) {
                LocalFiles.Info info;
                using(var file=local.Leaf(0x180,true,out info)) {
                    if(file==null) return; // Retain the record during temporary unavailability.
                    if((info.IndexHigh==0 && info.IndexLow==0) || (info.Attributes&0x404)!=0 ||
                        ((info.Attributes&16)==0 && info.Links!=1)) return;
                    string id=info.Volume.ToString("X8")+info.IndexHigh.ToString("X8")+info.IndexLow.ToString("X8");
                    bool hidden=(info.Attributes&2)!=0;
                    if(ours && previous!=id) {
                        owned.Remove(path);
                        Record();
                        return;
                    }
                    if(hide && !ours) {
                        if(hidden) return;
                        owned[path]=id;
                        Record();
                    }
                    if(hidden!=hide) {
                        uint flags=info.Attributes&~0x82u;
                        if(hide) flags|=2;
                        var basic=new Basic{Attributes=flags==0?128:flags};
                        if(!SetFileInformationByHandle(file,0,ref basic,Marshal.SizeOf(typeof(Basic))))
                            throw new IOException("Windows could not update a pinned item.",Marshal.GetExceptionForHR(Marshal.GetHRForLastWin32Error()));
                        SHChangeNotify(0x800,0x2005,path,IntPtr.Zero);
                        SHChangeNotify(0x1000,0x2005,root,IntPtr.Zero);
                    }
                    if(!hide) {owned.Remove(path); Record();}
                }
            }
        }
        void Locked(Action action)
        {
            using(var identity=System.Security.Principal.WindowsIdentity.GetCurrent())
            using(var gate=new Mutex(false,@"Global\WinWid.Pins."+identity.User.Value)) {
                try {if(!gate.WaitOne(1500)) throw new IOException("Pin recovery is busy.");}
                catch(AbandonedMutexException) { /* Recover the last atomic record below. */ }
                try {Read();action();} finally {gate.ReleaseMutex();}
            }
        }
        internal bool Sync(IEnumerable<Widget> items)
        {
            if(string.IsNullOrEmpty(root)) return true;
            bool success=true;
            var wanted=new HashSet<string>(items.Where(w=>w.Kind=="folder")
                .SelectMany(w=>FilePins.Paths(w.Content)).Where(OnDesktop),StringComparer.OrdinalIgnoreCase);
            try {
                Locked(delegate {
                    foreach(string path in owned.Keys.Union(wanted,StringComparer.OrdinalIgnoreCase).ToArray()) {
                        try {Apply(path,wanted.Contains(path));}
                        catch(Exception ex) {Diagnostics.Warn("pin attributes",ex);success=false;}
                    }
                });
            } catch(Exception ex) {Diagnostics.Warn("pin recovery",ex);return false;}
            return success;
        }
        internal void Transfer(string path,Action drag,Func<IEnumerable<Widget>> current)
        {
            if(!OnDesktop(path)) {drag();return;}
            try { Locked(()=>Apply(path,false)); drag(); }
            finally {Sync(current());}
        }
        public void Dispose() {Sync(new Widget[0]);}
    }
}
