using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Diagnostics;
using NAudio.Wave;
namespace Glide {
public sealed class Bar : Form {
    readonly Color mint=Color.FromArgb(87,234,189);
    readonly Color ink=Color.FromArgb(18,21,27);
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=45};
    readonly Font label=new Font("Segoe UI",10,FontStyle.Bold);
    readonly ToolTip tip=new ToolTip();
    CancellationTokenSource session;
    CancellationTokenSource action;
    string caption="Glide",key;
    readonly Preferences prefs=Preferences.Load();
    WakeState wake=new WakeState();
    string lastRaw="",previous="";
    WindowRef previousWindow;
    DateTime previousAt;
    ControlRef[] matches;
    WindowRef matchWindow;
    DateTime matchTime;
    ControlRef selected;
    int mode,device=-1,level;
    bool ready,busy,closing;
    DateTime returnAt=DateTime.MaxValue;
    string pending;
    WindowRef pendingWindow;
    DateTime pendingUntil;
    int[] meter=new int[9];
    int targetWidth=254;
    bool practice;
    readonly ScreenGuide guide=new ScreenGuide();
    void EndLive(){
        var live=guide.Live;guide.Live=null;
        if(live!=null)live.Dispose();
        guide.Clear();
    }
    public Bar() {
        mode=prefs.Mode==2 || prefs.Mode==4?3:prefs.Mode;prefs.Mode=mode;
        device=prefs.Device>=WaveIn.DeviceCount?-1:prefs.Device;
        Text="Glide • Voice";ShowInTaskbar=false;TopMost=true;
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        BackColor=ink;DoubleBuffered=true;Cursor=Cursors.Hand;
        ResizeBar(254);
        tip.SetToolTip(this,"Eye = local screen sensing · Click to pause both · Ctrl+Alt+X to stop · Right-click for settings");
        Shown+=(s,e)=>{
            bool hot=Desktop.RegisterHotKey(Handle,1,0x4003,(uint)Keys.G);
            bool halt=Desktop.RegisterHotKey(Handle,2,0x4003,(uint)Keys.X);
            if(!hot || !halt)tip.SetToolTip(this,"Shortcut unavailable · click to toggle, right-click for options");
            timer.Start();
            if(!Environment.GetCommandLineArgs().Contains("--paused")) Start();
            else ShowText("Paused",0);
        };
        timer.Tick+=(s,e)=>{
            if(guide.Expired()){guide.Clear();ShowText("Screen review ended");}
            int delta=targetWidth-Width;
            if(delta!=0)ResizeBar(Math.Abs(delta)<5?targetWidth:Width+(int)(delta*.4));
            if(pending!=null && DateTime.UtcNow>pendingUntil) {pending=null;ShowText("Request expired");}
            if(DateTime.UtcNow>returnAt) ShowText(ready?Idle:"Paused",0);
            for(int i=0;i<8;i++)meter[i]=meter[i+1];
            meter[8]=session==null?0:level;
            if(session!=null)Invalidate();
        };
        FormClosing+=(s,e)=>{closing=true;Stop();timer.Stop();Planner.Close();
            Desktop.UnregisterHotKey(Handle,1);Desktop.UnregisterHotKey(Handle,2);};
        FormClosed+=(s,e)=>{timer.Dispose();label.Dispose();tip.Dispose();};
    }
    public bool Preview {get;set;}
    protected override bool ShowWithoutActivation { get {return true;} }
    protected override CreateParams CreateParams {
        get {var cp=base.CreateParams; cp.ExStyle|=0x08000080;return cp;}
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x21) {m.Result=(IntPtr)3;return;}
        if(m.Msg==0x312) {
            if(m.WParam.ToInt32()==2) Stop(); else Toggle();
            return;
        }
        base.WndProc(ref m);
    }
    string Idle {get{return practice?"Practice · no actions":mode==5?"Quick · local":mode==4?"Sarvam • Live":mode==2?"Groq • Live":prefs.Wake?"Hey Glide":mode==1?"Whisper • Live":mode==3?"Hinglish":"Listening";}}
    void ResizeBar(int width) {
        var bounds=Screen.PrimaryScreen.Bounds;
        SetBounds(bounds.Left+(bounds.Width-width)/2,bounds.Top+7,width,44);
        using(var path=new GraphicsPath()) {
            path.AddArc(0,0,44,44,90,180);path.AddArc(width-44,0,44,44,270,180);path.CloseFigure();
            var old=Region;Region=new Region(path);if(old!=null) old.Dispose();
        }
    }
    void ShowText(string text,int ms=1700) {
        if(closing) return;
        caption=String.IsNullOrWhiteSpace(text)?"Try again":text;
        targetWidth=Math.Min(540,Math.Max(226,TextRenderer.MeasureText(caption,label).Width+182));
        if(!timer.Enabled)ResizeBar(targetWidth);
        returnAt=ms==0?DateTime.MaxValue:DateTime.UtcNow.AddMilliseconds(ms);Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        Color accent=session==null?Color.FromArgb(175,182,199):practice?Color.FromArgb(171,153,255):(mode==2||mode==4)?Color.FromArgb(255,192,102):mint;
        using(var brush=new SolidBrush(accent))
        using(var pen=new Pen(accent,2){StartCap=LineCap.Round,EndCap=LineCap.Round})
        using(var bg=new SolidBrush(Color.FromArgb(42,48,60))) {
            g.FillEllipse(bg,6,5,34,34);
            if(session==null)g.FillPolygon(brush,new[]{new Point(20,15),new Point(20,29),new Point(30,22)});
            else {g.DrawLine(pen,20,16,20,28);g.DrawLine(pen,26,16,26,28);}
            for(int i=0;i<9;i++) {
                float h=1+Math.Min(9,meter[i]/9f)+(i%3==1?2:0);
                g.DrawLine(pen,52+i*4,22-h,52+i*4,22+h);
            }
            if(guide.Live!=null){
                bool current=guide.Live.Current;
                using(var eye=new Pen(current?mint:Color.Goldenrod,1.6f)){
                    int x=Width-68;
                    g.DrawBezier(eye,x,22,x+6,13,x+14,13,x+20,22);
                    g.DrawBezier(eye,x,22,x+6,31,x+14,31,x+20,22);
                    g.DrawEllipse(eye,x+7,19,6,6);
                }
            }
            TextRenderer.DrawText(g,caption,label,new Rectangle(95,1,Width-(guide.Live==null?145:169),42),Color.White,
                TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            for(int i=0;i<3;i++)g.FillEllipse(Brushes.LightGray,Width-33+7*i,20,4,4);
        }
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if(e.Button==MouseButtons.Right || e.X>=Width-46)Options();else Toggle();
    }
    void Toggle(){if(session==null)Start();else Stop();}
    void Stop() {
        EndLive();
        pending=null;matches=null;selected=null;wake=new WakeState();
        if(action!=null)action.Cancel();
        if(session!=null)session.Cancel();
        ready=false;level=0;Array.Clear(meter,0,meter.Length);
        ShowText("Paused",0);
    }
    void Post(Action a) {
        if(closing || !IsHandleCreated)return;
        try {BeginInvoke(a);} catch(InvalidOperationException){}
    }
    async void Start() {
        if(session!=null || closing)return;
        session=new CancellationTokenSource();
        var token=session.Token;
        if(prefs.LiveView && !practice && !Preview)guide.Live=new LiveScreen();
        ShowText(guide.Live==null?"Starting mic…":"Starting mic + screen…",0);
        int current=mode, input=device;
        bool cloud=current==2 || current==4;
        string activeKey=cloud?key:null;
        try {
            await Task.Run(()=>{
                if(cloud && String.IsNullOrWhiteSpace(activeKey))throw new Exception("Select a speech provider and enter its key");
                using(var service=current==0 || prefs.Wake?null:
                    current==1 && SpeechService.HasTurbo?new SpeechService(null,false,"turbo.bin",192,"hi"):
                    new SpeechService(activeKey,current==4,"base.bin")) {
                    bool automatic=current==3 || current==5;
                    if(service!=null && !automatic)service.Prepare(token);
                    Func<byte[],CancellationToken,string> decode=null;
                    bool started=!automatic;
                    if(service!=null && (!automatic || System.IO.File.Exists(System.IO.Path.Combine(SpeechService.Folder,"base.bin"))))decode=(bytes,request)=>{
                        lock(service) {
                            request.ThrowIfCancellationRequested();
                            if(!started){service.Prepare(token);started=true;}
                            request.ThrowIfCancellationRequested();
                            return service.Recognize(bytes,request);
                        }
                    };
                    Offline.Stream(input,token,n=>level=n,(text,target)=>Post(()=>{
                        if(!token.IsCancellationRequested && !Preview)Heard(text,target,token);
                    }),message=>Post(()=>{
                        if(token.IsCancellationRequested || busy || pending!=null || guide.Active)return;
                        ready=true;ShowText(message=="Listening"?Idle:message,message.Contains("skipped")?1800:0);
                    }),decode,prefs);
                }
            });
        } catch(Exception ex) {
            if(!token.IsCancellationRequested)ShowText(ex.Message,4500);
        } finally {
            EndLive();ready=false;session.Cancel();session.Dispose();session=null;level=0;Array.Clear(meter,0,meter.Length);Invalidate();
        }
    }
    async void Heard(string raw,WindowRef target,CancellationToken token) {
        if(!wake.Accept(ref raw,prefs.Wake,pending!=null || guide.Active)) {ShowText(wake.Armed?"Go ahead…":Idle, wake.Armed?6000:0);return;}
        if(Language.Interrupt(raw) && raw!="cancel"){Stop();return;}
        string s=prefs.Resolve(raw);
        if(s!="confirm" && s!="cancel" && s!="stop")lastRaw=raw;
        if(s=="stop") {Stop();return;}
        if(practice) {ShowText("Practice  ·  "+raw+"  →  "+s,5500);return;}
        if(s=="cancel" || s=="no") {guide.Clear();pending=null;if(action!=null)action.Cancel();ShowText("Cancelled");return;}
        if(busy) {ShowText("Busy · say cancel to interrupt");return;}
        if(s.Length==0 || s=="[unk]") {ShowText("Say that again");return;}
        if(target==null || target.Pid==Process.GetCurrentProcess().Id || target.Handle!=Desktop.GetForegroundWindow()) {
            ShowText("Focus changed · skipped");return;
        }
        bool confirming=s=="confirm" || s=="confirm action";
        if(guide.Active && (s=="first one" || s=="second one"))s=s=="first one"?"choose 1":"choose 2";
        if((guide.Active && confirming) || (!confirming && ScreenActions.Goal(s))){
            pending=null;selected=null;matches=null;
            busy=true;action=CancellationTokenSource.CreateLinkedTokenSource(token);
            try {
                ShowText(confirming?"Checking control…":"Looking at screen…",0);
                string report=await guide.Handle(s,target,action.Token);
                ShowText(report,guide.Active?0:3000);
            } catch(OperationCanceledException){guide.Clear();ShowText("Cancelled");}
            catch(Exception ex){guide.Clear();ShowText(ex.Message,3200);}
            finally{busy=false;action.Dispose();action=null;}
            return;
        }
        guide.Clear();
        if(s=="repeat that") {
            if(previousWindow==null || previousWindow.Handle!=target.Handle || (DateTime.UtcNow-previousAt).TotalSeconds>45 ||
                !new[]{"scroll down","scroll up","next tab","previous tab","zoom in","zoom out"}.Contains(previous)) {
                ShowText("No repeatable navigation");return;
            }
            s=previous;
        }
        if(s=="first one" || s=="second one") {
            int index=s=="first one"?0:1;
            if(matches==null || matches.Length<=index || matchWindow.Handle!=target.Handle ||
               matchWindow.Title!=target.Title || (DateTime.UtcNow-matchTime).TotalSeconds>20) {ShowText("No current choices");return;}
            selected=matches[index];s="click "+selected.Name;matches=null;
        } else if(s!="confirm" && s!="confirm action")selected=null;
        bool approved=false;
        if(s=="confirm" || s=="confirm action") {
            if(pending==null || DateTime.UtcNow>pendingUntil || pendingWindow.Handle!=target.Handle ||
                pendingWindow.Pid!=target.Pid || pendingWindow.Title!=target.Title) {
                pending=null;ShowText("Nothing to confirm");return;
            }
            s=pending;approved=true;
        }
        pending=null;
        if(!approved && s!="click this" && LiveCommands.NeedsApproval(s)) {
            if(s.Length>52) {ShowText("Use Advanced for long actions");return;}
            pending=s;pendingWindow=target;pendingUntil=DateTime.UtcNow.AddSeconds(10);
            ShowText("Say confirm  ·  "+s,0);return;
        }
        busy=true;
        action=CancellationTokenSource.CreateLinkedTokenSource(token);
        var stop=action.Token;
        try {
            if(s=="read this") {
                ShowText("Reading screen…",0);
                if(await Task.Run(()=>LiveScreen.Sensitive()))throw new Exception("Leave the protected field first");
                stop.ThrowIfCancellationRequested();ScreenActions.Check(target);
                var view=guide.Live==null?null:guide.Live.Read(target);
                string[] lines=view!=null && view.Lines!=null?view.Lines.Select(l=>l.Text).ToArray():
                    await Task.Run(async ()=>(await Vision.Inspect(target,stop)).Select(l=>l.Text).ToArray());
                stop.ThrowIfCancellationRequested();Desktop.Check(target,true);
                ShowText(lines.Length==0?"No readable text":String.Join("  ·  ",lines.Take(2)),6000);return;
            }
            if(s=="click this" || s=="show buttons" || (s.StartsWith("click ") && selected==null)) {
                var found=await Task.Run(()=>LiveCommands.Choices(s,target));
                stop.ThrowIfCancellationRequested();Desktop.Check(target,true);
                if(found.Length==0) {ShowText("No accessible match");return;}
                if(found.Length>1 || s=="show buttons") {
                    matches=found;matchWindow=target;matchTime=DateTime.UtcNow;
                    ShowText("1  "+found[0].Name+(found.Length>1?"   2  "+found[1].Name:""),7000);return;
                }
                selected=found[0];
                if(s=="click this" || !selected.Name.Equals(s.Substring(6),StringComparison.OrdinalIgnoreCase)) {
                    if(selected.Name.Length>40){ShowText("Use Advanced for long labels");selected=null;return;}
                    pending="click "+selected.Name;pendingWindow=target;pendingUntil=DateTime.UtcNow.AddSeconds(10);
                    ShowText("Say confirm  ·  "+pending,0);return;
                }
            }
            if(selected!=null && s.StartsWith("click ")) {
                var chosen=selected;selected=null;
                await Task.Run(()=>Desktop.Run(target,new System.Collections.Generic.List<Step>{new Step{Action="Click",Target=chosen}},stop,true));
                ShowText("✓  "+s);return;
            }
            if(s.StartsWith("assist ") || s.StartsWith("help me ")) {
                ShowText("Planning locally…",0);
                string goal=s.Substring(s.IndexOf(' ')+1);
                string plan=await Task.Run(()=>Planner.Suggest(goal,stop));
                stop.ThrowIfCancellationRequested();
                Desktop.Check(target,true);
                if(plan.Length>52)throw new Exception("Use Advanced for long actions");
                pending=plan;pendingWindow=target;pendingUntil=DateTime.UtcNow.AddSeconds(10);
                ShowText("Say confirm  ·  "+plan,0);return;
            }
            ShowText(s,0);
            string done=await Task.Run(()=>LiveCommands.Apply(s,target,stop));
            if(guide.Live!=null)guide.Live.Invalidate();
            previous=s;previousWindow=target;previousAt=DateTime.UtcNow;
            ShowText("✓  "+done);
        } catch(OperationCanceledException) {ShowText("Paused",0);}
        catch(ArgumentException) {ShowText("Unrecognized · "+s,2300);}
        catch(Exception ex) {ShowText(ex.Message,2700);}
        finally {busy=false;action.Dispose();action=null;}
    }
    void Options() {
        var menu=new ContextMenuStrip{ShowImageMargin=true,Font=new Font("Segoe UI",10)};
        menu.Items.Add(session==null?"Listen    Ctrl+Alt+G":"Pause    Ctrl+Alt+G",null,(s,e)=>Toggle());
        menu.Items.Add(new ToolStripSeparator());
        var devices=new ToolStripMenuItem("Microphone");
        for(int i=-1;i<WaveIn.DeviceCount;i++) {
            int number=i;
            var item=new ToolStripMenuItem(i==-1?"Windows default":WaveIn.GetCapabilities(i).ProductName);
            item.Checked=device==i;
            item.Click+=(s,e)=>{Stop();prefs.Device=device=number;SavePrefs();ShowText("Mic changed · press play");};
            devices.DropDownItems.Add(item);
        }
        menu.Items.Add(devices);
        menu.Items.Add("Voice, calibration and shortcuts…",null,(s,e)=>{
            Stop();using(var edit=new VoiceOptions(prefs,lastRaw))edit.ShowDialog();
            if(prefs.Wake && mode!=3) {mode=prefs.Mode=3;key=null;SavePrefs();}
            ShowText("Press play to listen",0);
        });
        var rehearsal=new ToolStripMenuItem("Practice · local, no actions"){Checked=practice};
        rehearsal.Click+=(s,e)=>{
            Stop();practice=!practice;
            if(practice) {if(mode==2 || mode==4)mode=prefs.Mode=3;key=null;}
            ShowText(practice?"Practice · press play":"Actions on · press play",0);
        };
        menu.Items.Add(rehearsal);
        var liveView=new ToolStripMenuItem("Live screen · local"){Checked=prefs.LiveView};
        liveView.Click+=(s,e)=>{
            prefs.LiveView=!prefs.LiveView;SavePrefs();EndLive();
            if(prefs.LiveView && session!=null && !session.IsCancellationRequested && !practice && !Preview)
                guide.Live=new LiveScreen();
            ShowText(guide.Live!=null?"Live screen on":prefs.LiveView?"Live on next start":"Screen on request");
        };
        menu.Items.Add(liveView);
        menu.Items.Add("Screen guide · say “show numbers”",null,(s,e)=>{
            Stop();
            MessageBox.Show("Say “show numbers” or “screen dikhao” to inspect the active window. Say “choose three” or “more choices”.\n\nTry “I want to change my profile picture” or “click Settings then click Appearance”. Glide proposes a visible control. Check its label and say “confirm action” or “cancel”.\n\nScreen text stays local. Nearby speech can trigger requests. Ctrl+Alt+X pauses Glide.","Glide screen guide");
        });
        string[] names={"Fast English · offline",SpeechService.HasTurbo?"Whisper Large v3 Turbo · Hindi · slow":"Whisper Base · local","Groq Whisper · cloud…","Hinglish + English · automatic","Sarvam Saaras v4 · cloud…","Quick commands + Whisper · local"};
        for(int i=0;i<names.Length;i++) {
            int index=i;
            var item=new ToolStripMenuItem(names[i]){Checked=mode==i,Enabled=prefs.Wake?i==3:(!practice || (i!=2 && i!=4))};
            item.Click+=(s,e)=>{
                Stop();
                bool online=index==2 || index==4;
                if(online && !CloudKey(index==4?"Sarvam":"Groq"))return;
                mode=index;prefs.Mode=index;if(!online)key=null;SavePrefs();ShowText("Press play to listen",0);
            };
            menu.Items.Add(item);
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("What can I say?",null,(s,e)=>{
            Stop();MessageBox.Show("Say one command at a time.\n\nVolume up · Awaaz kam karo · Play pause · Agla gana\nOpen Brave · Open Chrome · Open downloads · Open settings\nShow desktop · Switch window · Move left · Maximize window\nOpen task manager · Open Bluetooth · Open sound settings\nScroll down · Naya tab kholo · Zoom in · Select all\nType hello world · Find budget · Click Refresh\nOpen YouTube · Search GitHub for voice tools\n\nClose tab, close window and take screenshot require confirmation.\nSay stop or use Ctrl+Alt+X to pause. Ctrl+Alt+G resumes.","Glide");
        });
        menu.Items.Add("Advanced panel",null,(s,e)=>{Stop();new App().Show();});
        menu.Items.Add("Quit Glide",null,(s,e)=>Close());
        menu.Closed+=(s,e)=>Post(menu.Dispose);
        menu.Show(this,new Point(Width/2-100,Height+4));
    }
    void SavePrefs(){try{prefs.Save();}catch(Exception e){ShowText(e.Message);}}
    bool CloudKey(string provider) {
        using(var f=new Form{Text=provider+" speech",ClientSize=new Size(408,158),StartPosition=FormStartPosition.CenterScreen,
            FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,TopMost=true}) {
            f.Controls.Add(new Label{Text="Detected speech will be sent to "+provider+" for transcription. Charges may apply. Enter your "+provider+" API key below. It stays in memory for this session.",Bounds=new Rectangle(15,12,380,56)});
            var box=new TextBox{UseSystemPasswordChar=true,Bounds=new Rectangle(15,72,378,26)};
            var ok=new Button{Text="Enable cloud speech",Bounds=new Rectangle(215,110,178,31),DialogResult=DialogResult.OK};
            f.Controls.Add(box);f.Controls.Add(ok);
            if(f.ShowDialog()!=DialogResult.OK || box.Text.Trim().Length<12)return false;
            key=box.Text.Trim();return true;
        }
    }
}
}
