using System;
using System.IO;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using System.Diagnostics;
using NAudio.Wave;

namespace Glide {
// Input is 16 kHz PCM, 40 ms per frame. Keep the leading consonant before the gate opens.
public sealed class Endpoint {
    readonly SpeechGate neural;
    public Endpoint(SpeechGate detector=null){neural=detector;}
    readonly Queue<byte[]> lead=new Queue<byte[]>();
    readonly MemoryStream data=new MemoryStream();
    int loud, voiced, quiet;
    double floor=65;
    public int Level;
    public bool Speaking {get{return data.Length>0;}}
    public byte[] Feed(byte[] frame) {
        double sum=0;
        for(int i=0;i+1<frame.Length;i+=2) {double x=(short)(frame[i]|frame[i+1]<<8);sum+=x*x;}
        double rms=Math.Sqrt(sum/Math.Max(1,frame.Length/2));
        Level=(int)Math.Min(100,rms/18);
        bool smart=neural!=null && neural.Available;
        bool active=smart?neural.Detect(frame):rms>Math.Max(140,floor*(Speaking?1.65:2.6));
        if(!Speaking) {
            lead.Enqueue(frame); if(lead.Count>11)lead.Dequeue();
            if(!active) floor=.94*floor+.06*rms;
            loud=active?loud+1:0;
            if(loud<(smart?1:2)) return null;
            foreach(var part in lead) data.Write(part,0,part.Length);
            lead.Clear();voiced=loud;quiet=0;
        } else {
            data.Write(frame,0,frame.Length);
            if(active) {voiced++;quiet=0;} else quiet++;
        }
        int wait=smart?2:8;
        if(quiet<wait && data.Length<320000) return null;
        byte[] done=voiced>=4 && quiet>=wait?data.ToArray():null;
        data.SetLength(0);loud=quiet=voiced=0;
        return done;
    }
}
public static partial class Offline {
    public sealed class ParallelDecoder : IDisposable {
        readonly BlockingCollection<byte[]> blocks=new BlockingCollection<byte[]>();
        readonly System.Threading.Tasks.Task worker;
        readonly AutoResetEvent ready=new AutoResetEvent(false);
        string phrase;
        Exception error;
        public ParallelDecoder(bool restricted=false) {
            worker=System.Threading.Tasks.Task.Factory.StartNew(()=>{
                try {
                    using(var model=new Decoder(true,restricted)) {
                        foreach(byte[] packet in blocks.GetConsumingEnumerable()) {
                            if(packet.Length==0) {
                                phrase=model.Finish();ready.Set();
                            } else model.Feed(packet,false);
                        }
                    }
                }catch(Exception ex){error=ex;ready.Set();}
            },System.Threading.Tasks.TaskCreationOptions.LongRunning);
        }
        public string Feed(byte[] packet,bool final) {
            if(error!=null)throw error;
            blocks.Add(packet);
            if(!final)return null;
            blocks.Add(new byte[0]);
            if(!ready.WaitOne(3500))throw new Exception("Hindi recognizer delayed");
            if(error!=null)throw error;
            return phrase;
        }
        public void Dispose(){blocks.CompleteAdding();worker.Wait();blocks.Dispose();ready.Dispose();}
    }
    static readonly Lazy<IntPtr> Hindi=new Lazy<IntPtr>(()=>{
        var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"hindi");
        return Directory.Exists(path)?vosk_model_new(System.Text.Encoding.UTF8.GetBytes(path+"\0")):IntPtr.Zero;
    });
    public sealed class Decoder : IDisposable {
        IntPtr native;
        public Decoder(bool hindi=false,bool restricted=false){
            native=restricted?CommandDecoder(hindi):hindi && Hindi.Value!=IntPtr.Zero?vosk_recognizer_new(Hindi.Value,16000):Create(true);
            if(native==IntPtr.Zero)throw new Exception("Language pack failed");
        }
        public string Partial {get{return Decode(vosk_recognizer_partial_result(native),"partial");}}
        public string Finish(){return Decode(vosk_recognizer_final_result(native),"text");}
        public string Feed(byte[] frame,bool finish) {
            if(vosk_recognizer_accept_waveform(native,frame,frame.Length)<0) throw new Exception("Voice decoder failed");
            return finish?Decode(vosk_recognizer_final_result(native),"text"):null;
        }
        public void Dispose() {if(native!=IntPtr.Zero)vosk_recognizer_free(native);native=IntPtr.Zero;}
    }
    sealed class Packet {
        public byte[] Bytes;
        public IntPtr Handle;
        public int Time;
    }
    public static void Stream(int device, CancellationToken token,Action<int> level,
        Action<string,WindowRef> result,Action<string> status,Func<byte[],CancellationToken,string> decoder,Preferences prefs=null,
        Action<Action<byte[]>> replay=null) {
        if(prefs==null)prefs=new Preferences{Mode=0};
        bool quick=prefs.Mode==5;
        var warm=Model.Value;
        token.ThrowIfCancellationRequested();
        using(var mic=new WaveInEvent{DeviceNumber=device,WaveFormat=new WaveFormat(prefs.Noise?48000:16000,16,1),BufferMilliseconds=40,NumberOfBuffers=4})
        using(var queue=new BlockingCollection<Packet>(70))
        using(var neural=prefs.Neural?new SpeechGate(prefs.Sensitivity):null)
        using(var noise=new NoiseFilter(prefs.Noise))
        using(var echo=new EchoFilter(prefs.Echo))
        using(var hindi=(prefs.Mode==3 || quick) && Hindi.Value!=IntPtr.Zero?new ParallelDecoder(quick):null)
        using(var local=new Decoder(false,quick)) {
            object sync=new object();
            bool done=false;
            int generation=0;
            CancellationTokenSource pending=null;
            bool overflow=false;
            Action<byte[]> submit=frame=>{
                var packet=new Packet{Bytes=frame,Handle=Desktop.GetForegroundWindow(),Time=Environment.TickCount};
                lock(sync) if(!done && !queue.TryAdd(packet)) overflow=true;
            };
            mic.DataAvailable+=(s,e)=>{
                var frame=new byte[e.BytesRecorded];
                Buffer.BlockCopy(e.Buffer,0,frame,0,frame.Length);
                submit(frame);
            };
            mic.RecordingStopped+=(s,e)=>{lock(sync) if(!done) queue.CompleteAdding();};
            var gate=new Endpoint(neural);
            WindowRef target=null;
            var lead=new Queue<byte[]>();
            bool stale=false;
            int frames=0;
            if(replay==null)mic.StartRecording();
            else System.Threading.Tasks.Task.Run(()=>{
                try {replay(submit);} finally {lock(sync)if(!done)queue.CompleteAdding();}
            });
            try {
                status("Listening");
                while(true) {
                    Packet packet;
                    if(!queue.TryTake(out packet,2500,token)) {
                        if(replay!=null && queue.IsCompleted)return;
                        throw new Exception("Check microphone");
                    }
                    byte[] frame=noise.Process(packet.Bytes);
                    if(prefs.Echo)echo.Reduce(frame);
                    lock(sync) {
                        if(overflow) {
                            throw new Exception("Audio delayed · restart mic");
                        }
                    }
                    bool before=gate.Speaking;
                    if(!before) {lead.Enqueue(frame);if(lead.Count>11)lead.Dequeue();}
                    var pcm=gate.Feed(frame);
                    level(gate.Level);
                    if(!before && gate.Speaking) {
                        Interlocked.Increment(ref generation);
                        if(pending!=null){pending.Cancel();pending.Dispose();pending=null;}
                        target=Desktop.Describe(packet.Handle);
                        stale=Environment.TickCount-packet.Time>900;
                        status("Listening…");
                        if(hindi!=null)foreach(var part in lead)hindi.Feed(part,false);
                        foreach(var part in lead)local.Feed(part,false);
                        lead.Clear();
                    }
                    if(before && target!=null && target.Handle!=packet.Handle) stale=true;
                    string text=null;
                    if(before && hindi!=null)hindi.Feed(frame,false);
                    if(before && local!=null)text=local.Feed(frame,!gate.Speaking);
                    string alternate=before && !gate.Speaking && hindi!=null?hindi.Feed(new byte[2],true):null;
                    if(before && prefs.Captions && gate.Speaking && ++frames%5==0) {
                        string partial=local.Partial;
                        if(partial.Length>0)status(partial);
                    }
                    if(pcm==null) {
                        if(before && !gate.Speaking)status("Listening");
                        continue;
                    }
                    if(stale || Environment.TickCount-packet.Time>1300) {status("Stale audio · skipped");continue;}
                    int turn=Interlocked.Increment(ref generation);
                    string chosen=quick?Language.Quick(text,alternate,prefs):Language.Choose(text,alternate,prefs);
                    if(prefs.Mode==3 && !prefs.Wake && pcm.Length<=96000 && !Language.Known(prefs.Resolve(chosen))) {
                        chosen=Language.Recover(chosen,CommandVoice(pcm,true),prefs);
                        if(!Language.Known(prefs.Resolve(chosen)))
                            chosen=Language.Recover(chosen,CommandVoice(pcm,false),prefs);
                    }
                    if(String.IsNullOrWhiteSpace(chosen) && decoder==null){status("Listening");continue;}
                    bool localOnly=prefs.Wake || Language.Interrupt(chosen);
                    if(decoder!=null && !localOnly &&
                        (quick?String.IsNullOrWhiteSpace(chosen):prefs.Mode!=3 || !Language.Known(prefs.Resolve(chosen)))) {
                        var current=target;
                        pending=CancellationTokenSource.CreateLinkedTokenSource(token);
                        var request=pending.Token;
                        status("Understanding…");
                        System.Threading.Tasks.Task.Run(()=>{
                            try {
                                if(request.IsCancellationRequested || turn!=Volatile.Read(ref generation))return;
                                var decoded=decoder(pcm,request);
                                if(!request.IsCancellationRequested && turn==Volatile.Read(ref generation))result(decoded,current);
                            } catch(Exception e) {
                                if(!request.IsCancellationRequested && turn==Volatile.Read(ref generation))status(e.Message);
                            }
                        });
                        continue;
                    }
                    token.ThrowIfCancellationRequested();
                    result(chosen,target);
                }
            } finally {
                lock(sync)done=true;
                if(pending!=null){pending.Cancel();pending.Dispose();}
                if(replay==null)mic.StopRecording();
            }
        }
    }
}
}
