using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinWid
{
    // Ask the item's shell folder for the same classic context menu Explorer uses.
    // The owner forwards menu messages while shell extensions populate submenus.
    internal sealed class ExplorerMenu : IDisposable
    {
        [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellFolder
        {
            void ParseDisplayName();
            void EnumObjects();
            void BindToObject();
            void BindToStorage();
            void CompareIDs();
            void CreateViewObject();
            void GetAttributesOf();
            void GetUIObjectOf(IntPtr owner,uint count,ref IntPtr child,ref Guid iid,IntPtr reserved,
                [MarshalAs(UnmanagedType.Interface)] out IContextMenu menu);
        }
        [ComImport, Guid("000214E4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IContextMenu
        {
            [PreserveSig] int QueryContextMenu(IntPtr menu,uint index,uint first,uint last,uint flags);
            void InvokeCommand(ref Command command);
            void GetCommandString();
        }
        [ComImport, Guid("000214F4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IContextMenu2
        {
            void QueryContextMenu();
            void InvokeCommand();
            void GetCommandString();
            [PreserveSig] int HandleMenuMsg(uint msg,IntPtr w,IntPtr l);
        }
        [ComImport, Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IContextMenu3
        {
            void QueryContextMenu();
            void InvokeCommand();
            void GetCommandString();
            void HandleMenuMsg();
            [PreserveSig] int HandleMenuMsg2(uint msg,IntPtr w,IntPtr l,out IntPtr result);
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Command
        {
            internal int Size,Mask;
            internal IntPtr Owner,Verb,Parameters,Directory;
            internal int Show,HotKey;
            internal IntPtr Icon;
        }
        [DllImport("shell32",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int SHParseDisplayName(string path,IntPtr ctx,out IntPtr pidl,uint attrs,IntPtr result);
        [DllImport("shell32")] static extern int SHBindToParent(IntPtr pidl,ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IShellFolder folder,out IntPtr child);
        [DllImport("user32")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32")] static extern bool DestroyMenu(IntPtr menu);
        [DllImport("user32")] static extern int TrackPopupMenuEx(IntPtr menu,uint flags,int x,int y,IntPtr owner,IntPtr parameters);
        [DllImport("user32")] static extern int GetMenuItemCount(IntPtr menu);
        [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr window);
        IntPtr pidl,menu;
        IShellFolder folder;
        IContextMenu context;
        readonly IntPtr owner;
        internal int Count {get{return GetMenuItemCount(menu);}}

        internal ExplorerMenu(IntPtr window,string path)
        {
            FilePins.Require(path);
            owner=window;
            try {
                Marshal.ThrowExceptionForHR(SHParseDisplayName(path,IntPtr.Zero,out pidl,0,IntPtr.Zero));
                IntPtr child;
                var iid=typeof(IShellFolder).GUID;
                Marshal.ThrowExceptionForHR(SHBindToParent(pidl,ref iid,out folder,out child));
                iid=typeof(IContextMenu).GUID;
                folder.GetUIObjectOf(owner,1,ref child,ref iid,IntPtr.Zero,out context);
                menu=CreatePopupMenu();
                if(menu==IntPtr.Zero) throw new InvalidOperationException("Windows could not create the file menu.");
                Marshal.ThrowExceptionForHR(context.QueryContextMenu(menu,0,1,0x7fff,0));
            } catch {Dispose();throw;}
        }
        internal bool Forward(ref Message m)
        {
            if(m.Msg!=0x117 && m.Msg!=0x2b && m.Msg!=0x2c && m.Msg!=0x120) return false;
            var third=context as IContextMenu3;
            if(third!=null) {
                IntPtr result;
                if(third.HandleMenuMsg2((uint)m.Msg,m.WParam,m.LParam,out result)!=0) return false;
                m.Result=result;
                return true;
            }
            var second=context as IContextMenu2;
            return second!=null && m.Msg!=0x120 && second.HandleMenuMsg((uint)m.Msg,m.WParam,m.LParam)==0;
        }
        internal void Show(Point screen,Action<Action> invoke)
        {
            SetForegroundWindow(owner);
            int id=TrackPopupMenuEx(menu,0x102,screen.X,screen.Y,owner,IntPtr.Zero);
            if(id<1 || id>0x7fff) return;
            var command=new Command {Size=Marshal.SizeOf(typeof(Command)),Owner=owner,Verb=(IntPtr)(id-1),Show=1};
            invoke(delegate {context.InvokeCommand(ref command);});
        }
        public void Dispose()
        {
            if(menu!=IntPtr.Zero) DestroyMenu(menu);
            if(context!=null) Marshal.ReleaseComObject(context);
            if(folder!=null) Marshal.ReleaseComObject(folder);
            if(pidl!=IntPtr.Zero) Marshal.FreeCoTaskMem(pidl);
            context=null;
            folder=null;
            menu=pidl=IntPtr.Zero;
        }
    }
}
