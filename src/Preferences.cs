using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Threading.Tasks;
using NAudio.Wave;
namespace Glide {
public sealed class Preferences {
    public bool Wake, Echo, Noise, Captions=true, Neural=true, LiveView=true;
    public int Device=-1,Mode=3;
    public float Sensitivity=.38f;
    public string Shortcuts="start coding = open github\nmy music = open youtube";
    public string Vocabulary="git hub = github\nget hub = github\nyou tube = youtube\nnote pad = notepad\nv s code = VS Code\nchat g p t = ChatGPT";
    public static string PathName {get{return Path.Combine(Application.StartupPath,"voice-settings.json");}}
    public static Preferences Load() {
        if(!File.Exists(PathName))return new Preferences{Mode=5};
        try {return new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(PathName))??new Preferences();}
        catch {return new Preferences();}
    }
    public void Save() {File.WriteAllText(PathName,new JavaScriptSerializer().Serialize(this));}
    static Dictionary<string,string> Pairs(string lines) {
        var d=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string line in lines.Split('\n')) {
            var pair=line.Split(new[]{'='},2);
            if(pair.Length==2 && pair[0].Trim().Length>0 && pair[1].Trim().Length>0)
                d[pair[0].Trim()]=pair[1].Trim();
        }
        return d;
    }
    public string Resolve(string input) {
        string s=input.Trim(),mapped;
        if(Pairs(Shortcuts).TryGetValue(s.TrimEnd('.','!','?','।'),out mapped))s=mapped;
        foreach(var p in Pairs(Vocabulary).OrderByDescending(x=>x.Key.Length))
            s=Regex.Replace(s,@"(?<!\w)"+Regex.Escape(p.Key)+@"(?!\w)",m=>p.Value,RegexOptions.IgnoreCase);
        return LiveCommands.Normalize(s);
    }
}
public sealed class WakeState {
    DateTime armed;
    public bool Accept(ref string text,bool wake,bool confirming) {
        text=text.Trim();
        if(!wake || Regex.IsMatch(text,@"^(?:stop|cancel|रुको|बस|pause listening)[.!।]?$",RegexOptions.IgnoreCase))return true;
        if(confirming && Regex.IsMatch(text,@"^(confirm|confirm action|cancel|no|हाँ|हां|नहीं)[.!।]?$",RegexOptions.IgnoreCase))return true;
        var lead=Regex.Match(text,@"^(?:hey glide|हे ग्लाइड|है ग्लाइड)(?:[,.!। ]+|$)",RegexOptions.IgnoreCase);
        if(lead.Success) {
            text=text.Substring(lead.Length).Trim();
            armed=text.Length==0?DateTime.UtcNow.AddSeconds(6):DateTime.MinValue;
            return text.Length>0;
        }
        bool ok=Armed;armed=DateTime.MinValue;return ok;
    }
    public bool Armed {get{return armed>DateTime.UtcNow;}}
}
public class VoiceOptions : Form {
    readonly Label meter=new Label();
    readonly Button calibrate=new Button();
    readonly TextBox vocab=new TextBox(), shortcuts=new TextBox();
    readonly CheckBox wake=new CheckBox(),echo=new CheckBox(),noise=new CheckBox(),captions=new CheckBox(),startup=new CheckBox(),neural=new CheckBox();
    readonly TrackBar threshold=new TrackBar();
    readonly string startupPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Glide Voice.cmd");
    void Add(Control c,string text,int x,int y,int w,int h) {
        c.SetBounds(x,y,w,h);c.Text=text;Controls.Add(c);
    }
    public VoiceOptions(Preferences p,string last) {
        Text="Glide 0.7.0  •  Voice and shortcuts";TopMost=true;
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;MinimizeBox=false;Font=new Font("Segoe UI",10);
        ClientSize=new Size(560,590);BackColor=Color.FromArgb(23,28,37);ForeColor=Color.WhiteSmoke;
        Add(wake,"“Hey Glide” · local only",20,12,246,32);wake.Checked=p.Wake;
        Add(captions,"Live captions",286,12,250,32);captions.Checked=p.Captions;
        Add(noise,"RNNoise suppression",20,46,246,32);noise.Checked=p.Noise;
        Add(echo,"Speaker echo filter",286,46,250,32);echo.Checked=p.Echo;
        Add(neural,"Silero voice detection",20,80,246,32);neural.Checked=p.Neural;
        Add(startup,"Start paused on Windows login",286,80,270,32);startup.Checked=File.Exists(startupPath);
        Add(calibrate,"Calibrate mic",20,127,148,36);calibrate.BackColor=Color.Teal;
        Add(meter,"Measure room noise and speech locally. No audio saved.",184,121,356,52);
        Add(new Label(),"Sensitive",22,180,85,25);Add(new Label(),"Strict",474,180,70,25);
        Add(threshold,"",108,177,352,44);threshold.Minimum=20;threshold.Maximum=75;
        threshold.Value=Math.Max(20,Math.Min(75,(int)Math.Round(p.Sensitivity*100)));threshold.TickFrequency=5;
        Add(new Label(),"Vocabulary   •   heard words = preferred spelling",20,226,520,24);
        Add(new Label(),"Shortcuts and corrections   •   spoken phrase = command",20,367,524,25);
        foreach(var box in new[]{vocab,shortcuts}) {
            box.Multiline=true;box.ScrollBars=ScrollBars.Vertical;box.AcceptsReturn=true;
            box.BackColor=Color.FromArgb(36,43,56);box.ForeColor=Color.White;box.MaxLength=6000;
        }
        Add(vocab,p.Vocabulary.Replace("\r","").Replace("\n","\r\n"),20,254,520,104);
        Add(shortcuts,p.Shortcuts.Replace("\r","").Replace("\n","\r\n"),20,396,520,96);
        var correct=new Button{BackColor=Color.DarkSlateGray};
        Add(correct,"Correct last phrase",20,505,190,36);correct.Enabled=!String.IsNullOrEmpty(last);
        correct.Click+=(s,e)=>{shortcuts.AppendText("\r\n"+last+" = ");shortcuts.Focus();};
        var save=new Button{BackColor=Color.Teal};Add(save,"Save",400,505,140,36);
        Add(new Label(),"Changes apply next time you press play. Shortcuts stay on this PC.",20,553,525,30);
        save.Click+=(s,e)=>{
            try {
                string launch="@start \"\" \""+Application.ExecutablePath.Replace("%","%%")+"\" --paused\r\n";
                if(startup.Checked && !File.Exists(startupPath))File.WriteAllText(startupPath,launch);
                if(!startup.Checked && File.Exists(startupPath) && File.ReadAllText(startupPath)==launch)File.Delete(startupPath);
                p.Neural=neural.Checked;p.Wake=wake.Checked;p.Noise=noise.Checked;p.Echo=echo.Checked;
                p.Captions=captions.Checked;p.Sensitivity=threshold.Value/100f;
                p.Vocabulary=vocab.Text;p.Shortcuts=shortcuts.Text;p.Save();DialogResult=DialogResult.OK;
            } catch(Exception ex){meter.Text=ex.Message;}
        };
        calibrate.Click+=async (s,e)=>{
            save.Enabled=calibrate.Enabled=false;
            try {
                meter.Text="Stay quiet for two seconds…";
                double room=await Task.Run(()=>Measure(p.Device,2000));
                if(IsDisposed)return;
                meter.Text="Say “Hey Glide, YouTube kholo” now…";
                double voice=await Task.Run(()=>Measure(p.Device,3500));
                if(IsDisposed)return;
                double ratio=voice/Math.Max(room,1);
                if(ratio<1.6) meter.Text="Speech too close to noise. Move nearer and retry.";
                else {
                    threshold.Value=ratio>8?32:ratio>4?40:52;
                    meter.Text="Speech / room ratio "+ratio.ToString("F1")+"×. Save to apply.";
                }
            } catch(Exception ex){if(!IsDisposed)meter.Text=ex.Message;}
            finally {if(!IsDisposed)save.Enabled=calibrate.Enabled=true;}
        };
    }
    public static double Measure(int device,int ms) {
        var values=new List<double>();
        using(var mic=new WaveInEvent{DeviceNumber=device,WaveFormat=new WaveFormat(16000,16,1),BufferMilliseconds=40}) {
            mic.DataAvailable+=(s,e)=>{
                double sum=0;
                for(int i=0;i+1<e.BytesRecorded;i+=2){double x=BitConverter.ToInt16(e.Buffer,i);sum+=x*x;}
                lock(values)values.Add(Math.Sqrt(sum/Math.Max(1,e.BytesRecorded/2)));
            };
            mic.StartRecording();System.Threading.Thread.Sleep(ms);mic.StopRecording();
        }
        lock(values) {
            if(values.Count<3)throw new Exception("No microphone frames");
            values.Sort();return values[values.Count*8/10];
        }
    }
}
}
