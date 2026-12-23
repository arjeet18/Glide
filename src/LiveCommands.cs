using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;

namespace Glide {
public static class LiveCommands {
    public static ControlRef[] Choices(string s,WindowRef target,System.Drawing.Point? testPoint=null) {
        var cursor=testPoint??System.Windows.Forms.Cursor.Position;
        var options=Desktop.Scan(target);
        if(s=="show buttons")return options.Take(2).ToArray();
        if(s=="click this")return options.Where(c=>c.Element.Current.BoundingRectangle.Contains(cursor.X,cursor.Y))
            .OrderBy(c=>c.Element.Current.BoundingRectangle.Width*c.Element.Current.BoundingRectangle.Height).Take(1).ToArray();
        string query=s.Substring(6).Trim();
        var exact=options.Where(c=>c.Name.Equals(query,StringComparison.OrdinalIgnoreCase)).ToArray();
        return exact.Length>0?exact:options.Where(c=>query.Length>=3 && c.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).Take(2).ToArray();
    }
    public static string Normalize(string raw) {
        string s=Regex.Replace(raw.Trim(),@"^(?:hey glide[ ,]+|glide[ ,]+|please )","",RegexOptions.IgnoreCase);
        s=Regex.Replace(s,@"^(?:टाइप करो|टाइप|लिखो|type karo|likho) ","type ",RegexOptions.IgnoreCase);
        if(Regex.IsMatch(s,@"^(type|write) ",RegexOptions.IgnoreCase)) return s;
        s=s.ToLowerInvariant().TrimEnd('.','!','?','।');
        s=Regex.Replace(s,@"^open [“""'](.+)[”""']$","open $1");
        s=Regex.Replace(s,@"^(?:bhai|भाई)[, ]+","");
        if(Regex.IsMatch(s,@"(?:^|\s)(?:do not|don't|don’t|never|मत|नहीं|nahi|mat)(?:\s|$)") && s!="नहीं" && s!="nahi")return "cancel";
        s=Language.Localize(Laptop.Canonical(ScreenActions.Normalize(s)));
        if(s.StartsWith("type "))return s;
        var substitutions=new Dictionary<string,string>{
            {"खोलो","kholo"},{"खोल दो","kholo"},{"नीचे","neeche"},{"ऊपर","upar"},{"स्क्रॉल","scroll"},
            {"करो","karo"},{"कर दो","karo"},{"क्लिक","click"},{"लिखो","type"},{"टैब","tab"},
            {"नया","naya"},{"नयी","naya"},{"यूट्यूब","youtube"},{"गूगल","google"},{"गिटहब","github"},
            {"नोटपैड","notepad"},{"बंद करो","stop"},{"रुको","stop"},{"सेलेक्ट","select"},{"कॉपी","copy"},
            {"सर्च","search"},{"पीछे","back"},{"जाओ","jao"},{"पर","par"},{"में","mein"},{"सब","sab"},
            {"टाइप","type"},{"स्क्रोल","scroll"},{"कैमरा","camera"},{"कैलकुलेटर","calculator"}
        };
        foreach(var pair in substitutions) s=s.Replace(pair.Key,pair.Value);
        s=Regex.Replace(s,@"\s+"," ").Trim();
        if(s.StartsWith("type ")) return s.Substring(0,s.EndsWith(" karo")?s.Length-5:s.Length);
        if(Regex.IsMatch(s,@"^(?:scroll )?(?:neeche|niche|down)(?: scroll)?(?: karo| jao)?$")) return "scroll down";
        if(Regex.IsMatch(s,@"^(?:scroll )?(?:upar|up)(?: scroll)?(?: karo| jao)?$")) return "scroll up";
        if(Regex.IsMatch(s,@"^(?:naya|naye|new|ek naya) tab(?: kholo)?$")) return "new tab";
        if(s=="sab select karo" || s=="select everything") return "select all";
        if(s=="sab copy karo" || s=="select all and copy") return "select all then copy";
        if(s=="back jao" || s=="go back one page") return "back";
        if(s=="go to the next tab") return "next tab";
        if(s=="go to the previous tab") return "previous tab";
        if(s=="go to the bottom of the page") return "bottom";
        if(s=="go to the top of the page") return "top";
        if(s=="refresh the page" || s=="reload") return "refresh";
        if(s=="stop listening" || s=="pause listening" || s=="stop glide") return "stop";
        if(s=="open note pad") return "open notepad";
        s=Regex.Replace(s,@"^open (youtube|google|github) (?:and|then) search (?:for )?(.+)$","search $1 for $2");
        s=Regex.Replace(s,@"^(?:look up|search for) (.+) on (youtube|google|github)$","search $2 for $1");
        s=Regex.Replace(s,@"^open (?:a )?new tab (?:and|then) (?:go to|open) (youtube|google|github|gmail)$","open $1");
        s=Regex.Replace(s,@"^(.+?) (?:(?:par|pe|पे) )?click karo$","click $1");
        s=Regex.Replace(s,@"^(.+?) kholo$","open $1");
        s=Regex.Replace(s,@"^click (?:on )?(?:the )?(.+?)(?: button)?$","click $1");
        s=Regex.Replace(s,@"^(.+) (?:par|mein) (.+) search karo$","search $1 for $2");
        s=Regex.Replace(s,@"^(.+?) karo$","$1");
        return Laptop.Canonical(Planner.Normalize(s));
    }
    public static readonly Dictionary<string,string> Sites=new Dictionary<string,string>{
        {"youtube","https://www.youtube.com/"},{"google","https://www.google.com/"},
        {"github","https://github.com/"},{"git hub","https://github.com/"},{"gmail","https://mail.google.com/"},
        {"chat gpt","https://chatgpt.com/"},{"chatgpt","https://chatgpt.com/"},{"maps","https://maps.google.com/"}
    };
    public static string Web(string s) {
        string site;
        if(s.StartsWith("open ") && Sites.TryGetValue(s.Substring(5),out site)) return site;
        var m=Regex.Match(s,@"^(?:search (youtube|google|github) for|google|web search) (.+)$");
        if(!m.Success) return null;
        string root=m.Groups[1].Value=="youtube" ? "https://www.youtube.com/results?search_query=" :
            m.Groups[1].Value=="github" ? "https://github.com/search?q=" : "https://www.google.com/search?q=";
        return root+Uri.EscapeDataString(m.Groups[2].Value);
    }
    [DllImport("user32")] static extern bool ShowWindowAsync(IntPtr h,int how);
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] static extern bool MoveWindow(IntPtr h,int x,int y,int w,int height,bool draw);
    public static bool NeedsApproval(string s) {
        if(Laptop.Review(s))return true;
        if(s.StartsWith("click ")) return !Regex.IsMatch(s,@"^click (back|forward|next page|previous page|zoom in|zoom out|search box|help|home)$");
        if(s.StartsWith("open notepad then type "))return false;
        if(s.Contains("then click ") || s.StartsWith("press button "))return true;
        if(Regex.IsMatch(s,@"^(?:type|write) ")) return false;
        return Regex.IsMatch(s,@"\b(enter|save|paste|redo|undo|refresh|reopen tab)\b") ||
            s.Contains("then type ") && !s.StartsWith("find then type ");
    }
    public static string Apply(string s,WindowRef w,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        Desktop.Check(w,true);
        if(Desktop.Describe(w.Handle).Title!=w.Title) throw new Exception("Window changed");
        if(Laptop.TryApply(s,w,token))return s;
        var web=Web(s);
        if(s.StartsWith("open notepad then type ") && s.Length>23) {
            var note=s.Substring(23);
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"notepad.exe"));
            for(int i=0;i<50;i++) {
                token.ThrowIfCancellationRequested();
                Thread.Sleep(75);
                var active=Desktop.Describe(Desktop.GetForegroundWindow());
                if(active.Handle==w.Handle || active.Pid==0)continue;
                if(!Process.GetProcessById((int)active.Pid).ProcessName.Equals("notepad",StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Window changed · typing skipped");
                Thread.Sleep(250);
                var field=System.Windows.Automation.AutomationElement.FocusedElement;
                object value;
                if(field==null || field.Current.IsPassword ||
                   !field.TryGetCurrentPattern(System.Windows.Automation.ValuePattern.Pattern,out value) ||
                   ((System.Windows.Automation.ValuePattern)value).Current.Value!="")
                    throw new Exception("Focus a blank note first");
                Desktop.Run(active,Commands.Parse("type "+note,new List<ControlRef>()),token,true);
                return "Note started";
            }
            throw new Exception("Focus a blank note first");
        }
        if(web!=null) {
            Process.Start(new ProcessStartInfo(web){UseShellExecute=true});
            return s;
        }
        if(s=="open notepad" || s=="open calculator" || s=="open file explorer") {
            string exe=s=="open notepad"?"notepad.exe":s=="open calculator"?"calc.exe":"explorer.exe";
            var folder=exe=="explorer.exe"?Environment.SpecialFolder.Windows:Environment.SpecialFolder.System;
            Process.Start(Path.Combine(Environment.GetFolderPath(folder),exe));
            return s;
        }
        if(s.StartsWith("switch to ") || s.StartsWith("open ")) {
            string query=s.Substring(s.StartsWith("open ")?5:10);
            if(query.Length<2) throw new Exception("Say a window name");
            var matches=Desktop.Windows().Where(a=>a.Title.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            if(matches.Length!=1) throw new Exception(matches.Length==0?"No matching window":"Several windows match");
            Desktop.Check(w,true);token.ThrowIfCancellationRequested();
            if(!SetForegroundWindow(matches[0].Handle)) throw new Exception("Couldn't switch windows");
            return s;
        }
        if(s=="maximize" || s=="maximize window" || s=="minimize" || s=="minimize window" || s=="restore window") {
            ShowWindowAsync(w.Handle,s.StartsWith("max")?3:s.StartsWith("min")?6:9);return s;
        }
        if(s=="move left" || s=="move right") {
            var area=System.Windows.Forms.Screen.FromHandle(w.Handle).WorkingArea;
            ShowWindowAsync(w.Handle,9);Thread.Sleep(75);
            token.ThrowIfCancellationRequested(); Desktop.Check(w,true);
            if(!MoveWindow(w.Handle,area.Left+(s=="move right"?area.Width/2:0),area.Top,area.Width/2,area.Height,true))
                throw new Exception("Couldn't move window");
            return s;
        }
        var controls=s.StartsWith("click ")?Desktop.Scan(w):new List<ControlRef>();
        var steps=Commands.Parse(s,controls);
        if(steps.Any(a=>a.Text!=null || a.Action=="paste" || a.Action=="enter")) {
            var process=Process.GetProcessById((int)w.Pid).ProcessName;
            if(Regex.IsMatch(process,"cmd|powershell|pwsh|terminal|conhost",RegexOptions.IgnoreCase))
                throw new Exception("Terminal input disabled");
        }
        Desktop.Run(w,steps,token,true);
        return s;
    }
}
}
