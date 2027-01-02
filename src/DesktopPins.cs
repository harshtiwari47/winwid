using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace WinWid
{
    // Only WinWid-owned Hidden bits are reversible. Save the identity before changing
    // an attribute so that a restart can recover it without trusting an imported widget.
    internal sealed class DesktopPins : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct FileInfo
        {
            internal uint Attributes,CreatedLow,CreatedHigh,AccessLow,AccessHigh,WrittenLow,WrittenHigh;
            internal uint Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
        }
        [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
        [DllImport("kernel32")] static extern bool GetFileInformationByHandle(SafeFileHandle file,out FileInfo info);
        [DllImport("shell32",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern void SHChangeNotify(int change,uint flags,string path,IntPtr data);
        readonly string root,ledger;
        readonly Dictionary<string,string> owned=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

        internal DesktopPins(string desktop,string directory)
        {
            root=desktop;
            ledger=Path.Combine(directory,"desktop-pins.txt");
            if(string.IsNullOrEmpty(root) || !File.Exists(ledger)) return;
            foreach(string line in File.ReadAllLines(ledger)) {
                int split=line.IndexOf('\t');
                if(split!=24) continue;
                string path=line.Substring(split+1);
                if(OnDesktop(path)) owned[path]=line.Substring(0,split);
            }
        }

        bool OnDesktop(string path)
        {
            return !string.IsNullOrEmpty(root) && !string.IsNullOrEmpty(path) &&
                path.IndexOfAny(Path.GetInvalidPathChars())<0 &&
                string.Equals(Path.GetDirectoryName(path),root,StringComparison.OrdinalIgnoreCase) &&
                Path.GetFileName(path).IndexOf(':')<0 && Path.GetFileName(path)!="." && Path.GetFileName(path)!="..";
        }
        static string Identity(string path)
        {
            using(var file=CreateFile(path,0,7,IntPtr.Zero,3,0x02200000,IntPtr.Zero)) {
                FileInfo info;
                if(file.IsInvalid || !GetFileInformationByHandle(file,out info) ||
                    (info.IndexHigh==0 && info.IndexLow==0) || (info.Attributes&0x404)!=0) return null;
                return info.Volume.ToString("X8")+info.IndexHigh.ToString("X8")+info.IndexLow.ToString("X8");
            }
        }
        void Record()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ledger));
            string temp=ledger+".new";
            File.WriteAllLines(temp,owned.Select(pair=>pair.Value+"\t"+pair.Key));
            if(File.Exists(ledger)) File.Replace(temp,ledger,null);
            else File.Move(temp,ledger);
        }
        static void SetHidden(string path,bool hide)
        {
            var attrs=File.GetAttributes(path);
            if(((attrs&FileAttributes.Hidden)!=0)==hide) return;
            attrs&=~FileAttributes.Normal;
            attrs=hide?attrs|FileAttributes.Hidden:attrs&~FileAttributes.Hidden;
            File.SetAttributes(path,attrs==0?FileAttributes.Normal:attrs);
            SHChangeNotify(0x800,0x2005,path,IntPtr.Zero);
            SHChangeNotify(0x1000,0x2005,Path.GetDirectoryName(path),IntPtr.Zero);
        }
        void Restore(string path)
        {
            string id;
            if(!owned.TryGetValue(path,out id)) return;
            string current=Identity(path);
            if(current==id) SetHidden(path,false);
            else if(current==null && (Directory.Exists(path) || File.Exists(path))) return;
            owned.Remove(path);
            Record();
        }
        void Hide(string path)
        {
            string id=Identity(path);
            if(id==null) return;
            string previous;
            if(owned.TryGetValue(path,out previous) && previous==id) {
                SetHidden(path,true);
                return;
            }
            if((File.GetAttributes(path)&FileAttributes.Hidden)!=0) return;
            owned[path]=id;
            try {Record();}
            catch {owned.Remove(path);throw;}
            SetHidden(path,true);
        }
        internal bool Sync(IEnumerable<Widget> items)
        {
            if(string.IsNullOrEmpty(root)) return true;
            bool success=true;
            var wanted=new HashSet<string>(items.Where(w=>w.Kind=="folder")
                .SelectMany(w=>FilePins.Paths(w.Content)).Where(OnDesktop),StringComparer.OrdinalIgnoreCase);
            foreach(string path in owned.Keys.Concat(wanted).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()) {
                try {
                    if(wanted.Contains(path)) Hide(path);
                    else Restore(path);
                } catch(IOException) {success=false;}
                catch(UnauthorizedAccessException) {success=false;}
            }
            return success;
        }
        // Explorer copies Hidden along with the source file. Restore the source for
        // the duration of a drag, then re-evaluate all pins even on cancellation.
        internal void Transfer(string path,Action drag,Func<IEnumerable<Widget>> current)
        {
            if(!owned.ContainsKey(path)) {drag();return;}
            try {Restore(path);drag();}
            finally {Sync(current());}
        }
        public void Dispose() {Sync(new Widget[0]);}
    }
}
