using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace Glide {
public sealed class SpeechService : IDisposable {
    readonly string apiKey;
    readonly bool sarvam;
    readonly string model;
    readonly int audioContext;
    readonly string language;
    public static bool HasTurbo { get {return File.Exists(Path.Combine(Folder,"turbo.bin"));} }
    Process server;
    string address;
    public static string Folder { get {return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"whisper");} }
    public SpeechService(string key,bool useSarvam=false,string localModel=null,int context=256,string lang="auto") {
        apiKey=key;sarvam=useSarvam;
        if(sarvam && String.IsNullOrWhiteSpace(key))throw new ArgumentException("Enter a Sarvam key in Glide.");
        model=localModel??"base.bin";
        if(model!="turbo.bin" && model!="base.bin")throw new ArgumentException("Unknown model");
        if(lang!="auto" && lang!="hi" && lang!="en")throw new ArgumentException("Unknown language");
        audioContext=context;language=lang;
    }
    public void Prepare(CancellationToken token) {
        if(apiKey!=null) {
            address=sarvam?"https://api.sarvam.ai/speech-to-text":"https://api.groq.com/openai/v1/audio/transcriptions"; return;
        }
        var probe=new TcpListener(IPAddress.Loopback,0);
        probe.Start(); int port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
        string root="http://127.0.0.1:"+port;
        address=root+"/inference";
        var file=Path.Combine(Folder,"whisper-server.exe");
        if(!File.Exists(file) || !File.Exists(Path.Combine(Folder,model)))
            throw new Exception("Install the Whisper pack");
        var info=new ProcessStartInfo(file,"--host 127.0.0.1 --port "+port+" -m "+model+" -l "+language+" -t 3 -bo 1 -bs 1 -nf -ac "+audioContext){
            WorkingDirectory=Folder,UseShellExecute=false,CreateNoWindow=true
        };
        server=Process.Start(info);
        var clock=Stopwatch.StartNew();
        while(!server.HasExited && clock.ElapsedMilliseconds<60000) {
            token.ThrowIfCancellationRequested();
            var request=(HttpWebRequest)WebRequest.Create(root+"/");
            request.Proxy=null;request.AllowAutoRedirect=false;request.Timeout=500;
            try {using(request.GetResponse()) return;}
            catch(WebException e) {if(e.Response!=null)e.Response.Close();}
            token.WaitHandle.WaitOne(120);
        }
        throw new Exception("Whisper startup failed");
    }
    public static byte[] Wave(byte[] pcm) {
        using(var stream=new MemoryStream())
        using(var w=new BinaryWriter(stream)) {
            w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(pcm.Length+36);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);
            w.Write((short)1);w.Write(16000);w.Write(32000);w.Write((short)2);w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));w.Write(pcm.Length);w.Write(pcm);return stream.ToArray();
        }
    }
    public static string Fields(string sep,bool useSarvam) {
        var fields=useSarvam ? new Dictionary<string,string>{
            {"model","saaras:v4"},{"mode","codemix"},{"language_code","unknown"},
            {"keyterms","[\"Glide\",\"YouTube\",\"GitHub\",\"Notepad\",\"Google\",\"VS Code\",\"ChatGPT\"]"}
        }:new Dictionary<string,string>{{"model","whisper-large-v3-turbo"},{"temperature","0"}};
        var result=new StringBuilder();
        foreach(var field in fields)result.Append("--"+sep+"\r\nContent-Disposition: form-data; name=\""+field.Key+"\"\r\n\r\n"+field.Value+"\r\n");
        return result.ToString();
    }
    public static int ContextFor(int byteCount,int minimum) {
        // One encoder step spans 20 ms. Retain 0.8 seconds of margin on longer utterances.
        return Math.Min(1500,Math.Max(minimum,40+(byteCount+639)/640));
    }
    public static string ParseText(string body,bool isSarvam) {
        var dict=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(body);
        object transcript;
        if(dict==null || !dict.TryGetValue(isSarvam?"transcript":"text",out transcript) || !(transcript is string))
            throw new InvalidDataException("Transcription service returned no text.");
        return ((string)transcript).Trim();
    }
    public string Recognize(byte[] audio,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(apiKey==null && (server==null || server.HasExited)) throw new Exception("Whisper stopped");
        var req=(HttpWebRequest)WebRequest.Create(address);
        req.Proxy=null;req.AllowAutoRedirect=false;req.Method="POST";req.Timeout=req.ReadWriteTimeout=apiKey==null?60000:14000;
        req.ServicePoint.Expect100Continue=false;
        if(sarvam)req.Headers["api-subscription-key"]=apiKey;
        else if(apiKey!=null)req.Headers["Authorization"]="Bearer "+apiKey;
        string sep="glide"+Guid.NewGuid().ToString("N");
        req.ContentType="multipart/form-data; boundary="+sep;
        string fields=apiKey==null?
            "--"+sep+"\r\nContent-Disposition: form-data; name=\"audio_ctx\"\r\n\r\n"+ContextFor(audio.Length,audioContext)+"\r\n":
            Fields(sep,sarvam);
        byte[] start=Encoding.ASCII.GetBytes(fields+"--"+sep+"\r\nContent-Disposition: form-data; name=\"file\"; filename=\"voice.wav\"\r\nContent-Type: audio/wav\r\n\r\n");
        byte[] end=Encoding.ASCII.GetBytes("\r\n--"+sep+"--\r\n");
        byte[] wave=Wave(audio);req.ContentLength=start.Length+wave.Length+end.Length;
        using(token.Register(req.Abort)) {
            using(var s=req.GetRequestStream()) {
                s.Write(start,0,start.Length);s.Write(wave,0,wave.Length);s.Write(end,0,end.Length);
            }
            using(var response=req.GetResponse())
            using(var reader=new StreamReader(response.GetResponseStream())) {
                return ParseText(reader.ReadToEnd(),sarvam);
            }
        }
    }
    public void Dispose() {
        if(server!=null) {
            try {if(!server.HasExited)server.Kill();} catch(InvalidOperationException){}
            server.Dispose();server=null;
        }
    }
}
}
