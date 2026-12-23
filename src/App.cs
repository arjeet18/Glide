using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

namespace Glide {
public class App : Form {
    readonly Color mint=Color.FromArgb(99,235,195), panel=Color.FromArgb(35,42,55);
    readonly ComboBox windows=new ComboBox();
    readonly TextBox command=new TextBox(), model=new TextBox();
    readonly ListBox items=new ListBox();
    readonly Label status=new Label();
    readonly List<ControlRef> controls=new List<ControlRef>();
    Button run;
    CancellationTokenSource cancel;
    readonly CheckBox free=new CheckBox();
    bool busy, hot, halt;
    int version;
    WindowRef Current { get { return windows.SelectedItem as WindowRef; } }

    [STAThread] public static void Main() {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using(var instance=new Mutex(false,"Local\\GlideVoiceBar",out ownsInstance)) {
            if(ownsInstance) Application.Run(new Bar());
            else MessageBox.Show("Another Glide bar is running. Choose Quit Glide from its three-dot menu, then reopen this version.","Glide 0.8");
        }
    }
    static bool ownsInstance;
    T Place<T>(T c,string text,int x,int y,int width,int height) where T:Control {
        c.Text=text; c.SetBounds(x,y,width,height);
        c.ForeColor=ForeColor; c.BackColor=c is Label ? BackColor : panel;
        Controls.Add(c);
        return c;
    }
    Label Caption(string s,int y) {
        var l=Place(new Label(),s,24,y,590,23);
        l.ForeColor=mint; l.Font=new Font("Segoe UI",9,FontStyle.Bold);
        return l;
    }
    Button Btn(string text,int x,int y,int width,Action fn) {
        var b=Place(new Button(),text,x,y,width,36);
        b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0;
        b.Cursor=Cursors.Hand; b.Click+=(s,e)=>fn(); return b;
    }
    public App() {
        Text="Glide  /  Desktop assistant";
        Font=new Font("Segoe UI",10);
        BackColor=Color.FromArgb(17,22,31); ForeColor=Color.WhiteSmoke;
        ClientSize=new Size(640,565); FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false; StartPosition=FormStartPosition.CenterScreen;
        var logo=Place(new Label(),"Glide",22,12,180,46);
        logo.Font=new Font("Segoe UI",22,FontStyle.Bold);
        Place(new Label(),"GLIDE   /   WINDOWS     •     0.8.0",381,29,245,27).ForeColor=mint;
        Caption("01     TARGET WINDOW",71);
        windows.DropDownStyle=ComboBoxStyle.DropDownList;
        Place(windows,"",24,98,395,32);
        windows.SelectedIndexChanged+=(s,e)=>ResetList();
        Btn("Refresh",429,94,87,RefreshList);
        Btn("Scan",525,94,91,Scan);
        Caption("02     COMMAND     /     ENTER TO REVIEW",151).Width=435;
        Place(free,"Free dictation",477,148,139,24).BackColor=BackColor;
        Place(command,"",24,181,481,34);
        command.MaxLength=1000;
        Btn("Speak",515,176,101,Speak);
        run=Btn("Review action",24,226,208,Review);
        run.BackColor=mint; run.ForeColor=BackColor;
        Btn("Examples",242,226,115,Examples);
        Btn("Stop",367,226,85,Stop);
        Btn("Clear",462,226,154,()=>{command.Clear();ResetList();command.Focus();});
        Caption("03     CONTROLS AND TEXT     /     DOUBLE-CLICK TO PREPARE",282).Width=450;
        Btn("Read screen",487,269,129,ReadScreen);
        items.BorderStyle=BorderStyle.None; items.HorizontalScrollbar=true;
        items.IntegralHeight=false;
        Place(items,"",24,309,592,114);
        items.DoubleClick+=(s,e)=>{
            var c=items.SelectedItem as ControlRef;
            if(c!=null) {command.Text="click #"+c.Id; command.Focus();}
            else if(items.SelectedItem is ScreenLine) {
                command.Text="find then type "+items.SelectedItem; command.Focus();
            }
        };
        Caption("04     LOCAL AI     /     LEAVE BLANK FOR QWEN OR ENTER AN OLLAMA MODEL",439);
        Place(model,"",24,467,380,30);
        Btn("Suggest plan",414,461,202,Translate);
        Place(status,"",24,510,592,51); status.ForeColor=Color.LightSteelBlue;
        AcceptButton=run; KeyPreview=true;
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape) Stop();};
        Shown+=(s,e)=>{
            hot=Desktop.RegisterHotKey(Handle,1,0x4003,(uint)Keys.G);
            halt=Desktop.RegisterHotKey(Handle,2,0x4003,(uint)Keys.X);
            RefreshList(); command.Focus();
            status.Text=(hot?"Ctrl+Alt+G targets the active app. ":"Capture shortcut unavailable. ")+
                        (halt?"Ctrl+Alt+X stops pending steps.":"Stop shortcut unavailable. Use Stop.");
        };
        FormClosed+=(s,e)=>{
            Stop(); Desktop.UnregisterHotKey(Handle,1); Desktop.UnregisterHotKey(Handle,2);
            Planner.Close();
        };
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x312) {
            if(m.WParam.ToInt32()==2) Stop();
            else if(!busy && Enabled) {
                var h=Desktop.GetForegroundWindow();
                RefreshList();
                windows.SelectedItem=windows.Items.Cast<WindowRef>().FirstOrDefault(w=>w.Handle==h);
                WindowState=FormWindowState.Normal; Activate(); command.Focus(); command.SelectAll();
            }
        }
        base.WndProc(ref m);
    }
    void ResetList() {
        version++; controls.Clear(); items.Items.Clear();
        items.Items.Add("  Scan to find accessible buttons and links in the selected window.");
        status.Text="Focus a text field in the target before using Type.";
    }
    void RefreshList() {
        var old=Current;
        windows.Items.Clear(); ResetList(); windows.Items.AddRange(Desktop.Windows());
        if(old!=null) windows.SelectedItem=windows.Items.Cast<WindowRef>().FirstOrDefault(w=>w.Handle==old.Handle);
        if(Current==null) status.Text="Select a target from the window list.";
    }
    void Stop() {
        if(cancel!=null) cancel.Cancel();
        status.Text="Stop requested. Already dispatched actions cannot be recalled.";
    }
    async void Work(Func<CancellationToken,Task<string>> fn) {
        if(busy) return;
        busy=true; cancel=new CancellationTokenSource();
        foreach(Control c in Controls) if(!(c is Label) && !(c is Button && c.Text=="Stop")) c.Enabled=false;
        try {
            string message=await fn(cancel.Token);
            status.Text=cancel.IsCancellationRequested?"Stopped.":message;
        } catch(Exception e) { status.Text=e.Message; }
        finally {
            cancel.Dispose(); cancel=null; busy=false;
            foreach(Control c in Controls) c.Enabled=true;
        }
    }
    void Scan() {
        var target=Current; if(target==null) { status.Text="Select a window first."; return; }
        ResetList();
        int stamp=version;
        Work(async token=>{
            status.Text="Reading accessible controls…";
            var task=Task.Run(()=>Desktop.Scan(target));
            if(await Task.WhenAny(task,Task.Delay(5500,token))!=task) return "Scan timed out. Try a smaller window.";
            if(stamp!=version || token.IsCancellationRequested) return "Scan discarded.";
            controls.AddRange(await task); items.Items.Clear(); items.Items.AddRange(controls.ToArray());
            return controls.Count+" controls found. Some apps expose only part of their interface.";
        });
    }
    void Review() {
        if(busy) return;
        var target=Current;
        if(target==null) {status.Text="Select a window first.";return;}
        try {
            var steps=Commands.Parse(Planner.Normalize(command.Text),controls);
            string plan=String.Join("\n",steps.Select((s,i)=>(i+1)+".  "+s));
            if(MessageBox.Show(this,target+"\n\n"+plan+"\n\nSend to this window? Check the focused field and any side effects.",
                "Review • Glide",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            Work(async token=>{
                ResetList(); status.Text="Sending reviewed steps…";
                var clock=System.Diagnostics.Stopwatch.StartNew();
                int verified=await Task.Run(()=>Desktop.Run(target,steps,token));
                return steps.Count+" dispatched • "+verified+" verified • "+clock.ElapsedMilliseconds+" ms. Check remaining results.";
            });
        } catch(Exception e) {status.Text=e.Message;}
    }
    sealed class ScreenLine {
        public string Text;
        public override string ToString() {return Text;}
    }
    void ReadScreen() {
        var target=Current;
        if(target==null) {status.Text="Choose a window first.";return;}
        ResetList();
        Work(async token=>{
            status.Text="Reading the selected window locally…";
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var task=Task.Run(async ()=>{
                using(var image=Vision.Capture(target)) return await Vision.Read(image);
            });
            if(await Task.WhenAny(task,Task.Delay(6500,token))!=task) return "Capture timed out.";
            var lines=await task;
            token.ThrowIfCancellationRequested();
            items.Items.Clear();
            foreach(string line in lines) items.Items.Add(new ScreenLine{Text=line});
            return lines.Length+" lines in "+watch.ElapsedMilliseconds+" ms. Double-click a line to prepare Find.";
        });
    }
    void Speak() {
        bool dictate=free.Checked;
        Work(async token=>{
            status.Text="Loading voice • Stop cancels capture";
            var preview=new Progress<string>(s=>{
                if(busy && !token.IsCancellationRequested) status.Text="Listening… "+s;
            });
            string text=await Task.Run(()=>Offline.Listen(dictate,token,((IProgress<string>)preview).Report));
            token.ThrowIfCancellationRequested();
            if(text=="stop" || text=="stop listening" || text=="cancel") return "Listening stopped.";
            if(String.IsNullOrWhiteSpace(text) || text.Contains("[unk]")) return "No clear phrase. Try Free dictation.";
            command.Text=dictate ? "type "+text : text;
            return "Check the transcription before reviewing.";
        });
    }
    void Translate() {
        if(busy) return;
        string request=command.Text, name=model.Text.Trim();
        Work(async token=>{
            status.Text="Asking the local model…";
            var task=Task.Run(()=>name==""?Planner.Suggest(request,token):Commands.Translate(request,name));
            if(await Task.WhenAny(task,Task.Delay(65000,token))!=task) return "Local request timed out.";
            var translated=await task;
            Commands.Parse(translated,controls);
            if(!token.IsCancellationRequested) command.Text=translated;
            return "Translation ready. Check the command before reviewing.";
        });
    }
    void Examples() {
        MessageBox.Show(this,"select all then copy\nfind then type quarterly report\nclick Save As\ntype Hello, world!\n\nShortcuts\n"+
            String.Join(", ",Commands.Keys.Keys)+"\n\nClick must stand alone. Type takes all remaining words. Speak listens for commands. Free dictation prepares text. Read screen extracts text locally. Suggest plan uses Qwen or your selected Ollama model.",
            "Glide • Commands");
    }
}
}
