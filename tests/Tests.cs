using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Glide;

class Tests {
    static int count, failures;
    static void Assert(bool ok,string label) {
        if(!ok) throw new Exception(label);
        Console.WriteLine("PASS "+label); count++;
    }
    static void Reject(Action fn,string label) {
        try {fn();} catch(ArgumentException) {Assert(true,label);return;}
        throw new Exception(label);
    }
    [STAThread] static int Main() {
        if(Environment.GetEnvironmentVariable("GLIDE_PREVIEW")=="1") {
            Application.EnableVisualStyles();
            using(var dialog=new VoiceOptions(new Preferences(),"test")) {
                dialog.Show();dialog.Refresh();
                using(var image=new System.Drawing.Bitmap(dialog.Width,dialog.Height)) {
                    dialog.DrawToBitmap(image,new System.Drawing.Rectangle(0,0,image.Width,image.Height));
                    image.Save("bin/options.png",System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            using(var bar=new Bar{Preview=true}) {
                var timer=new System.Windows.Forms.Timer{Interval=6500};
                timer.Tick+=(s,e)=>{
                    using(var bmp=new System.Drawing.Bitmap(bar.Width,bar.Height)) {
                        bar.DrawToBitmap(bmp,bar.ClientRectangle);
                        using(var canvas=new System.Drawing.Bitmap(bar.Width+20,bar.Height+20))
                        using(var g=System.Drawing.Graphics.FromImage(canvas)) {
                            g.Clear(System.Drawing.Color.White);
                            g.TranslateTransform(10,10);g.SetClip(bar.Region,System.Drawing.Drawing2D.CombineMode.Replace);
                            g.DrawImageUnscaled(bmp,0,0);
                            canvas.Save("bin/preview.png",System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    Console.WriteLine("Bar location: "+bar.Bounds);bar.Close();
                };timer.Start();
                Application.Run(bar);
            }
            return 0;
        }
        Multilingual.Contract();
        ScreenChecks.Routes();
        if(Environment.GetEnvironmentVariable("GLIDE_LIVE")=="1")return LiveChecks.Run();
        if(Environment.GetEnvironmentVariable("GLIDE_SCREEN")=="1")return ScreenChecks.Run();
        Multilingual.LaptopChecks();
        if(Environment.GetEnvironmentVariable("GLIDE_LAPTOP")=="1"){
            Task.Run((Action)Multilingual.LaptopVoice).GetAwaiter().GetResult();return 0;
        }
        if(Environment.GetEnvironmentVariable("GLIDE_CHALLENGE")=="1"){
            try {Task.Run((Action)Multilingual.Challenge).GetAwaiter().GetResult();
                Task.Run((Action)Multilingual.Interruption).GetAwaiter().GetResult();
            }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
            return 0;
        }
        if(Environment.GetEnvironmentVariable("GLIDE_COMPARE")=="1"){
            try {Task.Run((Action)Multilingual.Compare).GetAwaiter().GetResult();}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
            return 0;
        }
        VoiceTests.Features();
        if(Environment.GetEnvironmentVariable("GLIDE_PACED")=="1") {
            try {Task.Run((Action)VoiceTests.Paced).GetAwaiter().GetResult();}catch(Exception ex){Console.Error.WriteLine(ex);failures++;}
        }
        if(Environment.GetEnvironmentVariable("GLIDE_SOUND")=="1") {
            try { Task.Run((Action)VoiceTests.Sound).GetAwaiter().GetResult(); }
            catch(Exception ex){Console.Error.WriteLine(ex);failures++;}
        }
        var list=new List<ControlRef>{new ControlRef{Id=1,Name="Save"},new ControlRef{Id=2,Name="Save"}};
        Func<string,List<Step>> parse=s=>Commands.Parse(s,list);
        Assert(parse("Please select all and then COPY").Count==2,"sequence");
        Assert(parse("find then type Hi then enter")[1].Text=="Hi then enter","literal text");
        Assert(parse("click #2")[0].Target==list[1],"exact id");
        Assert(Planner.Normalize("Could you copy everything?")=="select all then copy","natural language");
        Assert(Planner.Normalize("search for Tuesday")=="find then type Tuesday","find phrase");
        Assert(Planner.Normalize("type Copy everything")=="type Copy everything","no dictation rewrite");
        Reject(()=>parse("click save"),"ambiguous control");
        Reject(()=>parse("click #3"),"missing id");
        Reject(()=>parse("type hi\nenter"),"line breaks");
        Reject(()=>parse("copy then click #1"),"mixed click");
        Reject(()=>parse("launch cmd"),"unknown verb");
        Reject(()=>parse("tab then tab then tab then tab then tab then tab then tab"),"step limit");
        Reject(()=>parse("type "+new string('a',1000)),"length");
        foreach(string key in Commands.Keys.Keys) if(parse(key)[0].Action!=key) throw new Exception(key);
        var time=Stopwatch.StartNew();
        for(int i=0;i<10000;i++) parse("select all then copy");
        Console.WriteLine("10000 parses in "+time.ElapsedMilliseconds+" ms");
        var app=new App();
        using(var bar=new Bar()) {
            Assert(bar.Height==44 && bar.TopMost && !bar.ShowInTaskbar,"compact voice bar");
        }
        Assert(LiveCommands.Normalize("नीचे स्क्रॉल करो")=="scroll down","Hindi scroll");
        Assert(LiveCommands.Normalize("YouTube kholo")=="open youtube","Hinglish navigation");
        Assert(LiveCommands.Web("search github for voice tools")=="https://github.com/search?q=voice%20tools","encoded search");
        Assert(LiveCommands.Normalize("open youtube and search for live music")=="search youtube for live music","spoken search");
        Assert(LiveCommands.Normalize("type Hello then enter")=="type Hello then enter","live literal dictation");
        Assert(LiveCommands.NeedsApproval("press button Delete") && LiveCommands.NeedsApproval("press enter"),"alternative wording review");
        Assert(LiveCommands.NeedsApproval("click send") && !LiveCommands.NeedsApproval("scroll up"),"risk review");
        app.CreateControl();
        Assert(app.Controls.Count>=15,"form construction"); app.Dispose();
        if(Environment.GetEnvironmentVariable("GLIDE_MEDIA")=="1") {
            try { Task.Run((Action)Media.Check).GetAwaiter().GetResult(); } catch(Exception ex) { Console.Error.WriteLine(ex); failures++; }
        }
        if(Environment.GetEnvironmentVariable("GLIDE_AI")=="1") {
            try {
                var expected=new Dictionary<string,string>{{"copy all the text","select all then copy"},
                    {"open a fresh browser tab","new tab"},{"move down one page","scroll down"}};
                foreach(string request in expected.Keys) {
                    time.Restart();
                    string plan=Planner.Suggest(request,CancellationToken.None);
                    Console.WriteLine("Model: "+request+" => "+plan+" ("+time.ElapsedMilliseconds+" ms)");
                    Assert(parse(plan).Count>0 && plan==expected[request],"expected plan");
                }
            } catch(Exception ex) {Console.Error.WriteLine(ex); failures++;}
            finally {Planner.Close();}
        }
        if(Environment.GetEnvironmentVariable("GLIDE_INTERACTIVE")=="1") Integration();
        Console.WriteLine(count+" main assertions passed, "+failures+" failed suites");
        if(failures!=0)Environment.Exit(1);
        return 0;
    }
    static void Integration() {
        var f=new Form{Text="Glide disposable test"};
        var edit=new TextBox{Dock=DockStyle.Top};
        var button=new Button{Text="Fixture action",Dock=DockStyle.Bottom};
        int clicked=0; button.Click+=(s,e)=>clicked++;
        f.Controls.Add(edit); f.Controls.Add(button);
        f.Shown+=async (s,e)=>{
            try {
                f.Activate(); edit.Focus();
                for(int i=0;i<600 && Desktop.GetForegroundWindow()!=f.Handle;i++) await Task.Delay(100);
                await Task.Delay(300);
                var w=new WindowRef{Handle=f.Handle,Title=f.Text,Pid=(uint)Process.GetCurrentProcess().Id};
                f.KeyPreview=true;
                var received=new TaskCompletionSource<long>();
                var clock=new Stopwatch();
                f.KeyDown+=(sender,key)=>{if(key.KeyCode==Keys.F11){key.Handled=true;received.TrySetResult(clock.ElapsedMilliseconds);}};
                bool shortcut=Environment.GetEnvironmentVariable("GLIDE_CHORD")=="1";
                f.Resize+=(sender,args)=>{if(!shortcut && f.WindowState==FormWindowState.Maximized)received.TrySetResult(clock.ElapsedMilliseconds);};
                string request=shortcut?"full screen":"maximize window";
                byte[] clip=await Task.Run(()=>VoiceTests.Make(request,"en",16000));
                int last=clip.Length-2;
                while(last>2 && Math.Abs((int)BitConverter.ToInt16(clip,last))<150)last-=2;
                var prefs=new Preferences{Mode=5};
                await Task.Run(()=>Offline.Stream(-1,CancellationToken.None,n=>{},(raw,target)=>{
                    string command=prefs.Resolve(raw);
                    if(target.Handle!=w.Handle || command!=prefs.Resolve(request))throw new Exception("Unexpected test target or intent");
                    LiveCommands.Apply(command,w,CancellationToken.None);
                },msg=>{},null,prefs,submit=>{
                    clock.Start();
                    for(int offset=0;offset<clip.Length+32000;offset+=1280){
                        var frame=new byte[1280];
                        if(offset<clip.Length)Buffer.BlockCopy(clip,offset,frame,0,Math.Min(frame.Length,clip.Length-offset));
                        int delay=offset/32+40-(int)clock.ElapsedMilliseconds;
                        if(delay>0)Thread.Sleep(delay);
                        submit(frame);
                    }
                }));
                Assert(received.Task.IsCompleted,"voice to "+request+" in disposable window");
                Console.WriteLine("End of synthetic speech to "+request+" received "+(received.Task.Result-last/32)+" ms");
                f.WindowState=FormWindowState.Normal;
                await Task.Delay(200);
                var controls=await Task.Run(()=>Desktop.Scan(w));
                var step=Commands.Parse("click Fixture action",controls);
                var point=button.PointToScreen(new System.Drawing.Point(10,10));
                var hover=await Task.Run(()=>LiveCommands.Choices("click this",w,point));
                Assert(hover.Length==1 && hover[0].Name=="Fixture action","point and speak hit test");
                Assert(step[0].Target!=null,"scan and match");
                var cancelled=new CancellationToken(true);
                try { Desktop.Run(w,step,cancelled); throw new Exception("missed cancellation"); }
                catch(OperationCanceledException) { Assert(clicked==0,"cancel before dispatch"); }
                w.Title="stale";
                try { Desktop.Run(w,step,CancellationToken.None); throw new Exception("missed stale title"); }
                catch(Exception ex) { Assert(ex.Message.StartsWith("Title changed"),"stale title"); }
                w.Title=f.Text;
                await Task.Run(()=>Desktop.Run(w,step,CancellationToken.None));
                Assert(clicked==1,"invoke button once");
                edit.Focus();
                await Task.Run(()=>Desktop.Run(w,Commands.Parse("type Café + {hi}",controls),CancellationToken.None));
                Assert(edit.Text=="Café + {hi}","literal Unicode input");
                await Task.Run(()=>Desktop.Run(w,Commands.Parse("select all",controls),CancellationToken.None));
                Assert(edit.SelectedText==edit.Text,"selection shortcut");
                var durations=new List<double>();
                for(int i=0;i<20;i++) {
                    var t=Stopwatch.StartNew();
                    var plan=Commands.Parse("select all then type Report "+i,controls);
                    int verified=await Task.Run(()=>Desktop.Run(w,plan,CancellationToken.None));
                    durations.Add(t.Elapsed.TotalMilliseconds);
                    if(verified!=2 || edit.Text!="Report "+i) throw new Exception("Replacement failed");
                }
                durations.Sort();
                Console.WriteLine("20 verified replacements p50 {0:F1} ms p95 {1:F1} ms",durations[9],durations[18]);
                Assert(edit.Text=="Report 19","repeated replacements");
                var lines=await Task.Run(async ()=>{
                    using(var b=Vision.Capture(w)) return await Vision.Read(b);
                });
                Console.WriteLine("Window OCR: "+String.Join(" ",lines));
                Assert(String.Join(" ",lines).Contains("Report"),"window OCR");
                if(Media.SelectAudio!=null) {
                    var voiceTimer=Stopwatch.StartNew();
                    var decoded=await Task.Run(()=>Offline.Transcribe(Media.SelectAudio,false));
                    var outcome=await Task.Run(()=>LiveCommands.Apply(LiveCommands.Normalize(decoded),w,CancellationToken.None));
                    Assert(outcome=="select all" && edit.SelectedText=="Report 19","audio to verified selection "+voiceTimer.ElapsedMilliseconds+" ms");
                }
            } catch(Exception ex) {Console.Error.WriteLine(ex); failures++;}
            finally { f.Close(); }
        };
        Application.Run(f);
    }
}
