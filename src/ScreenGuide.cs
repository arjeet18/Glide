using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace Glide {
public static class ScreenActions {
    static readonly Dictionary<string,string> meanings=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"Appearance","theme colors fonts light and dark mode"},
        {"Security","account password sign in authentication"},
        {"Privacy","tracking permissions personal data"},
        {"Accessibility","text size captions contrast screen reader"},
        {"Downloads","downloaded files offline copies"},
        {"History","previously visited pages browsing activity"},
        {"Bookmarks","saved websites favorite pages"},
        {"Notifications","alerts reminders sounds"},
        {"Profile","name photo avatar personal details"},
        {"General","default settings startup options"},
        {"Help","support documentation troubleshooting"},
        {"Print","paper copy printer"},
        {"Share","invite collaborators or copy link"},
        {"Export","save a copy to another file format"},
        {"Undo","reverse the last edit"},
        {"Search","find words or items"}
    };
    public static string Describe(string label){
        string meaning;
        return meanings.TryGetValue(label,out meaning)?label+" · "+meaning:label;
    }
    public static readonly string[] Numbers="one two three four five six seven eight".Split(' ');
    public static readonly string[] English=Numbers.Select(n=>"choose "+n).Concat(new[]{
        "show numbers","show screen","more choices","previous choices","read screen","confirm action",
        "summarize this page","summarize the page","summarize this screen","summarize the screen",
        "what is this page about","describe this page","describe this screen"
    }).ToArray();
    public static readonly string[] Hindi={"स्क्रीन दिखाओ","नंबर दिखाओ"};
    public static string Normalize(string s){
        if(Regex.IsMatch(s,@"^(?:show (?:numbers|screen|buttons|controls)|what(?:'s| is) on (?:my |the )?screen|screen dikhao|number dikhao|स्क्रीन दिखाओ|नंबर दिखाओ)\??$"))return "show numbers";
        if(Regex.IsMatch(s,@"^(?:summari[sz]e (?:this|the) (?:page|screen)|what is this (?:page|screen) about|describe this (?:page|screen)|tell me what (?:i am|i'm) looking at)\??$",RegexOptions.IgnoreCase))return "summarize screen";
        var m=Regex.Match(s,@"^(?:choose|number|click number|option) (one|two|three|four|five|six|seven|eight|[1-8])$");
        if(!m.Success)return s;
        var n=m.Groups[1].Value;
        return "choose "+(n.Length==1?n:(Array.IndexOf(Numbers,n)+1).ToString());
    }
    public static bool Navigation(string s){return Regex.IsMatch(s,@"^(show numbers|more choices|previous choices|choose [1-8])$");}
    public static bool Insight(string s){return s=="summarize screen";}
    public static bool Goal(string s){
        if(s.StartsWith("type ") || s.StartsWith("write ") || s.StartsWith("open notepad then type "))return false;
        if(s.StartsWith("open ") && !Language.Known(s))return true;
        return Navigation(s) || Insight(s) || Regex.IsMatch(s,@"^(?:on screen |on this screen |screen |look for |focus |choose |select (?!all\b)|toggle |help me |i want |i need |can you |please |go to (?!the top|the bottom)|click (?!this$))") ||
            (s.Contains(" ") && !Language.Known(s) && !Regex.IsMatch(s,@"^(?:assist|switch to|open|press button|search|find|google|web search|confirm|click this)\b"));
    }
    public static string Clean(string text,int max=68){
        var line=Regex.Replace(text??"",@"[\p{C}\s]+"," ").Trim();
        return line.Length<=max?line:line.Substring(0,max-1)+"…";
    }
    static string Key(string text){return Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{M}\p{N}]+"," ").Trim();}
    public static ControlRef[] Match(string goal,IEnumerable<ControlRef> all){
        string query=Regex.Replace(goal,@"^(?:(?:on this screen|on screen|screen|help me|please|i want to|i need to|go to|look for|click on|click|focus|choose|toggle|select|open|the) )+","");
        string key=Key(Regex.Replace(query,@" (?:button|option|link|field)$",""));
        if(key=="")return new ControlRef[0];
        var eligible=all.Where(c=>!goal.StartsWith("focus ") || c.Operation=="Focus").ToArray();
        var exact=eligible.Where(c=>Key(c.Name)==key).ToArray();
        if(exact.Length>0 || key.Length<3)return exact;
        return eligible.Where(c=>(" "+Key(c.Name)+" ").Contains(" "+key+" ")).ToArray();
    }
    public static void Check(WindowRef w){
        Desktop.Check(w,true);
        if(Desktop.Describe(w.Handle).Title!=w.Title)throw new Exception("Window changed · ask again");
    }
    public static ControlRef ByText(string goal,ControlRef[] all,Vision.Line[] lines){
        var text=lines.Select(l=>new ControlRef{Name=l.Text}).ToArray();
        var hits=Match(goal,text);
        if(hits.Length!=1)return null;
        var line=lines[Array.IndexOf(text,hits[0])];
        var at=all.Where(c=>c.Element.Current.BoundingRectangle.Contains(line.X,line.Y)).ToArray();
        return at.Length==1?at[0]:null;
    }
    public static string Execute(WindowRef w,ControlRef c,CancellationToken token){
        token.ThrowIfCancellationRequested();Check(w);
        var e=c.Element;
        if(e==null || !Desktop.Belongs(e,w) || e.Current.Name!=c.Name || e.Current.IsOffscreen ||
           !e.Current.IsEnabled || e.Current.IsPassword || e.Current.LocalizedControlType!=c.Role)
            throw new Exception("Control changed · ask again");
        Check(w);token.ThrowIfCancellationRequested();
        Func<bool> changed;
        if(c.Operation=="Focus"){
            e.SetFocus();changed=()=>e.Current.HasKeyboardFocus;
        }else if(c.Operation=="Select"){
            var item=(SelectionItemPattern)e.GetCurrentPattern(SelectionItemPattern.Pattern);
            item.Select();changed=()=>item.Current.IsSelected;
        }else if(c.Operation=="Toggle"){
            var toggle=(TogglePattern)e.GetCurrentPattern(TogglePattern.Pattern);
            var before=toggle.Current.ToggleState;toggle.Toggle();changed=()=>toggle.Current.ToggleState!=before;
        }else if(c.Operation=="Click"){
            Desktop.Run(w,new List<Step>{new Step{Target=c}},token,true);
            changed=()=>Desktop.GetForegroundWindow()!=w.Handle || Desktop.Describe(w.Handle).Title!=w.Title ||
                e.Current.IsOffscreen || e.Current.Name!=c.Name || !e.Current.IsEnabled;
        }else throw new Exception("Unsupported control");
        for(int i=0;i<9;i++){
            token.ThrowIfCancellationRequested();
            try{if(changed())return c.Operation=="Click"?"Screen changed":"Verified · "+c.Operation;}
            catch(ElementNotAvailableException){return "Screen changed";}
            token.WaitHandle.WaitOne(40);
        }
        return "Sent · check result";
    }
}
sealed class ScreenPanel:Form {
    [System.Runtime.InteropServices.DllImport("user32")]static extern bool SetWindowPos(IntPtr handle,IntPtr after,int x,int y,int w,int h,uint flags);
    readonly Label heading=new Label(),body=new Label(),footer=new Label();
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
    public ScreenPanel(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        BackColor=Color.FromArgb(19,24,32);ForeColor=Color.White;
        foreach(var label in new[]{heading,body,footer}){label.UseMnemonic=false;Controls.Add(label);}
        heading.Font=new Font("Segoe UI",11,FontStyle.Bold);heading.ForeColor=Color.Aquamarine;
        body.Font=new Font("Segoe UI",11);footer.Font=new Font("Segoe UI",10);footer.ForeColor=Color.LightSkyBlue;
    }
    public void Render(WindowRef target,string title,string content,string help){
        var area=Screen.FromHandle(target.Handle).WorkingArea;
        int width=Math.Min(480,area.Width-20);
        int h=TextRenderer.MeasureText(content,body.Font,new Size(width-36,2000),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+22;
        if(h>area.Height-175)throw new Exception("Text too long · refine request");
        SetBounds(area.Right-width-12,area.Top+65,width,h+100);
        heading.SetBounds(18,12,width-36,30);heading.Text=title;
        body.SetBounds(18,47,width-36,h);body.Text=content;
        footer.SetBounds(18,49+h,width-36,47);footer.Text=help;
        if(!Visible)Show();
        SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13);
    }
}
public sealed class ScreenGuide {
    public LiveScreen Live {get;set;}
    ScreenPanel panel;
    WindowRef window;
    ControlRef[] options;
    ControlRef candidate;
    string visibleGoal;
    int page;
    string[] remaining=new string[0];
    DateTime until;
    int version;
    public bool Active{get{return panel!=null;}}
    public void Clear(){
        version++;candidate=null;visibleGoal=null;options=null;remaining=new string[0];page=0;
        if(panel!=null){panel.Dispose();panel=null;}
    }
    public bool Expired(){return Active && (DateTime.UtcNow>until || Desktop.GetForegroundWindow()!=window.Handle);}
    void Render(string header,string content,string help){
        ScreenActions.Check(window);
        if(panel==null)panel=new ScreenPanel();
        panel.Render(window,header,content,help);until=DateTime.UtcNow.AddSeconds(25);
    }
    string Offer(ControlRef c,bool ai){
        candidate=c;
        if(c.Name.Length>140 || c.Name.Any(char.IsControl))throw new Exception("Label too long or unclear");
        Render(ai?"GLIDE   /   AI suggestion":visibleGoal!=null?"GLIDE   /   Visible text match":"GLIDE   /   Review action",
            c.Operation+"   ·   "+ScreenActions.Clean(c.Role,24)+"\n"+ScreenActions.Clean(c.Name,140),
            "Say “confirm action” or “cancel”"+(remaining.Length>0?"     ·     "+remaining.Length+" more to review":""));
        return "Review · "+c.Operation;
    }
    string List(string context){
        candidate=null;
        var rows=options.Skip(page*8).Take(8).Select((c,i)=>(i+1)+"    "+ScreenActions.Clean(c.Name,32)+"   ·   "+ScreenActions.Clean(c.Role,16));
        string data=String.Join("\n",rows);
        if(context!="")data+=(data==""?"":"\n\n")+"Visible text   ·   "+ScreenActions.Clean(context,145);
        Render("GLIDE   /   On screen     "+(page+1)+" of "+Math.Max(1,(options.Length+7)/8),
            data==""?"No readable controls or text":data,options.Length==0?"Say “cancel” to dismiss":"Say “choose two”, “more choices” or “cancel”");
        return options.Length+" controls";
    }
    public async Task<string> Handle(string s,WindowRef w,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(await Task.Run(()=>LiveScreen.Sensitive()))throw new Exception("Leave the protected field first");
        token.ThrowIfCancellationRequested();
        ScreenActions.Check(w);
        if(Active && (Expired() || window.Handle!=w.Handle || window.Pid!=w.Pid || window.Title!=w.Title)){
            Clear();throw new Exception("Screen changed · ask again");
        }
        if(ScreenActions.Insight(s)){
            Clear();window=w;int summaryVersion=version;
            var summaryFrame=Live==null?null:Live.Read(w);
            var lines=summaryFrame!=null && summaryFrame.Lines!=null?summaryFrame.Lines:
                await Task.Run(()=>Vision.Inspect(w,token));
            token.ThrowIfCancellationRequested();if(summaryVersion!=version)throw new OperationCanceledException();
            ScreenActions.Check(w);
            string page=String.Join("\n",lines.Select(l=>ScreenActions.Clean(l.Text,180)).Where(t=>t.Length>0));
            if(page.Length==0)throw new Exception("No readable page text");
            string summary=await Task.Run(()=>Planner.SummarizeScreen(page,token));
            token.ThrowIfCancellationRequested();if(summaryVersion!=version)throw new OperationCanceledException();
            ScreenActions.Check(w);
            Render("GLIDE   /   Local page summary",summary,"OCR text stays on this PC · say “cancel” to dismiss");
            return "Summary ready";
        }
        if(s=="confirm action" || s=="confirm"){
            if(candidate==null)throw new Exception("Choose a control first");
            var item=candidate;var rest=remaining;var visual=visibleGoal;Clear();
            if(visual!=null){
                bool stillMatches=await Task.Run(async ()=>{
                    var lines=await Vision.Inspect(w,token);
                    var found=ScreenActions.ByText(visual,Desktop.Scan(w,true,token).ToArray(),lines);
                    return found!=null && Automation.Compare(found.Element,item.Element);
                });
                if(!stillMatches)throw new Exception("Visible label changed · ask again");
            }
            string result=await Task.Run(()=>ScreenActions.Execute(w,item,token));
            if(Live!=null)Live.Invalidate();
            token.ThrowIfCancellationRequested();
            if(rest.Length==0 || Desktop.GetForegroundWindow()!=w.Handle)return result;
            await Task.Delay(180,token);
            var next=Desktop.Describe(w.Handle);
            if(next.Pid!=w.Pid || next.Handle!=Desktop.GetForegroundWindow())return result;
            return await Handle(String.Join(" then ",rest),next,token);
        }
        if(ScreenActions.Navigation(s) && s!="show numbers"){
            visibleGoal=null;
            if(options==null)throw new Exception("Say show numbers first");
            if(s=="more choices" || s=="previous choices"){
                page=Math.Max(0,Math.Min((options.Length-1)/8,page+(s=="more choices"?1:-1)));return List("");
            }
            int index=page*8+Int32.Parse(s.Substring(7))-1;
            if(index>=options.Length)throw new Exception("Number unavailable");
            return Offer(options[index],false);
        }
        Clear();window=w;int current=version;
        var steps=Regex.Split(s,@"\s+(?:(?:and )?then|aur phir|फिर)\s+");
        if(steps.Length>4 || s.Length>240)throw new Exception("Try four short steps or fewer");
        remaining=steps.Skip(1).ToArray();
        var frame=Live==null?null:Live.Read(w);
        var all=frame==null?await Task.Run(()=>Desktop.Scan(w,true,token).ToArray()):frame.Controls;
        token.ThrowIfCancellationRequested();if(current!=version)throw new OperationCanceledException();
        ScreenActions.Check(w);
        var hits=steps[0]=="show numbers"?new ControlRef[0]:ScreenActions.Match(steps[0],all);
        if(frame!=null && hits.Length==0 && steps[0]!="show numbers"){
            // The user can name a newly visible control between background samples.
            all=await Task.Run(()=>Desktop.Scan(w,true,token).ToArray());
            token.ThrowIfCancellationRequested();ScreenActions.Check(w);
            if(current!=version)throw new OperationCanceledException();
            hits=ScreenActions.Match(steps[0],all);
            frame=null;
        }
        if(hits.Length==1){
            var hit=hits[0];
            if(remaining.Length==0 && hit.Operation=="Focus" && steps[0].StartsWith("focus ") &&
                hit.Name.Equals(steps[0].Substring(6),StringComparison.OrdinalIgnoreCase)){
                var result=await Task.Run(()=>ScreenActions.Execute(w,hit,token));
                if(Live!=null)Live.Invalidate();
                return result;
            }
            return Offer(hit,false);
        }
        options=hits.Length>0?hits:all;
        if(hits.Length>1)return List("");
        string context="";Vision.Line[] visible=null;
        try{
            visible=frame!=null && frame.Lines!=null?frame.Lines:await Task.Run(()=>Vision.Inspect(w,token));
            context=ScreenActions.Clean(String.Join(" ",visible.Select(l=>l.Text)),280);
        }catch(Exception){context="";}
        token.ThrowIfCancellationRequested();if(current!=version)throw new OperationCanceledException();
        ScreenActions.Check(w);
        if(steps[0]!="show numbers" && all.Length>0){
            if(visible!=null){
                var byText=await Task.Run(()=>ScreenActions.ByText(steps[0],all,visible));
                token.ThrowIfCancellationRequested();
                if(byText!=null){visibleGoal=steps[0];return Offer(byText,false);}
            }
            var labels=all.Select(c=>ScreenActions.Clean(c.Name,64)).ToArray();
            int index=-1;
            try{index=await Task.Run(()=>Planner.ScreenChoice(steps[0],labels,token));}
            catch(Exception){token.ThrowIfCancellationRequested();}
            token.ThrowIfCancellationRequested();if(current!=version)throw new OperationCanceledException();
            if(index>=0)return Offer(all[index],true);
        }
        return List(context);
    }
}
}
