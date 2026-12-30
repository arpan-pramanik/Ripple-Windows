using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Web.Script.Serialization;
using Microsoft.Win32;

partial class RippleWindows {
    static readonly string[][] choices=Resource("choices").Split('\n').Select(x=>x.Trim().Split('|')).Where(x=>x.Length==8 && !x[0].Contains(" ")).ToArray();
    readonly HashSet<string> picks=new HashSet<string>();
    readonly HashSet<string> installs=new HashSet<string>();
    string preferenceGroup="All", packageGroup="All";
    static bool Matches(string text,string query){
        return query.Trim().Split(' ').All(part=>text.IndexOf(part,StringComparison.OrdinalIgnoreCase)>=0);
    }
    TextBox Field(string label,string value,Action<string> change){
        var t=new TextBox{Background=B(surface),Foreground=B(ink),CaretBrush=B(primary),BorderThickness=new Thickness(0),
            Padding=Pad(7,6),FontSize=15,Text=value,MaxLength=180,VerticalContentAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(t,label);t.ToolTip=label;
        t.TextChanged+=delegate{change(t.Text);};
        return t;
    }
    void Browser(StackPanel p,string hint,IEnumerable<string> groups,string current,Action<string> remember,Action<StackPanel,string,string> fill){
        var results=Stack();
        var chips=new WrapPanel();
        var bar=new DockPanel();
        var input=Field(hint,"",v=>{results.Children.Clear();fill(results,current,v);});
        var clear=Tool("Clear search","\uE711",()=>{input.Clear();input.Focus();});
        Right(bar,clear);
        bar.Children.Add(Gap(Glyph("\uE721",17,sub),0,0,10,6));
        var overlay=new Grid();
        overlay.Children.Add(input);
        var placeholder=Gap(Text(hint,14,sub),0,0,10);placeholder.IsHitTestVisible=false;
        input.TextChanged+=delegate{placeholder.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;};
        overlay.Children.Add(placeholder);bar.Children.Add(overlay);
        p.Children.Add(Gap(Box(surface,24,bar,6,2),0,12));
        Action render=null;
        render=()=>{
            chips.Children.Clear();
            foreach(string name in groups.Distinct()){
                string item=name;
                var b=Btn(item,()=>{current=item;remember(item);render();},"",item==current,item!=current);
                b.Height=32;b.Padding=Pad(13,0);
                chips.Children.Add(Gap(b,0,6,0,6));
            }
            results.Children.Clear();fill(results,current,input.Text);Enter(results);
        };
        p.Children.Add(Gap(chips,0,8));p.Children.Add(results);render();
    }

    bool Current(string[] c){
        try {
            string key=c[4].StartsWith("HKCU:")?c[4].Substring(5):@"Software\Microsoft\Windows\CurrentVersion\"+c[4];
            object v=Registry.GetValue(@"HKEY_CURRENT_USER\"+key,c[5],null);
            return v is int && (int)v==Int32.Parse(c[6]);
        }catch(Exception){return false;}
    }
    static readonly string[][] links=(
        "Privacy|App permissions|Choose which apps can use your camera, microphone and location.|privacy\n"+
        "Gaming|Graphics preferences|Pick a GPU for individual games and apps.|display-advancedgraphics\n"+
        "Gaming|Game capture|Choose video quality, sound and recording time.|gaming-gamedvr\n"+
        "Performance|Startup apps|Keep only the apps you want at sign-in.|startupapps\n"+
        "Updates|Windows Update|Check for updates and manage pauses.|windowsupdate\n"+
        "Updates|Active hours|Choose when Windows can restart.|windowsupdate-activehours\n"+
        "Updates|Delivery Optimization|Control update sharing and bandwidth.|delivery-optimization\n"+
        "Updates|Update history|See installed updates and recent failures.|windowsupdate-history\n"+
        "Power|Power and sleep|Change sleep, display and battery settings.|powersleep\n"+
        "Sound|Sound devices|Choose your microphone, speakers and volume.|sound\n"+
        "Sound|Volume mixer|Set the output level for individual apps.|apps-volume\n"+
        "Notifications|Notification preferences|Choose which apps can interrupt you.|notifications\n"+
        "Colors|App and Windows colors|Choose light, dark or custom colors.|colors\n"+
        "Colors|Desktop background|Pick a picture, solid color or slideshow, then choose the fit, timing and shuffle.|personalization-background\n"+
        "Colors|Windows themes|Apply a saved theme to Windows.|themes\n"+
        "Taskbar|Taskbar preferences|Change taskbar behavior and visible icons.|taskbar\n"+
        "Start|Start menu|Choose folders, pinned apps and suggestions.|personalization-start\n"+
        "Region|Date and time|Pick a time zone or sync the clock.|dateandtime\n"+
        "Region|Language and keyboard|Install languages or change keyboard layouts.|regionlanguage\n"+
        "Region|Regional format|Set your home region and formats for dates and numbers.|regionformatting"
    ).Split('\n').Select(x=>x.Split('|')).ToArray();

    void Preferences(StackPanel p){
        Note(p,"Pick changes to review. Open takes you straight to Windows for options that depend on this PC.");
        Browser(p,"Search settings",new[]{"All","Privacy","Gaming","Performance","Updates","Power","Sound","Notifications","Taskbar","Start","Explorer","Colors","Region","Access"},preferenceGroup,x=>preferenceGroup=x,
            (list,group,q)=>{
                Func<string[],bool> include=c=>(group=="All"||group==c[1]) && Matches(String.Join(" ",c.Skip(1).Take(3)),q);
                foreach(var c in choices.Where(include)){
                    var item=c;
                    bool supported=windowsBuild==0||windowsBuild>=int.Parse(c[7]);
                    FrameworkElement toggle=supported?Switch("Choose "+c[2],picks.Contains(c[0]),on=>{
                        if(on)picks.Add(item[0]);else picks.Remove(item[0]);return true;
                    },"Apply","Keep"):(FrameworkElement)Text("Newer Windows",12,sub);
                    list.Children.Add(Row(c[2],c[1]+"  /  "+c[3]+(Current(c)?" Already set.":""),toggle));
                }
                foreach(var l in links.Where(l=>(group=="All"||group==l[0]) && Matches(String.Join(" ",l),q))){
                    string uri="ms-settings:"+l[3];
                    list.Children.Add(Row(l[1],l[2],Btn("Open",()=>Open(uri),"",false,true)));
                }
                if((group=="All"||group=="Performance") && Matches("startup scheduled tasks scripts",q))
                    list.Children.Add(Row("Scheduled tasks","Review automatic tasks and scripts in Task Scheduler.",Btn("Open",()=>Open(Path.Combine(Environment.SystemDirectory,"taskschd.msc")),"",false,true)));
                if((group=="All"||group=="Access") && Matches("access user account control UAC notification level",q))
                    list.Children.Add(Row("User Account Control","Choose when Windows asks before allowing changes.",Btn("Open",()=>Open(Path.Combine(Environment.SystemDirectory,"UserAccountControlSettings.exe")),"",false,true)));
                if((group=="All"||group=="Region") && Matches("region language system locale",q))
                    list.Children.Add(Row("System locale","Open Region and choose the Administrative tab.",Btn("Open",()=>Open(Path.Combine(Environment.SystemDirectory,"intl.cpl")),"",false,true)));
                if((group=="All"||group=="Power") && Matches("power plan scheme battery",q))
                    list.Children.Add(Row("Power plans","Choose from the plans installed on this PC.",Btn("Show plans",()=>PowerPlans(list),"",false,true)));
                if(list.Children.Count==0)Note(list,"Nothing found. Try another category or a shorter search.");
            });
    }

    static string SystemTool(string file,string args){
        using(var process=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,file),args){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage)})){
            var errors=process.StandardError.ReadToEndAsync();
            string output=process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if(process.ExitCode!=0)throw new IOException(errors.Result.Trim().Length>0?errors.Result.Trim():"Windows couldn't complete this task.");
            return output;
        }
    }
    static IEnumerable<string[]> ParsePlans(string data){
        foreach(string line in data.Split('\n')){
            Match m=Regex.Match(line,@"(?i)\b([0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12})\s+\((.*)\)\s*(\*)?");
            Guid id;
            if(m.Success && Guid.TryParse(m.Groups[1].Value,out id))yield return new[]{id.ToString(),m.Groups[2].Value,m.Groups[3].Value};
        }
    }
    void PowerPlans(StackPanel list){
        try {
            var plans=ParsePlans(SystemTool("powercfg.exe","/list")).ToList();
            if(!plans.Any())throw new IOException("No plans found. Try Power and sleep in Windows Settings.");
            list.Children.Clear();
            foreach(var plan in plans){
                string[] selected=plan;
                list.Children.Add(Row(plan[1],plan[2]=="*"?"Current power plan":"Available on this PC",
                    plan[2]=="*"?null:Btn("Use plan",()=>Confirm("Switch power plan?",selected[1]+" will take effect immediately. Return here to switch back.","Use plan",()=>{
                        TaskRun("Power plan",log=>{
                            log("Switching to "+selected[1]);
                            SystemTool("powercfg.exe","/setactive "+selected[0]);
                            log("Active plan  "+selected[0]);
                        });
                    }),"",false,true)));
            }
        }catch(Exception e){MessageBox.Show(this,e.Message,"Power plans");}
    }

    class SavedPlan {
        public int format {get;set;}
        public string[] settings {get;set;}
        public string[] software {get;set;}
        public int[] appearance {get;set;}
        public bool background {get;set;}
    }
    string ExportPlan(bool live){
        var data=new SavedPlan{format=1,settings=live?choices.Where(Current).Select(c=>c[0]).ToArray():picks.OrderBy(x=>x).ToArray(),
            software=live?new string[0]:installs.OrderBy(x=>x).ToArray(),background=!live && tune,
            appearance=live?new int[0]:Enumerable.Range(1,hide.Length).Where(i=>hide[i-1]).ToArray()};
        return new JavaScriptSerializer().Serialize(data);
    }
    void ImportPlan(string raw){
        if(raw.Length>65536)throw new InvalidDataException("This profile is too large.");
        var data=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=8}.Deserialize<SavedPlan>(raw);
        if(data==null || data.format!=1 || data.settings==null || data.software==null || data.appearance==null ||
            data.settings.Any(id=>!choices.Any(c=>c[0]==id)) || data.software.Any(id=>!packages.Any(c=>c[2]==id)) ||
            data.appearance.Any(i=>i<1||i>hide.Length))throw new InvalidDataException("This file isn't a supported Ripple profile.");
        picks.Clear();picks.UnionWith(data.settings);
        installs.Clear();installs.UnionWith(data.software);
        for(int i=0;i<hide.Length;i++)hide[i]=data.appearance.Contains(i+1);
        tune=data.background;
        // Loading a profile never schedules deletion.
        profileLoaded=true;
        changes.Clear();
        foreach(var app in apps)app.chosen=false;
        user=system=prefetch=false;
    }
    void SaveProfile(bool live){
        try {
            var save=new SaveFileDialog{Filter="Ripple profile|*.ripple",FileName=live?"Current.ripple":"My settings.ripple"};
            if(save.ShowDialog(this)==true)File.WriteAllText(save.FileName,ExportPlan(live),new UTF8Encoding(false));
        }catch(Exception e){MessageBox.Show(this,e.Message,"Save profile");}
    }
    void LoadProfile(){
        try {
            var read=new OpenFileDialog{Filter="Ripple profile|*.ripple"};
            if(read.ShowDialog(this)!=true)return;
            var info=new FileInfo(read.FileName);
            if(info.Length>65536 || (info.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Choose a small local profile.");
            string raw=File.ReadAllText(read.FileName);
            Confirm("Load these choices?","This replaces pending settings and software choices, and clears any pending removals and cleanup. Nothing runs now.","Load",()=>{
                try {ImportPlan(raw);Draw("Profiles");}catch(Exception e){MessageBox.Show(this,e.Message,"Load profile");}
            });
        }catch(Exception e){MessageBox.Show(this,e.Message,"Load profile");}
    }
    void Profiles(StackPanel p){
        Note(p,"Carry your choices to another Windows PC. Profiles never include accounts, app removals or file cleanup.");
        p.Children.Add(Row("Save my plan",picks.Count+" settings, "+hide.Count(x=>x)+" appearance choices and "+installs.Count+" software selections. Background preference included.",Btn("Save",()=>SaveProfile(false),"",true),"\uE74E"));
        p.Children.Add(Row("Capture current settings","Save the supported options in Tune that are already active on this account.",Btn("Capture",()=>SaveProfile(true),"",false,true),"\uE81E",1));
        p.Children.Add(Row("Load a profile","Review settings here and run software installs separately in Get apps.",Btn("Choose file",LoadProfile,"",false,true),"\uE8B7",2));
        Label(p,"Your choices");
        if(tune)p.Children.Add(Row("Reduce background activity","Windows",null));
        for(int i=0;i<hide.Length;i++)if(hide[i])p.Children.Add(Row(features[i],"Appearance  /  Disable",null));
        foreach(var item in packages.Where(c=>installs.Contains(c[2])))p.Children.Add(Row(item[1],"Get apps  /  Install separately",null));
        foreach(var item in choices.Where(c=>picks.Contains(c[0])))p.Children.Add(Row(item[2],item[1],null));
        p.Children.Add(Btn("Browse settings",()=>Draw("Tune")));
    }
}
