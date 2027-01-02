using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace WinWid
{
    // Keep non-delete-sharing handles on every ancestor during local I/O. Inspect
    // the object opened with OPEN_REPARSE_POINT, never a dereferenced target.
    internal sealed class LocalFiles : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct Info {
            internal uint Attributes,CreatedLow,CreatedHigh,AccessLow,AccessHigh,WrittenLow,WrittenHigh;
            internal uint Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
        }
        [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
        [DllImport("kernel32",SetLastError=true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle file,out Info info);
        [DllImport("kernel32",SetLastError=true)]
        static extern bool SetFileInformationByHandle(SafeFileHandle file,int kind,byte[] data,int bytes);
        readonly List<SafeFileHandle> parents=new List<SafeFileHandle>();
        internal readonly string Full;
        static IOException Failure(int code) {return new IOException(new Win32Exception(code).Message,unchecked((int)0x80070000)|code);}
        internal LocalFiles(string path,bool create=false)
        {
            Full=Path.GetFullPath(path);
            if(Full.StartsWith(@"\\") || Full.IndexOf(':',2)>=0 ||
                new DriveInfo(Path.GetPathRoot(Full)).DriveType==DriveType.Network)
                throw new IOException("Choose a local file.");
            var stack=new Stack<string>();
            for(var d=Path.GetDirectoryName(Full);d!=null && d.Length>3;d=Path.GetDirectoryName(d)) stack.Push(d);
            try {
                while(stack.Count!=0) {
                    string parent=stack.Pop();
                    if(create && !Directory.Exists(parent)) Directory.CreateDirectory(parent);
                    Info info;
                    parents.Add(Open(parent,0,3,false,out info));
                    if((info.Attributes&16)==0) throw new IOException("Expected a folder.");
                }
            } catch {Dispose();throw;}
        }
        static SafeFileHandle Open(string path,uint access,uint share,bool optional,out Info info)
        {
            info=new Info();
            var h=CreateFile(path,access,share,IntPtr.Zero,3,0x02200000,IntPtr.Zero);
            if(h.IsInvalid) {
                int code=Marshal.GetLastWin32Error();
                h.Dispose();
                if(optional && (code==2 || code==3)) return null;
                throw Failure(code);
            }
            if(!GetFileInformationByHandle(h,out info) || (info.Attributes&1024)!=0) {
                h.Dispose();
                throw new IOException("Cannot use a link, junction or unverified path.");
            }
            return h;
        }
        internal SafeFileHandle Leaf(uint access,bool optional,out Info info)
        {
            return Open(Full,access,access==0x80000000?1u:3u,optional,out info);
        }
        internal static bool Available(string path)
        {
            using(var local=new LocalFiles(path)) {
                Info info;
                using(var h=local.Leaf(0,true,out info)) return h!=null;
            }
        }
        internal static FileStream Read(string path)
        {
            using(var local=new LocalFiles(path)) {
                Info info;
                var handle=local.Leaf(0x80000000,false,out info);
                try {
                    if((info.Attributes&16)!=0) throw new IOException("Choose a regular file.");
                    return new FileStream(handle,FileAccess.Read);
                } catch {handle.Dispose();throw;}
            }
        }
        static void Rename(SafeFileHandle file,string destination)
        {
            // FILE_RENAME_INFO has an aligned, null RootDirectory HANDLE followed
            // by a byte count and a UTF-16 file name. Keep the source open exclusively.
            byte[] name=System.Text.Encoding.Unicode.GetBytes(destination);
            int lengthOffset=IntPtr.Size*2;
            var data=new byte[lengthOffset+4+name.Length+2];
            data[0]=1; // ReplaceIfExists
            BitConverter.GetBytes(name.Length).CopyTo(data,lengthOffset);
            name.CopyTo(data,lengthOffset+4);
            for(int n=0;;n++) {
                if(SetFileInformationByHandle(file,3,data,data.Length)) return;
                int code=Marshal.GetLastWin32Error();
                if(n>=3 || code!=32) throw Failure(code);
                System.Threading.Thread.Sleep(15<<n);
            }
        }
        internal static void Write(string path,Action<FileStream> write)
        {
            using(var local=new LocalFiles(path,true)) {
                string temp=Path.Combine(Path.GetDirectoryName(local.Full),Guid.NewGuid().ToString("N")+".tmp");
                // GENERIC_WRITE | DELETE and CREATE_NEW. Never reopen or unlink a
                // temporary file by name after handing it to the serializer.
                using(var file=CreateFile(temp,0x40010000,0,IntPtr.Zero,1,0x80,IntPtr.Zero)) {
                    if(file.IsInvalid) throw Failure(Marshal.GetLastWin32Error());
                    FileStream stream=null;
                    try {
                        stream=new FileStream(file,FileAccess.Write);
                        write(stream);
                        stream.Flush(true);
                        Info info;
                        using(var target=local.Leaf(0,true,out info))
                            if(target!=null && ((info.Attributes&16)!=0 || info.Links!=1))
                                throw new IOException("Expected an unlinked regular file.");
                        Rename(file,local.Full);
                    } catch {
                        if(!file.IsClosed && !SetFileInformationByHandle(file,4,new byte[]{1},1))
                            System.Diagnostics.Trace.WriteLine("WinWid could not discard a temporary file.");
                        throw;
                    } finally {if(stream!=null) stream.Dispose();}
                }
            }
        }
        internal static void Protect(string directory)
        {
            // Apply the ACL only to our own private Data folder, never an export destination.
            using(var guard=new LocalFiles(Path.Combine(directory,"widgets.json"),true))
            using(var identity=WindowsIdentity.GetCurrent()) {
                var acl=new DirectorySecurity();
                acl.SetAccessRuleProtection(true,false);
                foreach(var sid in new[]{identity.User,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),
                    new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null)})
                    acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,
                        InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
                Directory.SetAccessControl(directory,acl);
            }
        }
        public void Dispose() {foreach(var parent in parents) parent.Dispose(); parents.Clear();}
    }
}
