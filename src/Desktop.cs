using System;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Windows.Forms;

namespace Glide {
public class ControlRef {
    public int Id;
    public string Name, Role, Operation="Click";
    public AutomationElement Element;
    public override string ToString() { return "#" + Id + "    " + Name + "   ·   " + Role; }
}
public class WindowRef {
    public IntPtr Handle;
    public uint Pid;
    public string Title;
    public override string ToString() { return Title + "  [" + Pid + "]"; }
}
public static class Desktop {
    delegate bool Visitor(IntPtr h, IntPtr arg);
    [DllImport("user32")] static extern bool EnumWindows(Visitor cb, IntPtr arg);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern bool ShowWindowAsync(IntPtr h,int n);
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h,int id);
    [StructLayout(LayoutKind.Explicit,Size=40)] struct Input {
        [FieldOffset(0)] public uint kind;
        [FieldOffset(8)] public ushort key;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint flags;
    }
    [DllImport("user32",SetLastError=true)] static extern uint SendInput(uint count,Input[] data,int size);
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    static Input[] BuildChord(Keys[] keys) {
        var data=new Input[keys.Length*2];
        for(int i=0;i<keys.Length;i++){
            var key=keys[i];
            uint extended=key==Keys.LWin || key==Keys.Left || key==Keys.Right ||
                (key>=Keys.VolumeMute && key<=Keys.MediaPlayPause)?1u:0u;
            data[i]=new Input{kind=1,key=(ushort)key,flags=extended};
            data[data.Length-1-i]=new Input{kind=1,key=(ushort)key,flags=extended|2u};
        }
        return data;
    }
    internal static void Chord(WindowRef w,Keys[] keys,CancellationToken token) {
        var data=BuildChord(keys);
        foreach(var key in new[]{Keys.ControlKey,Keys.ShiftKey,Keys.Menu,Keys.LWin,Keys.RWin})
            if(GetAsyncKeyState((int)key)<0)throw new Exception("Release modifier keys");
        Check(w,true);token.ThrowIfCancellationRequested();
        if(SendInput((uint)data.Length,data,40)!=data.Length)throw new Exception("Shortcut blocked · "+Marshal.GetLastWin32Error());
    }
    public static WindowRef Describe(IntPtr h) {
        uint pid;
        GetWindowThreadProcessId(h,out pid);
        var title=new StringBuilder(1024);
        GetWindowText(h,title,title.Capacity);
        return new WindowRef {Handle=h,Pid=pid,Title=title.ToString()};
    }
    public static WindowRef[] Windows() {
        var list=new List<WindowRef>();
        int self=Process.GetCurrentProcess().Id;
        EnumWindows(delegate(IntPtr h, IntPtr arg) {
            if (IsWindowVisible(h)) {
                var w=Describe(h);
                if (w.Pid!=self && w.Title!="" && w.Title!="Program Manager") list.Add(w);
            }
            return true;
        },IntPtr.Zero);
        return list.ToArray();
    }
    public static void Check(WindowRef w,bool active) {
        if (Describe(w.Handle).Pid!=w.Pid || !IsWindowVisible(w.Handle) ||
            (active && GetForegroundWindow()!=w.Handle))
            throw new InvalidOperationException("Window changed or lost focus. Select it again.");
    }
    public static List<ControlRef> Scan(WindowRef w,bool screen=false,CancellationToken token=default(CancellationToken)) {
        Check(w,false);
        var root=AutomationElement.FromHandle(w.Handle);
        var walker=TreeWalker.ControlViewWalker;
        var queue=new Queue<AutomationElement>();
        queue.Enqueue(root);
        var list=new List<ControlRef>();
        var timer=Stopwatch.StartNew();
        int visited=0;
        while(queue.Count>0 && visited<750 && list.Count<100 && timer.ElapsedMilliseconds<3500) {
            var parent=queue.Dequeue();
            for(var e=walker.GetFirstChild(parent);e!=null && visited++<750 && list.Count<100 &&
                timer.ElapsedMilliseconds<3500;e=walker.GetNextSibling(e)) {
                queue.Enqueue(e);
                token.ThrowIfCancellationRequested();
                string operation="Click";
                if(screen && e.Current.ControlType==ControlType.Edit && e.Current.IsKeyboardFocusable)operation="Focus";
                else if(screen && (bool)e.GetCurrentPropertyValue(AutomationElement.IsTogglePatternAvailableProperty))operation="Toggle";
                else if(screen && (bool)e.GetCurrentPropertyValue(AutomationElement.IsSelectionItemPatternAvailableProperty))operation="Select";
                else if (!(bool)e.GetCurrentPropertyValue(AutomationElement.IsInvokePatternAvailableProperty)) continue;
                var info=e.Current;
                if (info.IsOffscreen || !info.IsEnabled || info.IsPassword || String.IsNullOrWhiteSpace(info.Name)) continue;
                list.Add(new ControlRef {Id=list.Count+1,Name=info.Name,Role=info.LocalizedControlType,Element=e,Operation=operation});
            }
        }
        return list;
    }
    internal static bool Belongs(AutomationElement e, WindowRef w) {
        var root=AutomationElement.FromHandle(w.Handle);
        for(int i=0;i<80 && e!=null;i++,e=TreeWalker.RawViewWalker.GetParent(e))
            if(Automation.Compare(e,root)) return true;
        return false;
    }
    static bool Until(Func<bool> ready,CancellationToken stop,int maxMs) {
        var watch=Stopwatch.StartNew();
        do {
            stop.ThrowIfCancellationRequested();
            if(ready()) return true;
            stop.WaitHandle.WaitOne(25);
        } while(watch.ElapsedMilliseconds<maxMs);
        return false;
    }
    static bool FullySelected(TextPattern text) {
        var ranges=text.GetSelection();
        return ranges.Length==1 && ranges[0].CompareEndpoints(TextPatternRangeEndpoint.Start,text.DocumentRange,TextPatternRangeEndpoint.Start)==0 &&
            ranges[0].CompareEndpoints(TextPatternRangeEndpoint.End,text.DocumentRange,TextPatternRangeEndpoint.End)==0;
    }
    public static int Run(WindowRef w,List<Step> steps,CancellationToken stop,bool activeOnly=false) {
        int verified=0;
        stop.ThrowIfCancellationRequested();
        Check(w,false);
        if (Describe(w.Handle).Title!=w.Title) throw new Exception("Title changed. Refresh the window list.");
        if(activeOnly) Check(w,true);
        else {
            if(IsIconic(w.Handle)) { ShowWindowAsync(w.Handle,9); Thread.Sleep(200); }
            SetForegroundWindow(w.Handle);
        }
        if(!Until(()=>GetForegroundWindow()==w.Handle,stop,700)) throw new Exception("Could not activate target. Focus it and retry.");
        Step previous=null;
        AutomationElement selectedField=null, preFind=null;
        foreach(var step in steps) {
            stop.ThrowIfCancellationRequested();
            Check(w,true);
            var before=previous; previous=step;
            if(step.Target!=null) {
                var e=step.Target.Element;
                if(!Belongs(e,w) || e.Current.Name!=step.Target.Name || !e.Current.IsEnabled || e.Current.IsOffscreen)
                    throw new Exception("Control changed. Scan again.");
                var invoke=(InvokePattern)e.GetCurrentPattern(InvokePattern.Pattern);
                Check(w,true);
                stop.ThrowIfCancellationRequested();
                invoke.Invoke();
            } else if(step.Text!=null) {
                AutomationElement focus=null;
                if(before!=null && before.Action=="find") {
                    if(!Until(()=>{
                        Check(w,true);
                        focus=AutomationElement.FocusedElement;
                        return focus!=null && focus.Current.ControlType==ControlType.Edit && Belongs(focus,w) &&
                            (preFind==null || !Automation.Compare(focus,preFind));
                    },stop,1400)) throw new Exception("Find field unavailable. No text entered.");
                } else focus=AutomationElement.FocusedElement;
                if(focus==null || !Belongs(focus,w) || focus.Current.IsPassword ||
                    (focus.Current.ControlType!=ControlType.Edit && focus.Current.ControlType!=ControlType.Document))
                    throw new Exception("Focus an accessible text field first.");
                object pattern;
                bool replace=before!=null && before.Action=="select all" && selectedField!=null;
                if(replace && (!Automation.Compare(focus,selectedField) ||
                    !FullySelected((TextPattern)focus.GetCurrentPattern(TextPattern.Pattern))))
                    throw new Exception("Selection changed. Stopped before typing.");
                if(focus.TryGetCurrentPattern(ValuePattern.Pattern,out pattern) &&
                    !((ValuePattern)pattern).Current.IsReadOnly && (replace || ((ValuePattern)pattern).Current.Value=="")) {
                    Check(w,true);
                    stop.ThrowIfCancellationRequested();
                    if(!focus.Current.HasKeyboardFocus) throw new Exception("Text focus changed.");
                    ((ValuePattern)pattern).SetValue(step.Text);
                    if(!Until(()=>((ValuePattern)pattern).Current.Value==step.Text,stop,650))
                        throw new Exception("Text did not match. Inspect the field before retrying.");
                    verified++;
                    continue;
                }
                var input=new List<Input>();
                foreach(char ch in step.Text) {
                    input.Add(new Input {kind=1,scan=ch,flags=4});
                    input.Add(new Input {kind=1,scan=ch,flags=6});
                }
                if(!focus.Current.HasKeyboardFocus) throw new Exception("Text focus changed.");
                Check(w,true);
                stop.ThrowIfCancellationRequested();
                if(SendInput((uint)input.Count,input.ToArray(),40)!=input.Count) throw new Exception("Input blocked or incomplete.");
            } else if(step.Action=="select all") {
                var focus=AutomationElement.FocusedElement;
                object pattern;
                if(focus!=null && Belongs(focus,w) && focus.Current.ControlType==ControlType.Edit &&
                    focus.TryGetCurrentPattern(TextPattern.Pattern,out pattern)) {
                    Check(w,true);
                    stop.ThrowIfCancellationRequested();
                    var text=(TextPattern)pattern;
                    text.DocumentRange.Select();
                    Func<bool> selected=()=>FullySelected(text);
                    if(!Until(selected,stop,180)) {
                        Check(w,true);
                        if(!focus.Current.HasKeyboardFocus) throw new Exception("Focus changed.");
                        stop.ThrowIfCancellationRequested();
                        text.DocumentRange.Select();
                        if(!Until(selected,stop,300)) throw new Exception("Could not verify selection. Stopped.");
                    }
                    selectedField=focus;
                    verified++;
                    continue;
                } else {
                    Check(w,true);
                    stop.ThrowIfCancellationRequested();
                    SendKeys.SendWait("^a");
                }
            } else {
                if(step.Action=="find") preFind=AutomationElement.FocusedElement;
                Check(w,true);
                stop.ThrowIfCancellationRequested();
                SendKeys.SendWait(Commands.Keys[step.Action]);
            }
            if(step!=steps.Last() && stop.WaitHandle.WaitOne(120)) stop.ThrowIfCancellationRequested();
        }
        return verified;
    }
}
}


