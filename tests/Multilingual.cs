using System;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using Glide;
public static class Multilingual {
    public static void LaptopChecks(){
        var p=new Preferences();
        Require(p.Resolve("Bhai volume badhao")=="volume up" && p.Resolve("आवाज कम करो")=="volume down","bilingual volume");
        Require(p.Resolve("sound on")=="unmute sound" && p.Resolve("mute sound")=="mute sound","explicit mute controls");
        Require(p.Resolve("Brave kholo")=="open brave" && p.Resolve("डाउनलोड खोलो")=="open downloads","app and folder");
        Require(p.Resolve("window badlo")=="switch window" && p.Resolve("अगला गाना")=="next song","switch and media");
        Require(p.Resolve("tab band karo")=="close tab" && LiveCommands.NeedsApproval("close tab") && LiveCommands.NeedsApproval("close window"),"protect close");
        Require(!Laptop.Known("open cmd.exe") && !Laptop.Known("open downloads then delete") && !Laptop.Known("open C:\\test.exe"),"reject arbitrary launch");
        Require(p.Resolve("do not close window")=="cancel" && p.Resolve("type volume up")=="type volume up","negation and dictation");
        Require(Language.Quick("volume up","अगला गाना",p)=="","reject conflicting actions");
        foreach(var s in new[]{"open brave","open chrome","open edge","open vs code","open firefox"})
            Console.WriteLine(s+" available="+(Laptop.ProgramPath(s)!=null));
    }
    public static void LaptopVoice(){
        var p=new Preferences();
        string[] samples={"volume up","volume down","show desktop","open file explorer","open settings","open downloads","open brave","open chrome","open task manager","switch window","maximize window","move left","play pause","next song","open documents","open pictures","open sound settings","open bluetooth","take screenshot","close tab","आवाज कम करो","अगला गाना","सेटिंग खोलो","क्रोम खोलो","डेस्कटॉप दिखाओ","विंडो बदलो"};
        int good=0,wrong=0;
        foreach(var phrase in samples){
            var wave=VoiceTests.Make(phrase,phrase[0]<128?"en":"hi",16000);
            string en=Offline.CommandVoice(wave,false),hi=Offline.CommandVoice(wave,true);
            string pick=p.Resolve(Language.Quick(en,hi,p));
            if(pick==p.Resolve(phrase))good++;else {
                if(pick!="")wrong++;
                Console.WriteLine(phrase+" | "+en+" | "+hi+" => "+pick);
            }
        }
        Console.WriteLine("Laptop commands "+good+"/"+samples.Length+" wrong="+wrong);
        Require(good>=20 && wrong==0,"laptop command threshold");
    }
    public static void Interruption() {
        var p=new Preferences{Mode=1};
        byte[] first=VoiceTests.Make("open calculator","en",16000),second=VoiceTests.Make("stop","en",16000);
        var started=new ManualResetEventSlim();var cancelled=new ManualResetEventSlim();var received=new List<string>();
        Offline.Stream(-1,CancellationToken.None,n=>{},(s,w)=>received.Add(s),s=>{},(wave,token)=>{
            started.Set();
            if(token.WaitHandle.WaitOne(5000))cancelled.Set();
            return "stale result";
        },p,submit=>{
            foreach(byte[] wave in new[]{first,second}) {
                var time=Stopwatch.StartNew();
                for(int i=0;i<wave.Length+24000;i+=1280) {
                    byte[] frame=new byte[1280];
                    if(i<wave.Length)Buffer.BlockCopy(wave,i,frame,0,Math.Min(frame.Length,wave.Length-i));
                    int pause=i/32-(int)time.ElapsedMilliseconds;
                    if(pause>0)Thread.Sleep(pause);
                    submit(frame);
                }
                if(wave==first)started.Wait(1800);
                else cancelled.Wait(1200);
            }
        });
        Require(started.IsSet && cancelled.IsSet && !received.Contains("stale result") && received.Contains("stop"),"interruption cancels outstanding transcription");
    }
    public static void Challenge() {
        var prefs=new Preferences();
        string[] phrases={"भाई यूट्यूब खोलो","नीचे स्क्रॉल करो","नया टैब खोलो","अगला टैब","Open Notepad","Select all","ऊपर स्क्रॉल करो","गिट हब खोलो",
            "आज मौसम अच्छा है","मेरी बात सुनो","I was looking at the clock","The next train is late","I watched a video on YouTube","I did not say open calculator",
            "Can you call me tomorrow","Nothing to do here","There is a notebook on the table","the window is open","Don't open Notepad","मुझे तब बताना","नहीं अभी नहीं"};
        string[] targets={"open youtube","scroll down","new tab","next tab","open notepad","select all","scroll up","open github"};
        int good=0,wrong=0,trigger=0,fallbackTriggers=0;
        var random=new Random(812);
        using(var fallback=new SpeechService(null)) {
        bool testFallback=Environment.GetEnvironmentVariable("GLIDE_FALLBACK")=="1";
        if(testFallback)fallback.Prepare(CancellationToken.None);
        foreach(int i in Enumerable.Range(0,phrases.Length)) {
            var wave=VoiceTests.Make(phrases[i],phrases[i][0]<128?"en":"hi",16000);
            for(int j=0;j+1<wave.Length;j+=2) {
                int v=BitConverter.ToInt16(wave,j)/2+random.Next(-80,81);
                wave[j]=(byte)v;wave[j+1]=(byte)(v>>8);
            }
            string english=Offline.CommandVoice(wave,false),hindi=Offline.CommandVoice(wave,true);
            string picked=prefs.Resolve(Language.Quick(english,hindi,prefs));
            Console.WriteLine("{0} | {1} | {2} | {3}",phrases[i],english,hindi,picked);
            if(i<targets.Length) {if(picked==targets[i])good++;else if(picked!="")wrong++;}
            else if(picked!="")trigger++;
            else if(testFallback) {
                string candidate=prefs.Resolve(fallback.Recognize(wave,CancellationToken.None));
                Console.WriteLine("Fallback | "+candidate);
                if(Language.Known(candidate) && candidate!="cancel" && candidate!="no")fallbackTriggers++;
            }
        }
        if(testFallback)Require(fallbackTriggers==0,"no unwanted fallback commands");
        }
        Console.WriteLine("Quick with added noise: {0}/8 correct, {1} wrong, {2}/13 unwanted triggers",good,wrong,trigger);
        Require(good==targets.Length && wrong==0 && trigger==0,"all challenge shortcuts correct");
    }
    static void Require(bool condition,string what) {
        if(!condition)throw new Exception(what);
        Console.WriteLine("PASS "+what);
    }
    public static void Contract() {
        string text=SpeechService.Fields("test",true);
        Require(text.Contains("codemix") && text.Contains("saaras:v4") && text.Contains("keyterms") &&
            !text.Contains("whisper"),"Sarvam multipart configuration");
        Require(SpeechService.ParseText("{\"transcript\":\"YouTube खोलो\"}",true)=="YouTube खोलो","code-mixed response");
        Require(SpeechService.ParseText("{\"text\":\"  Select all. \"}",false)=="Select all.","Whisper response");
        bool rejected=false;
        try { SpeechService.ParseText("{\"error\":\"bad\"}",true); }catch(System.IO.InvalidDataException){rejected=true;}
        Require(rejected,"invalid response rejection");
        Require(SpeechService.ContextFor(32000,256)==256 && SpeechService.ContextFor(320000,256)==540,"adapt to long speech");
        var p=new Preferences();
        Require(Language.Quick("new tab","टैब",p)=="","decline clipped tab");
        Require(Language.Quick("down","स्क्रोल",p)=="","decline one-word fragments");
        Require(Language.Quick("[unk]","गिट हब खोलो",p)=="गिट हब खोलो","recover Hindi GitHub");
        Require(p.Resolve("Bhai, YouTube खोलो।")=="open youtube","Hinglish app command");
        Require(p.Resolve("अगला tab pe jao")=="next tab","code-mixed tab navigation");
        Require(p.Resolve("स्क्रॉल down करो")=="scroll down","code-mixed scroll");
        Require(p.Resolve("टाइप करो Team meeting कल")=="type Team meeting कल","preserve mixed dictation");
        Require(p.Resolve("YouTube मत खोलो")=="cancel","reject negated request");
    }
    public static void Compare() {
        string[] phrases={"भाई यूट्यूब खोलो","नीचे स्क्रॉल करो","नया टैब खोलो","अगला टैब","Open Notepad",
            "Select all","ऊपर स्क्रॉल करो","गिट हब खोलो","गूगल खोलो","Zoom out","पिछला टैब","Open calculator"};
        string[] expected={"open youtube","scroll down","new tab","next tab","open notepad","select all",
            "scroll up","open github","open google","zoom out","previous tab","open calculator"};
        var options=new Preferences();
        var clips=phrases.Select(s=>VoiceTests.Make(s,s[0]<128?"en":"hi",16000)).ToArray();
        bool quick=Environment.GetEnvironmentVariable("GLIDE_QUICK")=="1";
        var name=quick?"base.bin":Environment.GetEnvironmentVariable("GLIDE_MODEL")??"base.bin";
        int context=int.Parse(Environment.GetEnvironmentVariable("GLIDE_CTX")??"256");
        string language=Environment.GetEnvironmentVariable("GLIDE_LANG")??"auto";
        var clock=Stopwatch.StartNew();
        using(var service=new SpeechService(null,false,name,context,language)) {
            service.Prepare(CancellationToken.None);
            Console.WriteLine("Loaded {0} ctx {1} language {2} in {3} ms",name,context,language,clock.ElapsedMilliseconds);
            int exact=0;var durations=new List<long>();
            for(int i=0;i<clips.Length;i++) {
                clock.Restart();
                string transcript=quick?Language.Quick(Offline.CommandVoice(clips[i],false),
                    Offline.CommandVoice(clips[i],true),options):"";
                if(String.IsNullOrWhiteSpace(transcript))transcript=service.Recognize(clips[i],CancellationToken.None);
                long ms=clock.ElapsedMilliseconds;
                string command=options.Resolve(transcript);
                if(command==expected[i])exact++;
                Console.WriteLine("{0} | {1} | {2} | {3} | {4} ms",command==expected[i]?"MATCH":"MISS",phrases[i],transcript,command,ms);
                durations.Add(ms);
            }
            durations.Sort();
            Console.WriteLine("Summary {0}: {1}/{2}, median {3} ms max {4} ms",quick?"Quick + Base":name,exact,clips.Length,(durations[5]+durations[6])/2,durations.Last());
            Require(quick?exact>=8:exact>0,"minimum intent matches");
        }
    }
}
