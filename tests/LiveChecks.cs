using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Glide;

class LiveChecks {
    static void Check(bool value,string label){
        if(!value)throw new Exception(label);
        Console.WriteLine("PASS "+label);
    }
    static async Task WaitFor(Func<bool> ready){
        for(int i=0;i<100 && !ready();i++)await Task.Delay(70);
    }
    public static int Run(){
        var f=new Form{Text="Glide · live fixture",Width=640,Height=380};
        var btn=new Button{Text="Reports",Width=260,Height=75,Left=38,Top=50,Font=new System.Drawing.Font("Segoe UI",20)};
        var password=new TextBox{AccessibleName="Password",UseSystemPasswordChar=true,Left=45,Top=170};
        int count=0,code=1;
        btn.Click+=(s,e)=>count++;
        f.Controls.AddRange(new Control[]{btn,password});
        var guide=new ScreenGuide();
        var token=CancellationToken.None;
        f.Shown+=async (s,e)=>{
            try{
                f.Activate();btn.Focus();await Task.Delay(350);
                var w=Desktop.Describe(f.Handle);
                var clock=Stopwatch.StartNew();
                using(var live=new LiveScreen(w.Handle)){
                    guide.Live=live;
                    await WaitFor(()=>live.Read(w)!=null);
                    var first=live.Read(w);
                    Check(first!=null && first.Controls.Any(c=>c.Name=="Reports"),"automatic scan before a voice request");
                    Check(first.Lines!=null && first.Lines.Any(l=>l.Text.Contains("Reports")),"background OCR");
                    Console.WriteLine("First snapshot "+clock.ElapsedMilliseconds+" ms");
                    clock.Restart();
                    await guide.Handle("show numbers",w,token);
                    Check(guide.Active && count==0,"show numbers without executing an action");
                    Console.WriteLine("Warm list "+clock.ElapsedMilliseconds+" ms");
                    guide.Clear();
                    await WaitFor(()=>live.Count>=first.Serial+2);
                    var steady=live.Read(w);
                    Check(steady!=null && steady.Serial>=first.Serial+2 && steady.OcrRuns<steady.Serial,"unchanged screen reuses OCR");
                    btn.Text="Invoices";clock.Restart();
                    await WaitFor(()=>live.Current && live.Read(w).Controls.Any(c=>c.Name=="Invoices"));
                    var changed=live.Read(w);
                    Check(changed!=null && changed.Serial>first.Serial && changed.Controls.Any(c=>c.Name=="Invoices"),"same-window change detected");
                    Check(changed.Lines.Any(l=>l.Text.Contains("Invoices")),"new pixels refresh OCR");
                    Console.WriteLine("Changed label observed in "+clock.ElapsedMilliseconds+" ms");
                    await guide.Handle("click invoices",w,token);
                    btn.Text="Archive";
                    bool rejected=false;
                    try{await guide.Handle("confirm action",w,token);}catch(Exception){rejected=true;}
                    Check(rejected && count==0,"stale proposal blocked");
                    using(var second=new Form{Text="Other fixture"}){
                        second.Show();second.Activate();await Task.Delay(350);
                        Check(Desktop.GetForegroundWindow()==second.Handle && live.Read(w)==null,"focus change invalidates old view");
                        second.Close();
                    }
                    f.Activate();btn.Focus();await WaitFor(()=>live.Current);
                    Check(live.Current,"fresh view after return");
                    password.Focus();
                    await WaitFor(()=>!live.Current);
                    Check(password.Focused && !live.Current,"password focus suppresses live view");
                    bool protectedField=false;
                    try{await guide.Handle("show numbers",w,token);}catch(Exception ex){protectedField=ex.Message.Contains("protected field");}
                    Check(protectedField && !guide.Active,"no fallback scan on a protected field");
                    btn.Focus();await WaitFor(()=>live.Current);
                    Check(live.Current,"resume after leaving password field");
                    live.Dispose();int n=live.Count;
                    await Task.Delay(1400);
                    Check(live.Read(w)==null && !live.Running && live.Count==n,"stop clears cache and stops publication");
                    code=0;
                }
            }catch(Exception ex){Console.WriteLine(ex);}
            finally{guide.Clear();f.Close();}
        };
        Application.Run(f);return code;
    }
}
