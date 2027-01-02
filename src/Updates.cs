using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed class Updates
    {
        const string Api="https://api.github.com/repos/harshtiwari47/winwid/releases/latest";
        const string Releases="https://github.com/harshtiwari47/winwid/releases/tag/v";
        [DataContract] sealed class Release {
            [DataMember(Name="tag_name",IsRequired=true)] public string Tag { get; set; }
            [DataMember(Name="draft",IsRequired=true)] public bool Draft { get; set; }
            [DataMember(Name="prerelease",IsRequired=true)] public bool Preview { get; set; }
        }
        internal static Version Parse(Stream json)
        {
            var release=(Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(json);
            Version version;
            if(release==null || release.Draft || release.Preview || string.IsNullOrEmpty(release.Tag) ||
                release.Tag.Length>32 || release.Tag[0]!='v' ||
                !Version.TryParse(release.Tag.Substring(1),out version) || version.Build<0 ||
                version.Revision>=0 || release.Tag!="v"+version.ToString(3))
                throw new InvalidDataException("Expected a stable release tag.");
            return version;
        }
        internal static Version Fetch()
        {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(Api);
            request.UserAgent="WinWid-UpdateCheck";
            request.Accept="application/vnd.github+json";
            request.Timeout=request.ReadWriteTimeout=9000;
            request.AllowAutoRedirect=false;
            using(var response=(HttpWebResponse)request.GetResponse())
            using(var input=response.GetResponseStream())
            using(var buffer=new MemoryStream()) {
                if(response.StatusCode!=HttpStatusCode.OK) throw new IOException("Release unavailable.");
                byte[] chunk=new byte[4096];
                int n;
                while((n=input.Read(chunk,0,chunk.Length))!=0) {
                    if(buffer.Length+n>131072) throw new InvalidDataException("Release response too large.");
                    buffer.Write(chunk,0,n);
                }
                buffer.Position=0;
                return Parse(buffer);
            }
        }
        readonly string file;
        readonly Version current=new Version(Application.ProductVersion);
        long next;
        string notified="";
        bool automatic=true;
        internal bool Busy {get;private set;}
        internal Version Latest {get;private set;}
        internal bool Available {get{return Latest!=null && Latest>current;}}
        internal string Status {get;private set;}
        internal event Action Changed,Notice;
        internal Updates(string directory,bool real)
        {
            Status="Check GitHub for a newer version.";
            file=Path.Combine(directory,"updates.txt");
            next=real?Widget.GetTickCount64()+15000:long.MaxValue;
            try {
                if(!File.Exists(file)) return;
                var value=Encoding.UTF8.GetString(WidgetStore.ReadBytes(file,128));
                automatic=value!="off";
                if(automatic) notified=value;
            } catch(Exception e) {automatic=false;Diagnostics.Warn("update preference",e);}
        }
        internal bool Automatic {
            get{return automatic;}
            set {
                Save(value?notified:"off");
                automatic=value;
                next=Widget.GetTickCount64()+15000;
            }
        }
        void Save(string state)
        {
            var data=Encoding.UTF8.GetBytes(state);
            LocalFiles.Write(file,s=>s.Write(data,0,data.Length));
        }
        internal void Tick() { if(automatic && Widget.GetTickCount64()>=next) Check(); }
        internal void Check()
        {
            var ui=SynchronizationContext.Current;
            if(Busy || ui==null) return;
            Busy=true;
            Status="Checking GitHub…";
            if(Changed!=null) Changed();
            ThreadPool.QueueUserWorkItem(delegate {
                Version result=null;
                try { result=Fetch(); }
                catch(Exception e) { Diagnostics.Warn("update check",e); }
                ui.Post(delegate {
                    Busy=false;
                    next=Widget.GetTickCount64()+(result==null?3600000L:86400000L);
                    if(result!=null) Latest=result;
                    Status=Available?"WinWid "+Latest+" is available.":result==null?
                        "Could not reach GitHub. Try again later.":"Up to date   ·   GitHub v"+Latest;
                    if(Changed!=null) Changed();
                    if(automatic && Available && Latest.ToString()!=notified) {
                        notified=Latest.ToString();
                        try {Save(notified);} catch(Exception e) { Diagnostics.Warn("update notice",e); }
                        if(Notice!=null) Notice();
                    }
                },null);
            });
        }
        internal void View()
        {
            if(!Available) return;
            // Only a normalized version can contribute to the URL. Never launch an asset.
            try { using(var page=Process.Start(new ProcessStartInfo(Releases+Latest){UseShellExecute=true})) {} }
            catch(Exception e) { Ui.Alert(e); }
        }
    }
}
