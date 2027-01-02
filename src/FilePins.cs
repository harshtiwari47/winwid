using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace WinWid
{
    internal static class FilePins
    {
        internal const int Limit=48;
        internal static string[] Paths(string content)
        {
            return string.IsNullOrEmpty(content)?new string[0]:content.Split('\n');
        }
        static bool ValidPath(string path)
        {
            if(string.IsNullOrEmpty(path) || path.Length<4 || path.Length>259 ||
                !((path[0]>='A' && path[0]<='Z') || (path[0]>='a' && path[0]<='z')) ||
                path[1]!=':' || path[2]!='\\' || path.IndexOf(':',2)>=0 ||
                path.IndexOfAny(new[]{'/','"','*','?','<','>','|'})>=0 ||
                path.Any(c=>char.IsControl(c) || Widget.Bidi(c))) return false;
            foreach(var part in path.Substring(3).Split('\\')) {
                if(part.Length==0 || part.EndsWith(".") || part.EndsWith(" ")) return false;
                string stem=part.Split('.')[0].TrimEnd().ToUpperInvariant();
                if(stem=="CON" || stem=="PRN" || stem=="AUX" || stem=="NUL" ||
                    (stem.Length==4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && char.IsDigit(stem[3]))) return false;
            }
            return true;
        }
        internal static void Validate(string content)
        {
            var paths=Paths(content);
            if(paths.Length>Limit) throw new InvalidDataException("A file holder can pin up to 48 items.");
            if(paths.Any(path=>!ValidPath(path)) || paths.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=paths.Length)
                throw new InvalidDataException("Choose distinct local files or folders with standard Windows paths.");
        }
        internal static bool Available(string path)
        {
            if(!ValidPath(path)) return false;
            try {
                var drive=new DriveInfo(path.Substring(0,3));
                return (drive.DriveType==DriveType.Fixed || drive.DriveType==DriveType.Removable) &&
                    (File.Exists(path) || Directory.Exists(path));
            } catch(IOException) {return false;}
            catch(UnauthorizedAccessException) {return false;}
        }
        internal static void Require(string path)
        {
            if(!Available(path)) throw new IOException("This item is unavailable. Choose an existing local file or folder, or unpin it in Edit.");
        }
        internal static string Append(string content,string[] added)
        {
            if(added==null || added.Length>Limit) throw new InvalidDataException("Drop up to 48 local files or folders.");
            var paths=Paths(content).ToList();
            foreach(string path in added) {
                Require(path);
                if(!paths.Contains(path,StringComparer.OrdinalIgnoreCase)) paths.Add(path);
            }
            string result=string.Join("\n",paths);
            Validate(result);
            return result;
        }
        internal static void Open(string path)
        {
            Require(path);
            // Shell association only. Never construct a command line from filenames.
            using(var process=Process.Start(new ProcessStartInfo {FileName=path,UseShellExecute=true})) {}
        }
        internal static DataObject Transfer(string path)
        {
            Require(path);
            var data=new DataObject();
            data.SetData(DataFormats.FileDrop,false,new[]{path});
            return data;
        }
    }
}
