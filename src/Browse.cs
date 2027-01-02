using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WinWid
{
    internal sealed partial class Widget
    {
        internal string Function {
            get {
                switch(Kind) {
                    case "controls": case "charge": return "Quick controls";
                    case "folder": return "Files";
                    case "quote": return "Motivation";
                    case "gif": return "Animated GIFs";
                    case "pomodoro": case "stopwatch": case "countdown": return "Timers";
                    case "clock": case "analog": case "world": case "dial": return "Clocks";
                    case "cpu": case "memory": case "battery": return "System";
                    case "calendar": case "week": case "day": case "year": return "Calendar & progress";
                    case "media": return "Music";
                    case "photo": return IsSticker?"Stickers":"Photos";
                    case "gallery": return "Photos";
                    case "counter": case "water": case "pet": return "Trackers";
                    case "text":
                        if(Opacity==0) return "Transparent text";
                        if(Content.Contains("{cpu}") || Content.Contains("{ram}")) return "System";
                        if(Content.Contains("{time}")) return "Clocks";
                        if(Content.Contains("{day}") || Content.Contains("{dayProgress}")) return "Calendar & progress";
                        break;
                }
                return "Notes & text";
            }
        }
        internal string DesignLabel {
            get {
                if(IsSticker) return "Transparent";
                if(Kind=="folder") return "Glassmorphism";
                if(Effect>=FirstMaterial) return Finishes[Effect];
                if(Minimal) return "Minimalistic";
                if(Collection!=null && Array.IndexOf(Packs,Collection)<MaterialPackOffset) return Collection;
                return Effect==0?"Classic":Finishes[Effect];
            }
        }
        internal bool InFunction(string name)
        {
            return name==null || Function==name || (name=="Photos" && IsSticker) || (name=="Clocks" && (Function=="Timers" || Kind=="text" && Content.Contains("{time}"))) || (name=="System" && Function=="Quick controls") || (name=="Notes & text" && Function=="Transparent text");
        }
        internal bool CustomDesign {
            get { return Personal || Kind=="folder" || Kind=="html" || Kind=="text" || Kind=="note" || Kind=="photo" || Kind=="gallery"; }
        }
        internal bool Matches(string query)
        {
            return query.Length==0 || (Name+" "+Category+" "+Label+" "+Function+" "+DesignLabel+
                (Function=="Timers"?" Clock":Kind=="controls"?" Wi-Fi WiFi Bluetooth settings do not disturb notifications battery":"")).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;
        }
    }

    internal sealed partial class Manager
    {
        static readonly string[][] Sections={
            new[]{"Quick controls","settings"},new[]{"Files","folder"},new[]{"Stickers","spark"},new[]{"Motivation","spark"},new[]{"Transparent text","type"},
            new[]{"Animated GIFs","image"},new[]{"Timers","bolt"},new[]{"Clocks","moon"},
            new[]{"Music","music"},new[]{"Trackers","heart"},new[]{"Photos","image"},
            new[]{"Calendar & progress","stack"},new[]{"System","system"},new[]{"Notes & text","type"}
        };
        static readonly string[] Functions=Sections.Select(section=>section[0]).ToArray();
        internal static string SectionIcon(string title)
        {
            if(title=="Clocks and timers") return "moon";
            int i=Array.IndexOf(Functions,title);
            return i<0?"folder":Sections[i][1];
        }

        readonly Widget[] gallery=Widget.Gallery().OrderBy(w=>Array.IndexOf(Functions,w.Function)).ToArray();
        string function,styleFilter;
        bool mine;
        IEnumerable<Widget> PersonalItems {
            get { return host.Catalog.Library.Concat(host.Items.Where(w=>w.CustomDesign)); }
        }
        void BrowseFilter(bool style)
        {
            var menu=new ContextMenuStrip {Font=Ui.Font(14),ShowCheckMargin=true,ShowImageMargin=false};
            var button=style?styleButton:functionButton;
            var options=style?gallery.Select(w=>w.DesignLabel).Distinct().OrderBy(name=>name).ToArray():Functions;
            foreach(var name in new string[]{null}.Concat(options)) {
                string value=name;
                int count=gallery.Count(w=>style?w.InFunction(function) && (value==null || w.DesignLabel==value):
                    (styleFilter==null || w.DesignLabel==styleFilter) && w.InFunction(value));
                var item=new ToolStripMenuItem((value??(style?"All styles":"All functions")).Replace("&","&&")+"     "+count) {
                    Checked=(style?styleFilter:function)==value,Enabled=count!=0 || name==null,
                    Padding=new Padding(6,6,12,6)
                };
                item.Click+=delegate { ApplyFilters(style?function:value,style?value:styleFilter); };
                menu.Items.Add(item);
                if(name==null) menu.Items.Add(new ToolStripSeparator());
            }
            menu.Closed+=delegate {BeginInvoke(new Action(menu.Dispose));};
            menu.Show(button,new Point(0,button.Height+3));
        }
        internal void ApplyFilters(string purpose,string look)
        {
            function=purpose;
            styleFilter=look;
            functionButton.Text=(function??"All functions")+"   ▾";
            styleButton.Text=(styleFilter??"All styles")+"   ▾";
            functionButton.Selected=function!=null;
            styleButton.Selected=styleFilter!=null;
            functionButton.Invalidate();
            styleButton.Invalidate();
            BindItems();
        }

        void BindItems()
        {
            if(grid.Width<100 || IsDisposed) return;
            grid.SuspendLayout();
            while(grid.Controls.Count>0) grid.Controls[0].Dispose();
            IEnumerable<Widget> source;
            Func<Widget,string> section=null;
            if(onDesktop) source=host.Items;
            else if(mine) {
                source=custom?host.Catalog.Library.Where(w=>w.Pack==selected):PersonalItems;
                if(!custom) section=w=>string.IsNullOrEmpty(w.Pack)?"Custom on desktop":w.Pack;
            } else {
                source=gallery.Where(w=>w.InFunction(function) && (styleFilter==null || w.DesignLabel==styleFilter));
                section=w=>function=="Clocks"?"Clocks and timers":function??styleFilter??w.Function;
            }
            string query=search.Text.Trim();
            var items=source.Where(w=>w.Matches(query)).ToArray();
            if(section!=null) items=items.GroupBy(section).SelectMany(g=>g).ToArray();
            grid.Bind(items,onDesktop,mine,section);
            if(items.Length==0) {
                bool filtered=query.Length>0 || (!mine && !onDesktop && (function!=null || styleFilter!=null));
                Ui.Label(grid,filtered?"No matching widgets":onDesktop?"Your desktop is clear":"No designs saved here yet",
                    0,35,grid.Width,45,22,true);
                if(!filtered && mine)
                    Ui.Label(grid,"Choose Save to category in the editor to keep a reusable design here.",0,80,grid.Width,32,14).ForeColor=Ui.Muted;
                Ui.Button(grid,filtered?"Clear filters":onDesktop?"Browse gallery":"Create widget",0,128,165,42,
                    delegate {
                        if(filtered) { search.Clear(); if(!mine && !onDesktop) ApplyFilters(null,null); }
                        else if(onDesktop) ShowPage(false);
                        else Configure(null,null);
                    });
            }
            grid.ResumeLayout(true);
        }
    }
}
