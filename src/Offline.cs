using System.Linq;
using System;
using System.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace Glide {
public static partial class Offline {
    [DllImport("libvosk",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_model_new(byte[] path);
    [DllImport("libvosk",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_new(IntPtr m,float rate);
    [DllImport("libvosk",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_new_grm(IntPtr m,float rate,byte[] grammar);
    [DllImport("libvosk",CallingConvention=CallingConvention.Cdecl)] static extern void vosk_recognizer_free(IntPtr r);
    [DllImport("libvosk",CallingConvention=CallingConvention.Cdecl)] static extern int vosk_recognizer_accept_waveform(IntPtr r,byte[] data,int len);
    [DllImport("libvosk",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_partial_result(IntPtr r);
    [DllImport("libvosk",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_final_result(IntPtr r);
    [DllImport("libvosk",CallingConvention=CallingConvention.Cdecl)] static extern void vosk_set_log_level(int level);
    static readonly Lazy<IntPtr> Model=new Lazy<IntPtr>(()=>{
        vosk_set_log_level(-1);
        var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice");
        var m=vosk_model_new(Encoding.UTF8.GetBytes(path+"\0"));
        if(m==IntPtr.Zero) throw new Exception("Run setup.ps1 to install the offline voice pack.");
        return m;
    });
    static IntPtr Create(bool free) {
        var terms=new List<string>(Commands.Keys.Keys) {"select all then copy","copy everything","go back","open a new tab",
            "go to the bottom","go to the top","stop listening","cancel","stop","[unk]"};
        var grammar=new JavaScriptSerializer().Serialize(terms);
        var r=free ? vosk_recognizer_new(Model.Value,16000) :
            vosk_recognizer_new_grm(Model.Value,16000,Encoding.UTF8.GetBytes(grammar+"\0"));
        if(r==IntPtr.Zero) throw new Exception("Could not load voice decoder.");
        return r;
    }
    static IntPtr CommandDecoder(bool hindi) {
        string terms=hindi?"यूट्यूब खोलो|भाई यूट्यूब खोलो|नीचे स्क्रॉल करो|ऊपर स्क्रॉल करो|नया टैब खोलो|अगला टैब|पिछला टैब|गूगल खोलो|नोटपैड खोलो|गिट हब खोलो|रुको|वापस जाओ|स्क्रोल करो|खोल दो|कॉपी करो|सब सेलेक्ट करो|कैलकुलेटर खोलो|[unk]":
            "open notepad|open calculator|open google|open youtube|open git hub|select all|scroll up|scroll down|new tab|next tab|previous tab|copy everything|zoom in|zoom out|cancel|stop|go back|hey glide|git hub|you tube|[unk]";
        var grammar=new JavaScriptSerializer().Serialize(terms.Split('|').Concat(hindi?Laptop.Hindi:Laptop.English)
            .Concat(hindi?ScreenActions.Hindi:ScreenActions.English).Distinct().ToArray());
        var model=hindi?Hindi.Value:Model.Value;
        if(model==IntPtr.Zero)return IntPtr.Zero;
        return vosk_recognizer_new_grm(model,16000,Encoding.UTF8.GetBytes(grammar+"\0"));
    }
    public static string CommandVoice(byte[] pcm,bool hindi) {
        IntPtr r=CommandDecoder(hindi);
        if(r==IntPtr.Zero)return "";
        try {vosk_recognizer_accept_waveform(r,pcm,pcm.Length);return Decode(vosk_recognizer_final_result(r),"text");}
        finally {vosk_recognizer_free(r);}
    }
    static string Decode(IntPtr p,string key) {
        int len=0;while(Marshal.ReadByte(p,len)!=0)len++;
        byte[] bytes=new byte[len];Marshal.Copy(p,bytes,0,len);
        var d=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(bytes));
        return d.ContainsKey(key)?(string)d[key]:"";
    }
    public static string Transcribe(byte[] pcm,bool free) {
        IntPtr r=Create(free);
        try {
            vosk_recognizer_accept_waveform(r,pcm,pcm.Length);
            return Decode(vosk_recognizer_final_result(r),"text");
        } finally {vosk_recognizer_free(r);}
    }
    public static string Listen(bool free,CancellationToken token,Action<string> preview,int maxMs=9000) {
        IntPtr r=Create(free);
        try {
            using(var mic=new WaveInEvent{WaveFormat=new WaveFormat(16000,16,1),BufferMilliseconds=100})
            using(var chunks=new System.Collections.Concurrent.BlockingCollection<byte[]>()) {
                object sync=new object();
                bool finished=false;
                mic.DataAvailable+=(s,e)=>{
                    var data=new byte[e.BytesRecorded];
                    Buffer.BlockCopy(e.Buffer,0,data,0,data.Length);
                    lock(sync) { if(!finished) chunks.Add(data); }
                };
                token.ThrowIfCancellationRequested();
                mic.StartRecording();
                try {
                    var t=System.Diagnostics.Stopwatch.StartNew();
                    int frames=0;
                    while(t.ElapsedMilliseconds<maxMs) {
                        byte[] buf;
                        if(!chunks.TryTake(out buf,150,token)) continue;
                        frames++;
                        int result=vosk_recognizer_accept_waveform(r,buf,buf.Length);
                        if(result==1) break;
                        if(result<0) throw new Exception("Audio decoding failed.");
                        if(frames%2==0) preview(Decode(vosk_recognizer_partial_result(r),"partial"));
                    }
                    if(frames==0) throw new Exception("No microphone audio frames received.");
                    return Decode(vosk_recognizer_final_result(r),"text");
                } finally {
                    lock(sync) {finished=true;}
                    mic.StopRecording();
                }
            }
        } finally {vosk_recognizer_free(r);}
    }
}
}
