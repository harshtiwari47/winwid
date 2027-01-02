using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Runtime.InteropServices;
using System.Text;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
namespace WinWid
{
    [DataContract] internal class NativeLine
    {
        [DataMember] public string text { get; set; }
        [DataMember] public string color { get; set; }
        [DataMember] public int size { get; set; }
        [DataMember] public bool bold { get; set; }
    }
    [DataContract] internal class NativeLayout
    {
        [DataMember] public string background { get; set; }
        [DataMember] public int radius { get; set; }
        [DataMember] public NativeLine[] lines { get; set; }
    }

    internal static class Engine
    {
        internal const string Library = "winwid_engine.dll";
        [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr LoadLibraryEx(string file,IntPtr reserved,uint flags);
        static Engine()
        {
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Library);
            using(var file=LocalFiles.Read(path)) {
                Verify(file);
                // Hold the verified file against write/rename until Windows maps it.
                // Only system dependencies may be searched. Keep the module for process lifetime.
                if(LoadLibraryEx(path,IntPtr.Zero,0x800)==IntPtr.Zero)
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
        }
        internal static void EnsureLoaded() {}
        internal static void Verify(Stream file)
        {
            using(var hash=System.Security.Cryptography.SHA256.Create())
            using(var reader=new StreamReader(typeof(Engine).Assembly.GetManifestResourceStream("WinWid.engine.sha256")))
                if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!=reader.ReadToEnd().Trim())
                    throw new InvalidDataException("WinWid engine integrity check failed. Reinstall the application.");
        }
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern int winwid_call(int op, byte[] input, UIntPtr length, long local, int offset,
            out IntPtr output, out UIntPtr size);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern void winwid_free(IntPtr data, UIntPtr size);
        static readonly Encoding Utf8 = new UTF8Encoding(false,true);
        static byte[] Call(int op, byte[] input, DateTime now = default(DateTime))
        {
            IntPtr output;
            UIntPtr size;
            long seconds = now.Ticks / TimeSpan.TicksPerSecond - 62135596800L;
            int offset = op == 1 ? (int)TimeZoneInfo.Local.GetUtcOffset(now).TotalMinutes : 0;
            int result = winwid_call(op,input,(UIntPtr)input.Length,seconds,offset,out output,out size);
            if (result < 0) throw new InvalidDataException("Input exceeds size limit.");
            try
            {
                if(output==IntPtr.Zero || size.ToUInt64()>64UL*1024*1024)
                    throw new InvalidDataException("Invalid engine result.");
                byte[] data = new byte[checked((int)size.ToUInt64())];
                Marshal.Copy(output,data,0,data.Length);
                if (result != 0) throw new InvalidDataException(Utf8.GetString(data));
                return data;
            }
            finally { winwid_free(output,size); }
        }

        internal static string Expand(string text, DateTime now)
        {
            return Utf8.GetString(Call(1,Utf8.GetBytes(text),now));
        }
        internal static string[] Tokens() { return Utf8.GetString(Call(2,new byte[0])).Split(' '); }
        internal static int Period(string source) { return BitConverter.ToInt32(Call(3,Utf8.GetBytes(source)),0); }
        internal static byte[] Radios(params byte[] request) {return Call(12,request);}
        internal static string WifiName() {return Utf8.GetString(Call(13,new byte[0]));}
        internal static string[] Media(byte command) { return Utf8.GetString(Call(9,new[]{command})).Split('\n'); }
        internal static NativeLayout Layout(string input)
        {
            return FromNative<NativeLayout>(Call(4,Utf8.GetBytes(input)));
        }
        internal static string ImportGif(byte[] bytes) { return Utf8.GetString(Call(10,bytes)); }
        internal static byte[] GifFrames(string data) { return Call(11,Utf8.GetBytes(data)); }
        internal static string Photo(byte[] bytes) { return Utf8.GetString(Call(5,bytes)); }
        internal static Bitmap Decode(string data)
        {
            byte[] image = Call(6,Utf8.GetBytes(data));
            if(image.Length<8) throw new InvalidDataException("Truncated image.");
            int width = BitConverter.ToInt32(image,0), height = BitConverter.ToInt32(image,4);
            if (width < 1 || width > 1536 || height < 1 || height > 1536 || image.Length != 8 + width*height*4)
                throw new InvalidDataException("Invalid image dimensions.");
            var frame = new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            try {
            var bits = frame.LockBits(new Rectangle(Point.Empty,frame.Size), ImageLockMode.WriteOnly,frame.PixelFormat);
            try { Marshal.Copy(image,8,bits.Scan0,image.Length-8); }
            finally { frame.UnlockBits(bits); }
            return frame;
            } catch {frame.Dispose();throw;}
        }

        // Only canonical, schema-checked JSON produced by Rust reaches the managed serializer.
        static T FromNative<T>(byte[] json)
        {
            using (var stream = new MemoryStream(json))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
        }
        internal static Widget Package(byte[] data) { return FromNative<Widget>(Call(7,data)); }
        internal static Workspace Workspace(byte[] data) { return FromNative<Workspace>(Call(8,data)); }
    }
}
