using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using Windows.Media.SpeechSynthesis;
using NAudio.Wave;
using Glide;
public class VoiceTests {
    static void Expect(bool ok,string name) {
        if(!ok)throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    public static byte[] Make(string phrase,string lang,int rate) {
        using(var synth=new SpeechSynthesizer())
        using(var stream=new MemoryStream()) {
            var voice=SpeechSynthesizer.AllVoices.FirstOrDefault(v=>v.Language.StartsWith(lang));
            if(voice==null)throw new Exception("Missing "+lang+" voice");
            synth.Voice=voice;
            var op=synth.SynthesizeTextToStreamAsync(phrase);
            while(op.Status==Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(10);
            using(var audio=op.GetResults())
            using(var reader=new Windows.Storage.Streams.DataReader(audio)) {
                var load=reader.LoadAsync((uint)audio.Size);
                while(load.Status==Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(10);
                var bytes=new byte[load.GetResults()];
                reader.ReadBytes(bytes);
                using(var wav=new WaveFileReader(new MemoryStream(bytes))) {
                    var resampled=new NAudio.Wave.SampleProviders.WdlResamplingSampleProvider(wav.ToSampleProvider(),rate);
                    var pcm=new NAudio.Wave.SampleProviders.SampleToWaveProvider16(resampled);
                    var buffer=new byte[4096];int n;
                    while((n=pcm.Read(buffer,0,buffer.Length))>0)stream.Write(buffer,0,n);
                }
            }
            return stream.ToArray();
        }
    }
    public static void Features() {
        var p=new Preferences();
        Expect(p.Resolve(Language.Recover("unclear phrase","गिट हब खोलो",p))=="open github","full Hindi GitHub command recovered");
        Expect(Language.Recover("unclear","down",p)=="unclear","partial command rejected");
        Expect(Language.Recover("unclear","new tab",p)=="unclear","ambiguous tab rejected");
        Expect(Language.Recover("select all","गिट हब खोलो",p)=="select all","known command preserved");
        Expect(p.Resolve("Bhai YouTube kholo")=="open youtube","Hinglish prefix");
        Expect(p.Resolve("भाई यूट्यूब खोल दो")=="open youtube","Hindi compound verb");
        Expect(p.Resolve("GitHub par glide search karo")=="search github for glide","mixed search");
        Expect(p.Resolve("ऊपर स्क्रॉल करो")=="scroll up","Hindi up");
        Expect(p.Resolve("अगला टैब")=="next tab","Hindi next tab");
        Expect(p.Resolve("Agla Teeb.")=="next tab","Romanized next tab");
        Expect(p.Resolve("start coding")=="open github","custom shortcut");
        Expect(p.Resolve("open get hub")=="open github","custom vocabulary");
        Expect(p.Resolve("type hello then enter")=="type hello then enter","literal isolation");
        var wake=new WakeState();string word="open github";
        Expect(!wake.Accept(ref word,true,false),"background rejection");
        word="Hey Glide, new tab";
        Expect(wake.Accept(ref word,true,false)&&word=="new tab","wake and act");
        word="hey glide";wake.Accept(ref word,true,false);word="open youtube";
        Expect(wake.Accept(ref word,true,false)&&!wake.Accept(ref word,true,false),"one-shot wake");
        word="stop";Expect(wake.Accept(ref word,true,false),"interrupt without wake");
        using(var echo=new EchoFilter(false)) {
            var random=new Random(73);var bytes=new byte[1280];double before=0,after=0;
            for(int i=0;i<640;i++) {
                short v=(short)random.Next(-9000,9000);
                echo.Push(v/32768f);before+=(double)v*v;
                Buffer.BlockCopy(BitConverter.GetBytes(v),0,bytes,i*2,2);
            }
            for(int i=0;i<320;i++)echo.Push(0);
            Expect(echo.Reduce(bytes),"delayed echo detected");
            for(int i=0;i<640;i++){double v=BitConverter.ToInt16(bytes,i*2);after+=v*v;}
            Expect(after<before*.05,"synthetic echo reduced");
        }
    }
    public static void Sound() {
        using(var noise=new NoiseFilter(true))
        using(var gate=new SpeechGate(.38f)) {
            Expect(gate.Available,"Silero loaded");
            var r=new Random(34);
            double e1=0,e2=0;
            for(int i=0;i<40;i++) {
                byte[] frame=new byte[3840];
                for(int j=0;j<frame.Length;j+=2) {
                    short x=(short)r.Next(-600,600);
                    frame[j]=(byte)x;frame[j+1]=(byte)(x>>8);e1+=x*x;
                }
                var clean=noise.Process(frame);
                for(int j=0;j<clean.Length;j+=2){double x=BitConverter.ToInt16(clean,j);e2+=x*x;}
                if(gate.Detect(clean))throw new Exception("Noise mistaken for speech");
            }
            Console.WriteLine("Noise energy remaining "+(3*e2/e1).ToString("P1"));
            Expect(3*e2<e1,"noise suppression and no false activation");
            var speech=Make("select all","en",48000);
            bool detected=false;
            using(var combined=new MemoryStream()) {
                for(int pos=0;pos<speech.Length+48000;pos+=3840) {
                    var frame=new byte[3840];
                    if(pos<speech.Length)Buffer.BlockCopy(speech,pos,frame,0,Math.Min(frame.Length,speech.Length-pos));
                    var clean=noise.Process(frame);
                    detected|=gate.Detect(clean);
                    combined.Write(clean,0,clean.Length);
                }
                Expect(detected && Offline.Transcribe(combined.ToArray(),true)=="select all","speech retained through RNNoise");
            }
        }
        var prefs=new Preferences();
        bool hi=Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"hindi"));
        using(var vad=new SpeechGate(.38f))
        using(var en=new Offline.Decoder())
        using(var hindi=hi?new Offline.ParallelDecoder():null) {
            var cases=new[]{"select all","copy","scroll down","new tab","stop","open notepad","type hello world",
                "यूट्यूब खोलो","नीचे स्क्रॉल करो","ऊपर स्क्रॉल करो","नया टैब खोलो","गूगल खोलो","रुको","नोटपैड खोलो",
                "zoom in","previous tab","भाई यूट्यूब खोलो","अगला टैब","ऊपर जाओ","Hey Glide, scroll down"};
            string[] expected={"select all","copy","scroll down","new tab","stop","open notepad","type hello world",
                "open youtube","scroll down","scroll up","new tab","open google","stop","open notepad",
                "zoom in","previous tab","open youtube","next tab","scroll up","scroll down"};
            int correct=0,completed=0,num=0;
            foreach(var phrase in cases) {
                var audio=Make(phrase,phrase[0]<128?"en":"hi",16000);
                var gate=new Endpoint(vad);string result="";var t=Stopwatch.StartNew();bool split=false;
                for(int i=0;i<audio.Length+24000;i+=1280) {
                    var part=new byte[1280];
                    if(i<audio.Length) Buffer.BlockCopy(audio,i,part,0,Math.Min(1280,audio.Length-i));
                    bool end=gate.Feed(part)!=null;
                    if(hindi!=null)hindi.Feed(part,false);
                    string a=en.Feed(part,end),b=hindi==null||!end?null:hindi.Feed(new byte[2],true);
                    if(!end)continue;
                    if(a=="hey glide" && phrase.StartsWith("Hey Glide")){split=true;continue;}
                    completed++;
                    result=prefs.Resolve(Language.Choose(a,b,prefs));
                    Console.WriteLine("{0} => {1} / {2} => {3} ({4}ms compute){5}",phrase,a,b,result,t.ElapsedMilliseconds,split?" split wake":"");
                    break;
                }
                if(result==expected[num++])correct++;
                if(result=="")Console.WriteLine("No command for "+phrase);
            }
            Console.WriteLine("Local fast route: "+correct+"/"+cases.Length+" exact intents; "+completed+" endpoints");
            Expect(completed>=18,"speech endpoints");
            if(hi)Expect(correct>=16,"bilingual smoke threshold");
        }
    }
    public static void Paced() {
        var p=new Preferences();
        if(Environment.GetEnvironmentVariable("GLIDE_QUICK")=="1")p.Mode=5;
        var phrases=new[]{"select all","गूगल खोलो","scroll down","नीचे स्क्रॉल करो","open notepad","रुको"};
        var expected=new[]{"select all","open google","scroll down","scroll down","open notepad","stop"};
        var waves=phrases.Select(s=>Make(s,s[0]<128?"en":"hi",16000)).ToArray();
        var ends=new double[waves.Length];var watch=new Stopwatch();
        var elapsed=new System.Collections.Generic.List<double>();int count=0;
        Offline.Stream(-1,System.Threading.CancellationToken.None,n=>{},(text,w)=>{
            double now=watch.Elapsed.TotalMilliseconds;
            int i=Array.IndexOf(expected,p.Resolve(text),count);
            if(i<0){Console.WriteLine("Unexpected: "+text);return;}
            count=i+1;elapsed.Add(now-ends[i]);
            Console.WriteLine("Paced {0} => {1} after {2:F0} ms",phrases[i],text,now-ends[i]);
        },s=>{if(s.Contains("skipped"))Console.WriteLine(s);},null,p,submit=>{
            watch.Start();int due=0;
            for(int k=0;k<waves.Length;k++) {
                var data=waves[k];int last=data.Length-2;
                while(last>2 && Math.Abs((int)BitConverter.ToInt16(data,last))<150)last-=2;
                ends[k]=due+last/32.0;
                for(int i=0;i<data.Length+32000;i+=1280) {
                    var part=new byte[1280];
                    if(i<data.Length)Buffer.BlockCopy(data,i,part,0,Math.Min(1280,data.Length-i));
                    due+=40;int delay=due-(int)watch.ElapsedMilliseconds;
                    if(delay>0)System.Threading.Thread.Sleep(delay);
                    submit(part);
                }
            }
        });
        elapsed.Sort();Console.WriteLine("Paced matches {0}/6",elapsed.Count);
        if(elapsed.Count>0)Console.WriteLine("Paced median {0:F0} ms, max {1:F0} ms",(elapsed[(elapsed.Count-1)/2]+elapsed[elapsed.Count/2])/2,elapsed.Last());
        Expect(elapsed.Count>=4,"paced voice route");
    }
}
