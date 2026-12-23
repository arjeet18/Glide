using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using Windows.Media.SpeechSynthesis;
using NAudio.Wave;
using Glide;
public class Media {
    public static byte[] SelectAudio;
    public static void Check() {
        var t=Stopwatch.StartNew();
        using(var b=new Bitmap(720,160))
        using(var g=Graphics.FromImage(b))
        using(var font=new Font("Segoe UI",34)) {
            g.Clear(Color.White);
            g.DrawString("Glide report 2026",font,Brushes.Black,20,30);
            var lines=Vision.Read(b).GetAwaiter().GetResult();
            string text=String.Join(" ",lines);
            if(!text.Contains("2026") || !text.Contains("report")) throw new Exception("OCR mismatch: "+text);
            Console.WriteLine("PASS OCR "+text+" "+t.ElapsedMilliseconds+" ms");
        }
         {
            var gate=new Endpoint();
            using(var live=new Offline.Decoder())
            foreach(var phrase in new[]{"select all","copy","scroll down","new tab","stop","open notepad","type hello world"}) {
                using(var stream=new MemoryStream())
                using(var synth=new SpeechSynthesizer()) {
                    var op=synth.SynthesizeTextToStreamAsync(phrase);
                    while(op.Status==Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(10);
                    using(var audio=op.GetResults())
                    using(var reader=new Windows.Storage.Streams.DataReader(audio)) {
                        var load=reader.LoadAsync((uint)audio.Size);
                        while(load.Status==Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(10);
                        var bytes=new byte[load.GetResults()];
                        reader.ReadBytes(bytes);
                        using(var wav=new WaveFileReader(new MemoryStream(bytes))) {
                            var resampled=new NAudio.Wave.SampleProviders.WdlResamplingSampleProvider(wav.ToSampleProvider(),16000);
                            var pcm=new NAudio.Wave.SampleProviders.SampleToWaveProvider16(resampled);
                            var buffer=new byte[4096]; int n;
                            while((n=pcm.Read(buffer,0,buffer.Length))>0) stream.Write(buffer,0,n);
                        }
                    }
                    t.Restart();
                    if(phrase=="select all") SelectAudio=stream.ToArray();
                    var audioBytes=stream.ToArray();
                    byte[] segment=null;string result=null;long latency=0;
                    for(int i=0;i<audioBytes.Length+16000;i+=1280) {
                        var part=new byte[1280];
                        if(i<audioBytes.Length) Buffer.BlockCopy(audioBytes,i,part,0,Math.Min(1280,audioBytes.Length-i));
                        var end=gate.Feed(part);
                        if(segment==null) {
                            t.Restart();
                            result=live.Feed(part,end!=null);
                            latency=t.ElapsedMilliseconds;
                        }
                        if(end!=null) {
                            if(segment!=null) throw new Exception("Duplicate utterance");
                            segment=end;
                        }
                    }
                    if(segment==null) throw new Exception("Missed endpoint");
                    Console.WriteLine("Streaming {0} => {1} (final frame {2} ms)",phrase,result,latency);
                    if(result!=phrase) throw new Exception("Speech mismatch: "+phrase);
                }
            }
            Console.WriteLine("Free dictation sample: "+Offline.Transcribe(SelectAudio,true));
            if(Environment.GetEnvironmentVariable("GLIDE_WHISPER")=="1") {
                using(var service=new SpeechService(null)) {
                    service.Prepare(System.Threading.CancellationToken.None);
                    t.Restart();
                    string decoded=service.Recognize(SelectAudio,System.Threading.CancellationToken.None);
                    Console.WriteLine("Whisper: "+decoded+" in "+t.ElapsedMilliseconds+" ms");
                    if(LiveCommands.Normalize(decoded)!="select all")throw new Exception("Whisper mismatch");
                    string hindi=service.Recognize(VoiceTests.Make("अगला टैब","hi",16000),System.Threading.CancellationToken.None);
                    Console.WriteLine("Whisper on next tab: "+hindi+" => "+LiveCommands.Normalize(hindi));
                }
            }
            if(Environment.GetEnvironmentVariable("GLIDE_MIC")=="1") {
                int frames=0;
                using(var cancel=new System.Threading.CancellationTokenSource(2500)) {
                    try {Offline.Stream(-1,cancel.Token,n=>frames++,(s,w)=>{},s=>{},null,new Preferences{Noise=true});}
                    catch(OperationCanceledException){}
                }
                if(frames<5)throw new Exception("Live capture failed");
                Console.WriteLine("Live input frames: "+frames);
                Console.WriteLine("PASS microphone open/listen/release. No audio saved.");
                double sample=VoiceOptions.Measure(-1,800);
                if(Double.IsNaN(sample))throw new Exception("Invalid calibration");
                Console.WriteLine("PASS microphone calibration sampling");
            }
        }
    }
}

