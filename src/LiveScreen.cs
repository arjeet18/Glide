using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace Glide {
// One producer, one volatile snapshot. No bitmap, OCR history or screenshots on disk.
public sealed class LiveScreen : IDisposable {
    public sealed class Frame {
        public WindowRef Window;
        public ControlRef[] Controls;
        public Vision.Line[] Lines;
        public long Time;
        public int Serial;
        public int OcrRuns;
    }
    readonly CancellationTokenSource stop=new CancellationTokenSource();
    readonly object sync=new object();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly IntPtr fixture;
    readonly int self=Process.GetCurrentProcess().Id;
    volatile Frame latest;
    int generation,serial;
    volatile bool stopped;
    public bool Running {get{return !stopped;}}
    public int Count {get{return Volatile.Read(ref serial);}}
    public LiveScreen(IntPtr testWindow=default(IntPtr)){
        fixture=testWindow;
        var token=stop.Token;
        Task.Run(async ()=>{
            try{await Watch(token).ConfigureAwait(false);}
            catch(OperationCanceledException){}
            finally{lock(sync){stopped=true;latest=null;stop.Dispose();}}
        });
    }
    public void Dispose(){
        lock(sync){
            if(stopped)return;
            stopped=true;latest=null;generation++;stop.Cancel();
        }
    }
    public void Invalidate(){
        lock(sync){generation++;latest=null;}
    }
    public Frame Read(WindowRef w){
        var f=latest;
        if(stopped || f==null || w==null || clock.ElapsedMilliseconds-f.Time>2400 ||
            f.Window.Handle!=w.Handle || f.Window.Pid!=w.Pid || f.Window.Title!=w.Title ||
            Desktop.GetForegroundWindow()!=w.Handle)return null;
        return f;
    }
    public bool Current {
        get{var f=latest;return f!=null && Read(f.Window)!=null;}
    }
    public static bool Sensitive(){
        try{
            var focus=AutomationElement.FocusedElement;
            return focus!=null && focus.Current.IsPassword;
        }catch(Exception){return true;}
    }
    async Task Watch(CancellationToken token){
        long due=0;
        Vision.TextCache cache=null;
        while(!token.IsCancellationRequested){
            int delay=125;
            try{
                if(latest==null)cache=null;
                var h=Desktop.GetForegroundWindow();
                if(h==IntPtr.Zero || (fixture!=IntPtr.Zero && fixture!=h)){
                    latest=null;
                }else{
                    var w=Desktop.Describe(h);
                    if(w.Pid==0 || (fixture==IntPtr.Zero && w.Pid==self))latest=null;
                    else if(clock.ElapsedMilliseconds>=due || Read(w)==null){
                        int epoch=Volatile.Read(ref generation);
                        if(Sensitive()){
                            latest=null;await Task.Delay(400,token).ConfigureAwait(false);continue;
                        }
                        if(Read(w)==null){latest=null;cache=null;}
                        token.ThrowIfCancellationRequested();
                        ScreenActions.Check(w);
                        var items=Desktop.Scan(w,true,token).ToArray();
                        token.ThrowIfCancellationRequested();
                        if(Sensitive()){latest=null;continue;}
                        ScreenActions.Check(w);
                        Vision.Line[] lines=null;
                        if(cache==null)cache=new Vision.TextCache();
                        try{lines=await Vision.Inspect(w,token,cache).ConfigureAwait(false);}
                        catch(OperationCanceledException){throw;}
                        catch(Exception){/* Accessibility is usable without OCR. */}
                        token.ThrowIfCancellationRequested();
                        ScreenActions.Check(w);
                        lock(sync){
                            if(stopped || epoch!=generation)continue;
                            latest=new Frame{Window=w,Controls=items,Lines=lines,Time=clock.ElapsedMilliseconds,Serial=++serial,OcrRuns=cache.Reads};
                            due=clock.ElapsedMilliseconds+850;
                        }
                    }
                }
            }catch(OperationCanceledException){throw;}
            catch(Exception){latest=null;delay=400;}
            await Task.Delay(delay,token).ConfigureAwait(false);
        }
    }
}
}
