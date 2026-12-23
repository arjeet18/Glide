using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using Glide;
class Guide:Form {
    Label stage=new Label(),prompt=new Label(),detail=new Label();
    ProgressBar volume=new ProgressBar();
    CancellationTokenSource stop=new CancellationTokenSource();
    Preferences prefs=Preferences.Load();
    volatile int peak;
    string[] lines={"Bhai, YouTube kholo","Neeche scroll karo","Naya tab kholo","Agla tab","Open Notepad","Select all","Upar scroll karo","GitHub kholo"};
    string[] intents={"open youtube","scroll down","new tab","next tab","open notepad","select all","scroll up","open github"};
    [STAThread]static void Main(string[] args){
        Application.EnableVisualStyles();
        bool first;
        Mutex guard;
        try {guard=new Mutex(false,@"Local\GlideVoiceBar",out first);}
        catch(UnauthorizedAccessException){MessageBox.Show("Could not verify that Glide is closed. Quit Glide and try again.","Glide");return;}
        using(var instance=guard){
            if(!first){MessageBox.Show("Quit the Glide bar or other practice window before testing.","Glide");return;}
            Application.Run(args.Contains("--live")?(Form)new LiveCheck():new Guide());
        }
    }
    public Guide(){
        Text="Glide  •  Personal voice test";TopMost=true;StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(620,255);
        BackColor=Color.FromArgb(16,22,30);ForeColor=Color.White;
        foreach(var l in new[]{stage,prompt,detail}){Controls.Add(l);l.TextAlign=ContentAlignment.MiddleCenter;}
        stage.SetBounds(10,14,600,40);stage.Font=new Font("Segoe UI",14,FontStyle.Bold);
        prompt.SetBounds(10,58,600,79);prompt.Font=new Font("Segoe UI",26,FontStyle.Bold);
        detail.SetBounds(10,170,600,74);detail.Font=new Font("Segoe UI",12);
        Controls.Add(volume);volume.SetBounds(70,150,480,9);
        FormClosing+=(s,e)=>stop.Cancel();Shown+=async(s,e)=>{try{await Run();}catch(Exception ex){Console.WriteLine(ex.Message);if(!IsDisposed) {prompt.Text="Test paused";detail.Text=ex.Message;}}};
    }
    void ShowCue(string title,string line,string info,bool speak=false){
        stage.ForeColor=speak?Color.Aquamarine:Color.Gold;stage.Text=title;prompt.Text=line;detail.Text=info;
        Console.WriteLine(title+" / "+line+" / "+info);
    }
    byte[] Trim(byte[] audio,double room) {
        int first=-1,last=0;
        for(int i=0;i+640<=audio.Length;i+=640) {
            double e=0;for(int j=i;j<i+640;j+=2){double x=BitConverter.ToInt16(audio,j);e+=x*x;}
            if(Math.Sqrt(e/320)>Math.Max(55,room*2.4)){if(first<0)first=i;last=i+640;}
        }
        if(first<0)return new byte[0];
        int from=Math.Max(0,first-9600),to=Math.Min(audio.Length,last+7680);
        return audio.Skip(from).Take(to-from).ToArray();
    }
    async Task Run(){
        var token=stop.Token;
        ShowCue("GLIDE   /   NO ACTIONS","Stay quiet","Measuring the room. Wait for green to speak.");
        await Task.Delay(3000,token);
        double room=await Task.Run(()=>VoiceOptions.Measure(prefs.Device,1800));
        Console.WriteLine("Room "+room);
        var clips=new List<byte[]>();
        var meter=new System.Windows.Forms.Timer{Interval=80};
        meter.Tick+=(s,e)=>volume.Value=peak;meter.Start();
        var samples=new List<byte>();
        using(var mic=new NAudio.Wave.WaveInEvent{DeviceNumber=prefs.Device,WaveFormat=new NAudio.Wave.WaveFormat(16000,16,1),BufferMilliseconds=40}) {
        mic.DataAvailable+=(s,e)=>{
            lock(samples)samples.AddRange(e.Buffer.Take(e.BytesRecorded));
            double energy=0;for(int j=0;j+1<e.BytesRecorded;j+=2){double x=BitConverter.ToInt16(e.Buffer,j);energy+=x*x;}
            peak=Math.Min(100,(int)Math.Sqrt(energy/Math.Max(1,e.BytesRecorded/2))/30);
        };
        mic.StartRecording();
        for(int i=0;i<lines.Length;i++) {
            peak=0;
            ShowCue("WAIT   •   "+(i+1)+" / "+lines.Length,lines[i],"Get ready…");
            await Task.Delay(1500,token);
            ShowCue("SPEAK   •   "+(i+1)+" / "+lines.Length,lines[i],"Say this once. You have four seconds.",true);
            await Task.Delay(4200,token);
            byte[] audio;lock(samples){audio=samples.ToArray();samples.Clear();}
            token.ThrowIfCancellationRequested();
            var clip=Trim(audio,room);
            Console.WriteLine("Audio "+i+" total "+audio.Length/32+" ms, active "+clip.Length/32+" ms");
            clips.Add(clip);
        }
        mic.StopRecording();
        }
        meter.Stop();meter.Dispose();volume.Value=0;
        ShowCue("MIC OFF   •   LOCAL ONLY","Checking phrases…","Comparing recognition engines. No commands will run.");
        int score=0;
        await Task.Run(()=>{
            using(var en=new Offline.Decoder())
            using(var hi=new Offline.Decoder(true))
            for(int i=0;i<clips.Count;i++) {
                token.ThrowIfCancellationRequested();
                byte[] clip=clips[i];if(clip.Length<6400)continue;
                var t=Stopwatch.StartNew();
                string a=Offline.CommandVoice(clip,false),b=Offline.CommandVoice(clip,true);
                long ms=t.ElapsedMilliseconds;
                string c=en.Feed(clip,true),d=hi.Feed(clip,true);
                string plain=Language.Choose(c,d,prefs);
                string shortForm=Language.Recover(Language.Recover(plain,b,prefs),a,prefs);
                bool ok=prefs.Resolve(shortForm)==intents[i];
                if(ok)score++;
                Console.WriteLine("Prompt "+(i+1)+" matched="+ok+" restricted decode="+ms+"ms");
            }
        });
        if(score>0 && room>0 && room<300) {
            var settings=Preferences.Load();settings.Sensitivity=room<100?.32f:.4f;settings.Save();
        }
        ShowCue("MIC OFF   •   GLIDE",score+" / "+lines.Length+" matched","Test complete. No audio saved.");
        await Task.Delay(3000);Close();
    }
}

class LiveCheck:Form {
    readonly Label title=new Label(),phrase=new Label(),hint=new Label();
    readonly Button start=new Button();
    readonly ProgressBar level=new ProgressBar();
    readonly CancellationTokenSource stop=new CancellationTokenSource();
    readonly string[] prompts={"Bhai YouTube kholo","Scroll down","Open Notepad","Agla tab","Select all","GitHub kholo","Zoom in","Naya tab kholo","Open Google","Upar scroll karo","Previous tab","Google kholo","Open calculator","Neeche scroll karo","Next tab","Notepad kholo","Zoom out","Pichhla tab","Scroll up","Open YouTube"};
    readonly string[] expected={"open youtube","scroll down","open notepad","next tab","select all","open github","zoom in","new tab","open google","scroll up","previous tab","open google","open calculator","scroll down","next tab","open notepad","zoom out","previous tab","scroll up","open youtube"};
    readonly Preferences p=Preferences.Load();
    readonly List<string> log=new List<string>();
    readonly string path=System.IO.Path.Combine(Application.StartupPath,"live-check.txt");
    volatile int meter;
    bool active,heard;
    int index,score;
    Stopwatch timer=new Stopwatch();
    public LiveCheck(){
        Text="Glide   /   Live voice check";TopMost=true;StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(620,300);BackColor=Color.FromArgb(17,24,35);ForeColor=Color.White;
        foreach(var l in new[]{title,phrase,hint}){Controls.Add(l);l.TextAlign=ContentAlignment.MiddleCenter;}
        title.SetBounds(10,12,600,38);title.Font=new Font("Segoe UI",13,FontStyle.Bold);title.ForeColor=Color.Aquamarine;
        phrase.SetBounds(10,52,600,84);phrase.Font=new Font("Segoe UI",26,FontStyle.Bold);
        level.SetBounds(80,143,460,9);Controls.Add(level);
        hint.SetBounds(16,158,588,70);hint.Font=new Font("Segoe UI",11);
        start.SetBounds(225,233,170,44);start.Text="Start";start.BackColor=Color.Teal;start.Font=new Font("Segoe UI",12);Controls.Add(start);
        title.Text="MIC OFF    /    LOCAL ONLY";phrase.Text="20 voice commands";
        hint.Text="Say each phrase once when you see SPEAK. No actions will run.\nOnly scores and command labels are saved. Close anytime to stop.";
        FormClosing+=(s,e)=>stop.Cancel();
        start.Click+=async(s,e)=>{
            if(stop.IsCancellationRequested){Close();return;}
            start.Enabled=false;start.Text="Preparing…";phrase.Text="Loading speech models";title.Text="PLEASE WAIT";
            p.Mode=5;p.Wake=false;
            var tick=new System.Windows.Forms.Timer{Interval=80};
            tick.Tick+=(a,b)=>{
                level.Value=Math.Max(0,Math.Min(100,meter));
                if(active && timer.ElapsedMilliseconds>(heard?9500:6000))Finish("");
            };
            tick.Start();
            try {
                Save("Starting");
                using(var service=new SpeechService(null,false,"base.bin")){
                    await Task.Run(()=>{
                        service.Prepare(stop.Token);
                        Offline.Stream(p.Device,stop.Token,n=>meter=n,(raw,w)=>Post(()=>Finish(p.Resolve(raw))),msg=>Post(()=>{
                            if(msg=="Listening" && index==0 && !active && !timer.IsRunning){timer.Start();Next();}
                            if(active && msg=="Listening…"){heard=true;hint.Text="Hearing you…";}
                            if(active && msg=="Understanding…")hint.Text="Checking locally…";
                        }),service.Recognize,p);
                    });
                }
            }catch(OperationCanceledException){}catch(Exception ex){if(!IsDisposed){phrase.Text="Check stopped";hint.Text=ex.Message;}}
            finally {tick.Dispose();stop.Cancel();if(!IsDisposed){title.Text="MIC OFF    /    LOCAL ONLY";level.Value=0;start.Enabled=true;start.Text="Close";}}
        };
    }
    void Post(Action action){if(!stop.IsCancellationRequested && IsHandleCreated)try{BeginInvoke(new Action(()=>{if(!stop.IsCancellationRequested)action();}));}catch(InvalidOperationException){}}
    void Save(string state){System.IO.File.WriteAllLines(path,new[]{state+" "+score+"/"+index}.Concat(log));}
    async void Next(){
        active=false;
        title.Text="GET READY    /    "+(index+1)+" of 20";title.ForeColor=Color.Gold;
        phrase.Text=prompts[index];hint.Text="Wait for green";start.Text=score+" matched";
        await Task.Delay(1100);if(stop.IsCancellationRequested)return;
        heard=false;active=true;timer.Restart();title.Text="SPEAK    /    "+(index+1)+" of 20";title.ForeColor=Color.Aquamarine;hint.Text="Say this once, then pause.";
    }
    async void Finish(string result){
        if(!active)return;
        active=false;
        bool correct=result==expected[index];
        if(correct)score++;
        string label=expected.Contains(result)?result:result==""?(heard?"unresolved":"no speech"):"other";
        log.Add((index+1)+" "+expected[index]+" => "+label);
        index++;Save(index==20?"Complete":"Running");
        title.Text=correct?"MATCH":"MISSED";hint.Text=label;title.ForeColor=correct?Color.Aquamarine:Color.Salmon;
        if(index==20){phrase.Text=score+" / 20 matched";hint.Text="No commands executed. No audio saved.";stop.Cancel();return;}
        await Task.Delay(650);if(!stop.IsCancellationRequested)Next();
    }
}
