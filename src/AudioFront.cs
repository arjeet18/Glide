using System;
using System.Runtime.InteropServices;
using System.IO;
using NAudio.Wave;

namespace Glide {
public sealed class SpeechGate : IDisposable {
    const string Lib="sherpa-onnx-c-api";
    [StructLayout(LayoutKind.Sequential)] struct Detector {
        public string model;
        public float threshold,silence,speech;
        public int window;
        public float max;
    }
    [StructLayout(LayoutKind.Sequential)] struct Config {
        public Detector silero;
        public int rate,threads;
        public string provider;
        public int debug;
        public Detector ten;
    }
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SherpaOnnxCreateVoiceActivityDetector(ref Config config,float seconds);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern void SherpaOnnxDestroyVoiceActivityDetector(IntPtr ptr);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern void SherpaOnnxVoiceActivityDetectorAcceptWaveform(IntPtr ptr,float[] samples,int n);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int SherpaOnnxVoiceActivityDetectorDetected(IntPtr ptr);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int SherpaOnnxVoiceActivityDetectorEmpty(IntPtr ptr);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern void SherpaOnnxVoiceActivityDetectorPop(IntPtr ptr);
    IntPtr vad;
    public SpeechGate(float threshold) {
        string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"silero.onnx");
        if(!File.Exists(file))return;
        var c=new Config{rate=16000,threads=1,provider="cpu",
            silero=new Detector{model=file,threshold=threshold,silence=.18f,speech=.075f,window=512,max=12}};
        vad=SherpaOnnxCreateVoiceActivityDetector(ref c,20);
        if(vad==IntPtr.Zero)throw new Exception("Voice detector unavailable");
    }
    public bool Available {get{return vad!=IntPtr.Zero;}}
    public bool Detect(byte[] data) {
        if(!Available)return false;
        var block=new float[data.Length/2];
        for(int i=0;i<block.Length;i++)block[i]=BitConverter.ToInt16(data,i*2)/32768f;
        SherpaOnnxVoiceActivityDetectorAcceptWaveform(vad,block,block.Length);
        while(SherpaOnnxVoiceActivityDetectorEmpty(vad)==0)SherpaOnnxVoiceActivityDetectorPop(vad);
        return SherpaOnnxVoiceActivityDetectorDetected(vad)!=0;
    }
    public void Dispose(){if(Available)SherpaOnnxDestroyVoiceActivityDetector(vad);vad=IntPtr.Zero;}
}

public sealed class NoiseFilter : IDisposable {
    [DllImport("rnnoise",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr rnnoise_create(IntPtr model);
    [DllImport("rnnoise",CallingConvention=CallingConvention.Cdecl)] static extern void rnnoise_destroy(IntPtr state);
    [DllImport("rnnoise",CallingConvention=CallingConvention.Cdecl)] static extern float rnnoise_process_frame(IntPtr state,[Out]float[] output,float[] input);
    IntPtr state;
    readonly float[] input=new float[480],output=new float[480];
    public NoiseFilter(bool on) {
        if(on)state=rnnoise_create(IntPtr.Zero);
    }
    // Native 48 kHz input. Four 10ms windows become one 16 kHz recognition packet.
    public byte[] Process(byte[] data) {
        if(state==IntPtr.Zero)return data;
        if(data.Length%960!=0)throw new Exception("Unsupported audio block size");
        var result=new byte[data.Length/3];
        int pos=0;
        for(int offset=0;offset<data.Length;offset+=960) {
            for(int i=0;i<480;i++)input[i]=BitConverter.ToInt16(data,offset+2*i);
            rnnoise_process_frame(state,output,input);
            for(int i=0;i<480;i+=3) {
                int v=(int)Math.Max(-32768,Math.Min(32767,(output[i]+output[i+1]+output[i+2])/3));
                result[pos++]=(byte)v;result[pos++]=(byte)(v>>8);
            }
        }
        return result;
    }
    public void Dispose(){if(state!=IntPtr.Zero)rnnoise_destroy(state);state=IntPtr.Zero;}
}

// Subtract the strongest correlated speaker component, retaining unrelated speech.
// The rolling playback reference is kept in RAM for less than half a second.
public sealed class EchoFilter : IDisposable {
    readonly float[] history=new float[6400];
    int index;
    WasapiLoopbackCapture capture;
    public EchoFilter(bool enable) {
        if(!enable)return;
        capture=new WasapiLoopbackCapture();
        var f=capture.WaveFormat;
        if(f.BitsPerSample!=32 || f.SampleRate%16000!=0) {
            capture.Dispose();capture=null;throw new Exception("Echo filter needs 48 kHz float speakers");
        }
        capture.DataAvailable+=(s,e)=>{
            int step=f.Channels*4*(f.SampleRate/16000);
            lock(history)for(int i=0;i+step<=e.BytesRecorded;i+=step) {
                float mono=0;
                for(int c=0;c<f.Channels;c++)mono+=BitConverter.ToSingle(e.Buffer,i+4*c);
                Push(mono/f.Channels);
            }
        };
        capture.StartRecording();
    }
    public void Push(float sample){history[index++]=sample;if(index==history.Length)index=0;}
    public bool Reduce(byte[] data) {
        int n=data.Length/2;
        if(n<100 || n>1600)return false;
        var signal=new float[n];
        double energy=0;
        for(int i=0;i<n;i++) {signal[i]=BitConverter.ToInt16(data,2*i);energy+=signal[i]*signal[i];}
        if(energy<100*n)return false;
        float[] reference=new float[history.Length];
        lock(history) {
            Array.Copy(history,index,reference,0,history.Length-index);
            Array.Copy(history,0,reference,history.Length-index,index);
        }
        double best=.28,scale=0;int start=-1;
        for(int k=history.Length-n;k>=0;k-=2) {
            double dot=0,norm=0;
            for(int i=0;i<n;i+=8){double v=reference[k+i];dot+=v*signal[i];norm+=v*v;}
            double score=dot*dot/((norm+1e-9)*energy/8);
            if(score>best && norm>.0001){best=score;start=k;scale=dot/norm;}
        }
        if(start<0)return false;
        for(int i=0;i<n;i++) {
            int sample=(int)Math.Max(-32768,Math.Min(32767,signal[i]-scale*reference[start+i]));
            data[2*i]=(byte)sample;data[2*i+1]=(byte)(sample>>8);
        }
        return true;
    }
    public void Dispose(){if(capture!=null){capture.StopRecording();capture.Dispose();}Array.Clear(history,0,history.Length);}
}
}
