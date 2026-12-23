using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using NAudio.CoreAudioApi;

namespace Glide {
public static class Laptop {
    static readonly string[] sound={"volume up","volume down","toggle mute","mute sound","unmute sound"};
    static readonly Dictionary<string,Keys[]> chords=new Dictionary<string,Keys[]>{
        {"play pause",new[]{Keys.MediaPlayPause}},
        {"next song",new[]{Keys.MediaNextTrack}},{"previous song",new[]{Keys.MediaPreviousTrack}},
        {"show desktop",new[]{Keys.LWin,Keys.D}},{"task view",new[]{Keys.LWin,Keys.Tab}},
        {"switch window",new[]{Keys.Menu,Keys.Tab}},{"open task manager",new[]{Keys.ControlKey,Keys.ShiftKey,Keys.Escape}},
        {"quick settings",new[]{Keys.LWin,Keys.A}},{"open notifications",new[]{Keys.LWin,Keys.N}},
        {"open start menu",new[]{Keys.LWin}},{"open windows search",new[]{Keys.LWin,Keys.S}},
        {"close window",new[]{Keys.Menu,Keys.F4}},{"close tab",new[]{Keys.ControlKey,Keys.W}},
        {"take screenshot",new[]{Keys.LWin,Keys.ShiftKey,Keys.S}},
        {"full screen",new[]{Keys.F11}},{"new desktop",new[]{Keys.LWin,Keys.ControlKey,Keys.D}},
        {"desktop left",new[]{Keys.LWin,Keys.ControlKey,Keys.Left}},
        {"desktop right",new[]{Keys.LWin,Keys.ControlKey,Keys.Right}}
    };
    static readonly Dictionary<string,string> pages=new Dictionary<string,string>{
        {"open settings","ms-settings:"},{"open bluetooth","ms-settings:bluetooth"},
        {"open wifi","ms-settings:network-wifi"},{"open sound settings","ms-settings:sound"},
        {"open display settings","ms-settings:display"},{"open battery settings","ms-settings:batterysaver"},
        {"open downloads","shell:Downloads"},{"open documents","shell:Personal"},
        {"open pictures","shell:My Pictures"},{"open desktop folder","shell:Desktop"}
    };
    static readonly Dictionary<string,string> programs=new Dictionary<string,string>{
        {"open brave",@"BraveSoftware\Brave-Browser\Application\brave.exe"},
        {"open chrome",@"Google\Chrome\Application\chrome.exe"},
        {"open edge",@"Microsoft\Edge\Application\msedge.exe"},
        {"open firefox",@"Mozilla Firefox\firefox.exe"},
        {"open vs code",@"Microsoft VS Code\Code.exe"}
    };
    static readonly Dictionary<string,string> aliases=new Dictionary<string,string>{
        {"sound up","volume up"},{"sound down","volume down"},
        {"mute volume","mute sound"},{"sound on","unmute sound"},{"play or pause","play pause"},
        {"next track","next song"},{"previous track","previous song"},
        {"switch windows","switch window"},{"switch apps","switch window"},{"open files","open file explorer"},
        {"open wi fi","open wifi"},{"open blue tooth","open bluetooth"},{"open download folder","open downloads"},
        {"open visual studio code","open vs code"},{"open v s code","open vs code"},
        {"maximize window","maximize"},{"minimize window","minimize"},
        {"वॉल्यूम बढ़ाओ","volume up"},{"आवाज बढ़ाओ","volume up"},{"आवाज़ बढ़ाओ","volume up"},
        {"वॉल्यूम कम करो","volume down"},{"आवाज कम करो","volume down"},{"आवाज़ कम करो","volume down"},
        {"volume badhao","volume up"},{"volume badha do","volume up"},{"volume कम करो","volume down"},
        {"volume बढ़ाओ","volume up"},{"volume kam karo","volume down"},{"awaaz kam karo","volume down"},
        {"awaaz badhao","volume up"},{"अगला गाना","next song"},{"पिछला गाना","previous song"},
        {"agla gana","next song"},{"pichla gana","previous song"},
        {"सेटिंग खोलो","open settings"},{"सेटिंग्स खोलो","open settings"},{"क्रोम खोलो","open chrome"},
        {"ब्रेव खोलो","open brave"},{"डाउनलोड खोलो","open downloads"},{"फाइल खोलो","open file explorer"},
        {"डेस्कटॉप दिखाओ","show desktop"},{"विंडो बदलो","switch window"},{"टैब बंद करो","close tab"},
        {"विंडो बंद करो","close window"},{"tab band karo","close tab"},{"window band karo","close window"},
        {"window badlo","switch window"},{"desktop dikhao","show desktop"}
    };
    static readonly string[] NumberWords={"zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen","fourteen","fifteen","sixteen","seventeen","eighteen","nineteen"};
    static readonly string[] TensWords={"","","twenty","thirty","forty","fifty","sixty","seventy","eighty","ninety"};
    static string NumberPhrase(int value){
        if(value<NumberWords.Length)return NumberWords[value];
        if(value==100)return "one hundred";
        return TensWords[value/10]+(value%10==0?"":" "+NumberWords[value%10]);
    }
    static bool TryNumber(string text,out int value){
        if(Int32.TryParse(text,out value))return true;
        text=text.ToLowerInvariant().Replace("-"," ").Trim();
        if(text=="one hundred"){value=100;return true;}
        int exact=Array.IndexOf(NumberWords,text);
        if(exact>=0){value=exact;return true;}
        string[] parts=text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length>=1 && parts.Length<=2){
            int tens=Array.IndexOf(TensWords,parts[0]);
            int ones=parts.Length==2?Array.IndexOf(NumberWords,parts[1]):0;
            if(tens>=2 && tens<=9 && (parts.Length==1 || ones>=1 && ones<=9)){value=tens*10+ones;return true;}
        }
        value=0;return false;
    }
    static bool TryVolume(string s,out int value){
        var match=Regex.Match(s??"",@"^(?:set )?volume(?: to)? (.+?)(?:\s*(?:percent|%))?$",RegexOptions.IgnoreCase);
        if(match.Success && TryNumber(match.Groups[1].Value.Trim(),out value) && value>=0 && value<=100)return true;
        value=0;return false;
    }
    public static string Canonical(string s){
        string value;
        if(aliases.TryGetValue(s,out value))return value;
        int percent;
        return TryVolume(s,out percent)?"set volume to "+percent:s;
    }
    public static bool Known(string s){
        s=Canonical(s);
        int requested;
        return sound.Contains(s)||TryVolume(s,out requested)||chords.ContainsKey(s)||pages.ContainsKey(s)||programs.ContainsKey(s);
    }
    public static bool Review(string s){return s=="close window"||s=="close tab"||s=="take screenshot";}
    static readonly string[] VolumePhrases=Enumerable.Range(0,101).SelectMany(i=>{
        string digits=i.ToString(),words=NumberPhrase(i);
        return new[]{"set volume to "+digits+" percent","volume "+digits+" percent","set volume to "+words+" percent","volume "+words+" percent"};
    }).ToArray();
    public static readonly string[] English=sound.Select(s=>s=="unmute sound"?"sound on":s).Concat(VolumePhrases).Concat(chords.Keys).Concat(pages.Keys).Concat(programs.Keys)
        .Concat("open file explorer|move left|move right|maximize window|minimize window|restore window|go forward|address bar|reset zoom|go to the top|go to the bottom|repeat that|open gmail|open maps|open chat g p t|open blue tooth|open wi fi|switch windows|open files|open visual studio code".Split('|')).ToArray();
    public static readonly string[] Hindi=aliases.Keys.Where(x=>x.All(c=>c==' '||c>=0x900)).ToArray();
    public static string ProgramPath(string name){
        string relative;
        if(!programs.TryGetValue(name,out relative))return null;
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),local,Path.Combine(local,"Programs")}
            .Where(Path.IsPathRooted).Select(root=>Path.Combine(root,relative)).FirstOrDefault(File.Exists);
    }
    public static bool TryApply(string command,WindowRef window,CancellationToken token){
        if(!Known(command))return false;
        int requestedVolume;
        bool setVolume=TryVolume(command,out requestedVolume);
        if(sound.Contains(command)||setVolume){
            using(var devices=new MMDeviceEnumerator())
            using(var output=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia)){
                var volume=output.AudioEndpointVolume;
                Desktop.Check(window,true);token.ThrowIfCancellationRequested();
                if(setVolume) volume.MasterVolumeLevelScalar=requestedVolume/100f;
                else if(command=="volume up" || command=="volume down")
                    volume.MasterVolumeLevelScalar=Math.Max(0f,Math.Min(1f,volume.MasterVolumeLevelScalar+(command=="volume up"?.05f:-.05f)));
                else volume.Mute=command=="toggle mute"?!volume.Mute:command=="mute sound";
            }
            return true;
        }
        Keys[] keys;
        string path;
        if(chords.TryGetValue(command,out keys)){
            Desktop.Chord(window,keys,token);return true;
        }
        if(!pages.TryGetValue(command,out path)){
            path=ProgramPath(command);
            if(path==null)throw new InvalidOperationException("App not found");
        }
        Desktop.Check(window,true);token.ThrowIfCancellationRequested();
        Process.Start(new ProcessStartInfo(path){UseShellExecute=pages.ContainsKey(command)});
        return true;
    }
}
}
