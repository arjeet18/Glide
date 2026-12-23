using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Glide;

public static class ScreenChecks {
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);
    }
    public static void Routes(){
        var p=new Preferences();
        Check(p.Resolve("screen dikhao")=="show numbers" && p.Resolve("स्क्रीन दिखाओ")=="show numbers","screen in Hinglish");
        Check(p.Resolve("choose Three.")=="choose 3" && ScreenActions.Goal("choose 3"),"number route");
        Check(ScreenActions.Goal("i want to update my profile") && ScreenActions.Goal("click settings then click appearance"),"natural and sequential routing");
        Check(!ScreenActions.Goal("type click something") && !ScreenActions.Goal("open brave") && !ScreenActions.Goal("click this"),"preserve dictation and direct shortcuts");
        Check(p.Resolve("do not click settings")=="cancel","negated screen task");
        Check(p.Resolve("Settings pe click karo")=="click settings","Hinglish label request");
        var controls=new[]{new ControlRef{Name="Settings"},new ControlRef{Name="Account settings"}};
        Check(ScreenActions.Match("click settings",controls).Single()==controls[0],"prefer complete label");
        Check(ScreenActions.Match("click settings",controls.Concat(controls)).Length==2,"duplicates remain ambiguous");
    }
    public static int Run(){
        int code=1,clicks=0;
        var f=new Form{Text="Glide screen fixture",Width=600,Height=360};
        var button=new Button{Text="Preferences",Width=180,Height=48,Left=40,Top=42};
        var edit=new TextBox{AccessibleName="Project name",Width=240,Left=40,Top=160};
        var other=new Button{Text="Support",AccessibleName="Help",Width=165,Height=52,Left=240,Top=105,Font=new System.Drawing.Font("Segoe UI",16)};
        int help=0;other.Click+=(s,e)=>help++;
        var check=new CheckBox{Text="Use dark theme",Width=200,Left=40,Top=210};
        button.Click+=(s,e)=>{clicks++;button.Text="Appearance";};
        var print=new Button{Text="Print",Width=110,Height=48,Left=410,Top=42};
        int printed=0;print.Click+=(s,e)=>printed++;
        f.Controls.AddRange(new Control[]{button,edit,other,check,print});
        var guide=new ScreenGuide();
        var token=CancellationToken.None;
        f.Shown+=async (sender,args)=>{
            try{
                f.Activate();await Task.Delay(450);
                var w=Desktop.Describe(f.Handle);
                ScreenActions.Check(w);
                var list=await Task.Run(()=>Desktop.Scan(w,true));
                foreach(var item in list)Console.WriteLine(item.Id+" "+item.Name+" "+item.Operation);
                string summary=await guide.Handle("show numbers",w,token);
                Console.WriteLine("Panel="+guide.Active+" fixture="+w.Handle+" foreground="+Desktop.GetForegroundWindow());
                Check(guide.Active && Desktop.GetForegroundWindow()==w.Handle,"screen panel keeps focus · "+summary);
                int index=list.FindIndex(x=>x.Name=="Preferences")+1;
                Check(index>0 && index<=8,"target numbered");
                await guide.Handle("choose "+index,w,token);
                Check(clicks==0,"number alone never executes");
                button.Text="Changed";
                try{await guide.Handle("confirm action",w,token);throw new Exception("stale action accepted");}
                catch(Exception ex){Check(ex.Message!="stale action accepted" && clicks==0,"reject stale label");}
                button.Text="Preferences";
                await guide.Handle("click preferences then click appearance",w,token);
                Check(clicks==0,"review first step");
                Console.WriteLine(await guide.Handle("confirm action",w,token));
                Check(clicks==1 && guide.Active,"rescan after first action");
                Console.WriteLine(await guide.Handle("confirm action",w,token));
                Check(clicks==2 && !guide.Active,"second step independently confirmed");
                var visual=await Task.Run(()=>Vision.Inspect(w));
                Console.WriteLine("Visual labels "+String.Join(" | ",visual.Select(l=>l.Text)));
                var hit=await Task.Run(()=>ScreenActions.ByText("click support",list.ToArray(),visual));
                Check(hit!=null && hit.Name=="Help","OCR connects visible label to accessible control");
                await guide.Handle("click support",w,token);
                Check(help==0,"visual proposal waits for confirmation");
                await guide.Handle("confirm action",w,token);
                Check(help==1,"recheck visual label and click once");
                var request=await Task.Run(()=>{
                    var p=new Preferences();
                    var audio=VoiceTests.Make("I want a paper copy of this document","en",16000);
                    string raw=Language.Quick(Offline.CommandVoice(audio,false),Offline.CommandVoice(audio,true),p);
                    if(String.IsNullOrEmpty(raw))using(var service=new SpeechService(null)){
                        service.Prepare(token);raw=service.Recognize(audio,token);
                    }
                    return p.Resolve(raw);
                });
                Console.WriteLine("Natural voice request "+request);
                Check(ScreenActions.Goal(request),"spoken goal routes to screen");
                await guide.Handle(request,w,token);
                Check(printed==0 && guide.Active,"natural request waits for review");
                await guide.Handle("confirm action",w,token);
                Check(printed==1,"speech to semantic match to mock Print button");
                if(list.Any(c=>c.Name=="Project name" && c.Operation=="Focus")){
                    Console.WriteLine(await guide.Handle("focus project name",w,token));
                    Check(edit.Focused && !guide.Active,"focus an explicitly named field immediately");
                }
                if(list.Any(c=>c.Name=="Use dark theme")){
                    await guide.Handle("toggle use dark theme",w,token);
                    Console.WriteLine(await guide.Handle("confirm action",w,token));
                    Check(check.Checked,"toggle a checkbox");
                }
                await Task.Run(()=>{
                    var p=new Preferences();
                    foreach(var phrase in new[]{"show numbers","choose two","confirm action","more choices","स्क्रीन दिखाओ"}){
                        var audio=VoiceTests.Make(phrase,phrase[0]<128?"en":"hi",16000);
                        var en=Offline.CommandVoice(audio,false);var hi=Offline.CommandVoice(audio,true);
                        var actual=p.Resolve(Language.Quick(en,hi,p));
                        Console.WriteLine(phrase+" => "+actual+" ["+en+" / "+hi+"]");
                        Check(actual==p.Resolve(phrase),"screen voice "+phrase);
                    }
                    int hits=0;
                    var goals=new[]{"Change the color theme","I want to print a paper copy","Where can I change my password","I need support"};
                    var labels=new[]{"Appearance","Print","Security","Help"};
                    for(int i=0;i<goals.Length;i++){
                        int chosen=Planner.ScreenChoice(goals[i],labels,token);
                        Console.WriteLine(goals[i]+" => "+chosen+" expected "+i);
                        if(i==chosen)hits++;
                    }
                    Console.WriteLine("Model matches "+hits+"/4");
                    Check(hits>=3,"local constrained inference");
                    var novel=new[]{"Purchase history","Delivery address","Payment methods","Customer service"};
                    var tasks=new[]{"Show me my previous orders","Change where the parcel goes","Add another credit card","Talk to an agent"};
                    int matches=0;
                    for(int i=0;i<tasks.Length;i++){
                        int choice=Planner.ScreenChoice(tasks[i],novel,token);
                        Console.WriteLine(tasks[i]+" => "+choice+" expected "+i);
                        if(choice==i)matches++;
                    }
                    Console.WriteLine("Unexpanded labels "+matches+"/4");
                    Check(Planner.ScreenChoice("I need support",new[]{"Help","Help"},token)==-1,"duplicate scores abstain");
                });
                code=0;
            }catch(Exception ex){Console.WriteLine(ex);}
            finally{guide.Clear();Planner.Close();f.Close();}
        };
        Application.Run(f);return code;
    }
}
