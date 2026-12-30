using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media.Animation;
using System.Windows.Input;

partial class RippleWindows {
    readonly string[] features={"Transparency","News and weather","Built-in Copilot","Search artwork","Web suggestions","Windows tips","Game Bar tips","Feedback requests"};
    readonly string[] explanations={
        "Make see-through menus and the taskbar solid.",
        "Hide the Widgets or news button on the taskbar.",
        "Hide the older Windows Copilot shortcut. The separate app is listed under Apps.",
        "Remove illustrations and daily highlights from the search box.",
        "Reduce Bing results and recent search suggestions.",
        "Hide suggested apps and tips in Start and Settings.",
        "Hide the welcome panel when you start a game.",
        "Stop Windows asking you to rate features."};
    string Summary(int n,string one,string many){return n+" "+(n==1?one:many);}
    void Draw(string name){
        if(repairing || restartPending)name="Repair";
        page=name; stageLabel=null;consoleBox=null;track=null;
        if(page=="Repair"){RepairPage();return;}
        if(page=="Welcome"){ DrawWelcome(); return; }
        var root=new DockPanel{Background=B(bg)};
        var left=new DockPanel{Width=204,Margin=new Thickness(14,22,6,18)};
        var brand=Stack(true);brand.Children.Add(Mark(false));
        var word=Stack(); word.Children.Add(Text("Ripple Windows",17,ink,true)); word.Children.Add(Text("by Arpan",12,sub));
        brand.Children.Add(Gap(word,0,0,10));DockTop(left,Gap(brand,3,24,13));
        var foot=Stack();
        foot.Children.Add(Gap(AccountCard(),0,12,8,8));
        foot.Children.Add(Gap(Text("Beta  •  v0.1.0",13,sub),0,3,16));
        var web=LinkBtn("arpanpramanik.in",()=>Open("https://arpanpramanik.in"),13,primary);
        web.HorizontalAlignment=HorizontalAlignment.Left;foot.Children.Add(Gap(web,0,0,16));
        Bottom(left,foot);
        var nav=Stack();nav.VerticalAlignment=VerticalAlignment.Top;
        Button selectedPage=null;
        foreach(int i in new[]{0,2,3,1,7,4,8,9,10,11,5,6}) {
            if(i==8 || i==5)nav.Children.Add(Gap(new Border{Background=B(shade),Height=1},6,6,16,16));
            string dest=navNames[i]; bool active=dest==page;
            var b=Btn(dest,()=>Draw(dest),navIcons[i],false,active);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Height=38;b.Padding=Pad(21,0);
            if(!active) foreach(TextBlock t in ((StackPanel)b.Content).Children)t.Foreground=B(sub);
            b.IsEnabled=(!changing||dest=="Activity") && (!busy||i<7);
            if(active)selectedPage=b;
            nav.Children.Add(Gap(b,0,2));
        }
        left.Children.Add(new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        if(selectedPage!=null)selectedPage.Loaded+=delegate{selectedPage.BringIntoView();};
        root.Children.Add(left);
        var main=new DockPanel{Margin=new Thickness(24,21,30,25)};
        var top=new DockPanel();
        var reload=Tool("Scan again","\uE72C",()=>Run("scan"));reload.IsEnabled=!busy;Right(top,reload);
        top.Children.Add(Text(page=="Review"?"Review changes":page,30));
        DockTop(main,Gap(top,0,19,3));
        if(page!="Overview" && page!="Review" && page!="Restore" && page!="Get apps" && page!="Components" && page!="Setup media" && !busy) {
            var bar=new DockPanel();
            if(needsScan||!scanned) Right(bar,Btn("Scan again",()=>Run("scan"),"\uE72C",true));
            else Right(bar,Btn("Review changes",()=>Draw("Review"),"\uE72A",true));
            if(page=="Activity" && logPath!="")Right(bar,Btn("Open log",()=>Open(logPath)));
            bar.Children.Add(Text(needsScan?"Scan again before making more changes.":scanned?"Changes wait for your approval.":"Scan to review changes.",14,sub));
            Bottom(main,Gap(bar,15,0,4));
        }
        var content=Stack();content.VerticalAlignment=VerticalAlignment.Top;
        switch(page){
            case "Overview":Overview(content);break;
            case "Tune":Preferences(content);break;
            case "Get apps":GetApps(content);break;
            case "Components":Components(content);break;
            case "Profiles":Profiles(content);break;
            case "Setup media":SetupPage(content);break;
            case "Appearance":
                Note(content,"Keep leaves your current settings alone. Choose Disable to make the change described below.");
                for(int i=0;i<features.Length;i++){
                    int j=i;
                    content.Children.Add(Row(features[i],explanations[i],Switch("Disable "+features[i],hide[i],v=>{hide[j]=v;return true;},"Disable","Keep")));
                }
                break;
            case "Apps":Apps(content);break;
            case "Cleanup":
                Note(content,"Choose which temporary files to clear. Locked files and linked folders are skipped.");
                Toggle(content,"User caches and temporary files","Clear old .tmp, .temp and .cache files, thumbnails, Direct3D and closed Chrome or Edge caches. Browser history and passwords stay.",user,v=>user=v);
                if(scanned)content.Children.Add(Gap(Text(SizeText()+" estimated across "+files+" files",14,primary,true),6,14,17));
                Toggle(content,"Windows temporary files","Clear stale temporary files and unpinned Windows download cache. Requires administrator approval.",system,v=>system=v);
                Toggle(content,"Prefetch traces","Windows uses these to open apps faster. Clearing them can slow the next few launches, especially on a hard drive.",prefetch,v=>prefetch=v);
                Label(content,"File safety");
                Note(content,"Only temporary files at least seven days old are eligible in Temp. Close apps and save your work first. Ripple Windows skips Downloads, Documents and the Recycle Bin.");
                break;
            case "Windows":
                RepairChoice(content);
                Toggle(content,"Reduce background activity","Limit selected background apps, game recording, personalized suggestions and automatic installation of suggested apps.",tune,v=>tune=v);
                content.Children.Add(Row("Need to undo a change?","Restore preferences or open Windows recovery tools.",Btn("Restore",()=>Draw("Restore"),"",false,true)));
                break;
            case "Restore":RestorePage(content);break;
            case "Review":Review(content);break;
            case "Activity":Activity(content);break;
        }
        var scroller=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=content};
        main.Children.Add(scroller);root.Children.Add(main);ShowBody(root);
        Enter(content);
        if(consoleBox!=null)consoleBox.ScrollToEnd();
    }
    void Overview(StackPanel p){
        var hero=new Grid();hero.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
        hero.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});
        var art=Mark(true);Grid.SetColumn(art,1);art.MaxHeight=185;hero.Children.Add(art);
        var h=Stack();
        string title=busy?"Scanning your PC":error!=""?"Scan interrupted":needsScan?stage:"Ready to review";
        h.Children.Add(Text(title,32,ink));
        string info=busy?stage:error!=""?"Open Activity to check what went wrong.":needsScan?"Check Activity for the results of your last run.":
            SizeText()+" of user cache found. "+Summary(apps.Count,"optional app","optional apps")+" detected.";
        stageLabel=Gap(Text(info,15,sub),8,20);h.Children.Add(stageLabel);
        var action=Btn(busy?"Scanning…":scanned?"Review changes":"Scan again",()=>{if(scanned) Draw("Review");else Run("scan");},scanned?"\uE72A":"\uE72C",true);
        action.HorizontalAlignment=HorizontalAlignment.Left;action.IsEnabled=!busy;h.Children.Add(action);
        hero.Children.Add(h);p.Children.Add(Box(tone,30,hero,26,21));
        if(!AdminReady && !busy)p.Children.Add(Row("Account access only","Windows maintenance is off.",Btn("Allow admin access",RequestAdmin)));
        if(afterRepair)Note(p,"Windows restarted. Review your cleanup choices when you're ready.");
        else RepairChoice(p);
        p.Children.Add(Gap(Text("Your plan",20,ink,true),24,12,5));
        int count=hide.Count(x=>x);
        LinkRow(p,1,"Appearance",count==0?"Keep your current Windows appearance":Summary(count,"feature","features")+" to turn off",0);
        LinkRow(p,2,"Optional apps",scanned?apps.Count(x=>x.chosen)+" selected for removal"+(apps.Any(x=>x.Used)?"  •  Review apps you may have used":""):"Review apps installed on this account",2);
        LinkRow(p,3,"Cache cleanup",Summary((user?1:0)+(system?1:0)+(prefetch?1:0),"category selected","categories selected"),1);
        LinkRow(p,7,"Tune",picks.Count==0?"Privacy, gaming, power and desktop preferences":picks.Count+" changes selected",1);
        LinkRow(p,4,"Windows",tune?"Reduce background activity":"No Windows tasks selected",3);
        if(issues>0) p.Children.Add(Gap(Text("Check Activity for "+Summary(issues,"warning","warnings")+".",14,warn),10));
    }
    void LinkRow(StackPanel p,int n,string title,string desc,int color){
        var row=Row(title,desc,Glyph("\uE76C",16,sub),navIcons[n],color);
        var b=new Button{Content=row,Padding=new Thickness(0),Foreground=B(primary),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        AutomationProperties.SetName(b,title+"   "+desc);
        b.Click+=delegate{Draw(navNames[n]);};p.Children.Add(b);
    }
    void Apps(StackPanel p){
        if(!scanned){Note(p,busy?"Checking your installed apps…":"Scan again to see installed apps.");return;}
        Note(p,"Switch on the apps you want to uninstall. Apps with signs of past use start off. Removing an app can erase local files and settings.");
        if(!apps.Any())Note(p,"No matching apps found. Check Activity for scan details.");
        Browser(p,"Search installed apps",new[]{"All","Selected","Used","Available"},"All",x=>{},(list,group,q)=>{
        foreach(var item in apps){
            if(!Matches(item.name,q) || (group=="Selected"&&!item.chosen) || (group=="Used"&&!item.Used) || (group=="Available"&&item.state!="Remove"&&item.state!="Optional"))continue;
            AppItem app=item;
            string info=app.state=="Running"?"Open now. Close it before applying changes.":app.Used?"Local data found. You may have used this app.":app.state=="Optional"?"Optional. Keep this if you use it.":app.state=="Remove"?"No signs of use found.":"Protected or unavailable.";
            FrameworkElement control;
            if(app.state=="Keep")control=Text("Kept",14,sub);
            else control=Switch("Remove "+app.name,app.chosen,chosen=>{
                if(chosen && app.Used) {
                    Confirm("Remove "+app.name+"?","You may have used this app before. Removing it can free space and reduce background activity. Windows may erase its settings, offline files and unsynced data.","Select for removal",()=>{app.chosen=true;Draw("Apps");});
                    return false;
                }
                app.chosen=chosen;return true;
            },"Remove","Keep");
            list.Children.Add(Row(app.name,info,control));
        }
        if(list.Children.Count==0)Note(list,"No apps match.");
        });
        p.Children.Add(Btn("Get more apps",()=>Draw("Get apps")));
    }
    void Review(StackPanel p){
        Note(p,"Save your work and close open apps before applying these changes.");
        if(apps.Any(x=>x.Used&&!x.chosen)) {
            var kept=String.Join(", ",apps.Where(x=>x.Used&&!x.chosen).Select(x=>x.name));
            p.Children.Add(Row("Keep apps you may have used?",kept+". Review them to choose which to remove.",Btn("Review apps",()=>Draw("Apps"),"",false,true)));
        }
        if(!Any()) {Note(p,"Nothing selected. Choose an option in the sidebar.");return;}
        if(hide.Any(x=>x))p.Children.Add(Row("Turn off",String.Join(", ",features.Where((s,i)=>hide[i])),null,navIcons[1],0));
        if(picks.Count>0)p.Children.Add(Row("Tune",String.Join(", ",choices.Where(c=>picks.Contains(c[0])).Select(c=>c[2]))+". Some changes need a sign-out.",null,navIcons[7],0));
        if(tune)p.Children.Add(Row("Reduce background activity","Limit game recording, selected background apps, suggested installs and personalization.",null,navIcons[4],3));
        if(apps.Any(x=>x.chosen)){
            p.Children.Add(Row("Uninstall for this account",String.Join(", ",apps.Where(x=>x.chosen).Select(x=>x.name)),null,navIcons[2],2));
            p.Children.Add(Gap(Text("App settings and locally stored data may be permanently lost.",14,warn,true),5,11,10));
        }
        var caches=new List<string>();
        if(user)caches.Add("Old temporary files and user caches ("+SizeText()+" estimated)");
        if(system)caches.Add("Windows temporary files and download cache");
        if(prefetch)caches.Add("Prefetch traces. Apps may open more slowly at first.");
        if(caches.Count>0)p.Children.Add(Row("Clear caches",String.Join("\n",caches),null,navIcons[3],1));
        Label(p,"Before you apply");
        if(!AdminReady && (protect||system||prefetch))
            p.Children.Add(Row("Account access only","Enable Windows maintenance for restore points and system cleanup. Your choices will stay here.",Btn("Allow admin access",RequestAdmin,"\uE7EF",false,true)));
        Toggle(p,"Create a Windows restore point","If approval is declined or Windows cannot create one, Ripple Windows logs a warning and continues with your other changes.",protect,v=>protect=v);
        if(system||prefetch)p.Children.Add(Gap(Text(AdminReady?"Windows maintenance runs separately. Account changes stay under your Windows user.":"Without admin approval, account changes, app removals, and user caches still run.",14,sub),13,5,6));
        var bar=Stack(true);bar.HorizontalAlignment=HorizontalAlignment.Right;
        bar.Children.Add(Btn("Back",()=>Draw("Overview")));
        bar.Children.Add(Btn("Apply changes",()=>{
            if(!AdminReady && (protect || system || prefetch)){
                if(picks.Count==0 && !user && !tune && !hide.Any(x=>x) && !apps.Any(x=>x.chosen)){RequestAdmin();return;}
                Confirm("Apply account changes only?","Windows cleanup and restore points will be skipped. Selected app removals, account settings and user cache cleanup will still run. Removed app data cannot be recovered by Ripple.","Apply to my account",()=>Run("apply"));
            } else if(protect)Run("apply");
            else Confirm("Continue without a new restore point?","Ripple Windows will still save your preference settings. Removed app data and cleared caches cannot be recovered by Ripple Windows.","Continue",()=>Run("apply"));
        },"\uE73E",true));
        p.Children.Add(Gap(bar,20));
    }
    void RestorePage(StackPanel p){
        if(!AdminReady)p.Children.Add(Btn("Allow admin access",RequestAdmin));
        Note(p,"Start with preferences if a Windows setting changed. For a wider problem, use a restore point from before the change.");
        var undo=Btn("Undo settings",()=>Confirm("Undo Ripple Windows settings?","Restore saved preferences for this account across Ripple Windows runs. Settings changed since then are left alone. This does not reinstall apps or recover files.","Restore",()=>Run("restore")),"",true);
        undo.IsEnabled=!busy;
        p.Children.Add(Row("Ripple Windows preferences","Restore your saved appearance and background settings.",undo,"\uE7A7",0));
        Label(p,"Windows recovery");
        var create=Btn("Create point",()=>{if(!AdminReady)RequestAdmin();if(AdminReady)Run("checkpoint");},"",false,true);
        create.IsEnabled=!busy;
        p.Children.Add(Row("Save the current system state","Windows may limit new restore points to one per day. This requires administrator approval.",create));
        p.Children.Add(Row("System Protection","Check whether Windows can save restore points for your system drive.",Btn("Check settings",()=>Open(Path.Combine(Environment.SystemDirectory,"SystemPropertiesProtection.exe")),"",false,true)));
        p.Children.Add(Row("Windows System Restore","Choose a point in the Windows wizard. Restoring can affect drivers, settings and installed programs and restart your PC.",Btn("Open wizard",()=>Open(Path.Combine(Environment.SystemDirectory,"rstrui.exe")),"",false,true)));
        Label(p,"Removed apps");
        Note(p,"Look for removed apps in Microsoft Store. Availability varies. Reinstalling cannot guarantee recovery of local app data. Cleared caches are not backed up.");
        var names=RemovedApps();
        foreach(string name in names){
            string query=Uri.EscapeDataString(name);
            p.Children.Add(Row(name,"Previously removed by Ripple Windows",Btn("Find in Store",()=>Open("ms-windows-store://search/?query="+query),"",false,true)));
        }
        if(names.Count==0)p.Children.Add(Btn("Open Microsoft Store",()=>Open("ms-windows-store://home"),"\uE719",false,true));
    }
    Button LinkBtn(string label,Action click,double size,string color){
        var b=new Button{
            Style=(Style)Application.Current.Resources["LinkButton"],
            Content=Text(label,size,color,true),
            Foreground=B(color),
            Height=22,
            Padding=new Thickness(0)
        };
        AutomationProperties.SetName(b,label);
        b.Click+=delegate {click();};
        return b;
    }
    FrameworkElement AccountCard(){
        var inner=Stack();
        if(account.IsSignedIn){
            var nameText=Text(account.DisplayName,13,ink,true);
            nameText.TextWrapping=TextWrapping.NoWrap;nameText.TextTrimming=TextTrimming.CharacterEllipsis;
            var emailText=Text(account.email,11,sub);
            emailText.TextWrapping=TextWrapping.NoWrap;emailText.TextTrimming=TextTrimming.CharacterEllipsis;
            inner.Children.Add(nameText);
            inner.Children.Add(Gap(emailText,1,8));
            var outBtn=LinkBtn("Sign out",()=>SignOut(),13,primary);
            outBtn.HorizontalAlignment=HorizontalAlignment.Left;
            outBtn.IsEnabled=!changing;
            inner.Children.Add(outBtn);
            return Box(tone,16,inner,12,10);
        }
        var label=Text("Offline mode",12,sub,true);
        inner.Children.Add(Gap(label,0,6));
        var inBtn=Btn("Sign in",()=>OpenSignIn(),"\uE77B",false,true);
        inBtn.Height=32;inBtn.Padding=Pad(12,0);inBtn.HorizontalAlignment=HorizontalAlignment.Left;
        inBtn.IsEnabled=!changing;
        inner.Children.Add(inBtn);
        return Box(shade,16,inner,12,10);
    }
    void DrawWelcome(){
        var root=new Grid{Background=B(bg)};
        var card=Stack();
        card.HorizontalAlignment=HorizontalAlignment.Center;
        card.VerticalAlignment=VerticalAlignment.Center;
        var art=Mark(true);art.MaxHeight=135;art.HorizontalAlignment=HorizontalAlignment.Center;
        card.Children.Add(Gap(art,0,14));
        var title=Text("Ripple Windows",32,ink,true);title.TextAlignment=TextAlignment.Center;title.HorizontalAlignment=HorizontalAlignment.Center;
        card.Children.Add(title);
        var tagline=Text("Windows debloater toolkit",15,sub);tagline.TextAlignment=TextAlignment.Center;tagline.HorizontalAlignment=HorizontalAlignment.Center;
        card.Children.Add(Gap(tagline,4,26));
        if(authBusy){
            var line=new Grid{Height=6,Width=260,ClipToBounds=true,Background=B(tone),HorizontalAlignment=HorizontalAlignment.Center};
            track=Box(primary,3,null);track.Width=84;track.HorizontalAlignment=HorizontalAlignment.Left;
            line.Children.Add(track);
            card.Children.Add(Gap(line,4,14));
            line.SizeChanged+=delegate{if(track!=null && track.Parent==line)ProgressWidth();};
            stageLabel=Text(authStatus,14,sub,true);stageLabel.TextAlignment=TextAlignment.Center;stageLabel.HorizontalAlignment=HorizontalAlignment.Center;
            card.Children.Add(Gap(stageLabel,0,18));
            var cancel=Btn("Cancel",()=>CancelSignIn(),"",false,true);
            cancel.HorizontalAlignment=HorizontalAlignment.Center;cancel.MinWidth=160;
            card.Children.Add(cancel);
        } else {
            var google=Btn("Sign in with Google",()=>StartSignIn(),"\uE77B",true);
            google.HorizontalAlignment=HorizontalAlignment.Center;google.MinWidth=240;google.Height=48;
            card.Children.Add(google);
            var offline=LinkBtn("Continue offline",ContinueOffline,14,primary);
            offline.HorizontalAlignment=HorizontalAlignment.Center;
            card.Children.Add(Gap(offline,10,0));
            if(authError!=""){
                var err=Text(authError,13,warn,true);err.TextAlignment=TextAlignment.Center;err.MaxWidth=360;err.HorizontalAlignment=HorizontalAlignment.Center;
                card.Children.Add(Gap(err,16,0));
            }
        }
        var logNote=Text("Default log folder is "+LogFolderCandidates()[0],12,sub);logNote.TextAlignment=TextAlignment.Center;logNote.HorizontalAlignment=HorizontalAlignment.Center;
        card.Children.Add(Gap(logNote,22,0));
        var box=Box(surface,30,card,56,42);
        box.MaxWidth=460;
        box.HorizontalAlignment=HorizontalAlignment.Center;
        box.VerticalAlignment=VerticalAlignment.Center;
        box.Margin=new Thickness(24);
        root.Children.Add(new ScrollViewer{Content=box,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        ShowBody(root);
        Enter(box);
    }
    static SortedSet<string> RemovedApps(){
        var names=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var folders=new List<string>{
            LogFolderCandidates()[0],
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Wisor","Logs"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Wisor")
        };
        foreach(string dirPath in folders){
            var folder=new DirectoryInfo(dirPath);
            try {
                if(!folder.Exists || (folder.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                var files=folder.GetFiles("wisor-*.log").Concat(folder.GetFiles("run-*.log"))
                    .OrderByDescending(x=>x.LastWriteTimeUtc).Take(50);
                foreach(var f in files){
                    if((f.Attributes&FileAttributes.ReparsePoint)!=0 || f.Length>2*1024*1024)continue;
                    foreach(string line in File.ReadLines(f.FullName)){
                        string msg=line;
                        int marker=line.IndexOf("] [INFO] ",StringComparison.Ordinal);
                        if(marker>=0) msg=line.Substring(marker+9);
                        if(msg.StartsWith("Removed ",StringComparison.Ordinal) && msg.Length>8 && msg.Length<100)
                            names.Add(msg.Substring(8));
                        if(names.Count>=30)return names;
                    }
                }
            } catch(IOException){} catch(UnauthorizedAccessException){}
        }
        return names;
    }
    string CurrentLogFolder(){
        if(!String.IsNullOrEmpty(logPath)){
            string d=Path.GetDirectoryName(logPath);
            if(!String.IsNullOrEmpty(d) && Directory.Exists(d)) return d;
        }
        foreach(string dir in LogFolderCandidates()){
            if(Directory.Exists(dir)) return dir;
        }
        string legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Wisor");
        return Directory.Exists(legacy)?legacy:"";
    }
    void Activity(StackPanel p){
        if(busy){
            stageLabel=Text(stage,22,ink,true);p.Children.Add(Gap(stageLabel,4,12,4));
            var line=new Grid{Height=6,ClipToBounds=true,Background=B(tone)};
            track=Box(primary,3,null);track.Width=110;track.HorizontalAlignment=HorizontalAlignment.Left;
            line.Children.Add(track);p.Children.Add(Gap(line,0,16));
            line.SizeChanged+=delegate{if(track!=null && track.Parent==line)ProgressWidth();};
        } else if(blocked || error!=""){
            string bannerBg=dark?"#3A211D":"#FFE2DD";
            string badgeBg=dark?"#5A2D26":"#FFC7BF";
            string accent=dark?"#FFB59F":"#963622";
            string heading=blocked?"Restore point unavailable":"Failed";
            string detail=error!=""?error:"Ripple Windows could not finish. Check the activity log below for details.";
            var row=new DockPanel();
            var badge=Box(badgeBg,19,Glyph("\uEA39",20,accent));badge.Width=badge.Height=44;
            row.Children.Add(Gap(badge,0,0,0,16));
            var text=Stack();
            text.Children.Add(Text(heading,18,ink,true));
            text.Children.Add(Gap(Text(detail,14,sub),3));
            row.Children.Add(text);
            stageLabel=null;
            p.Children.Add(Gap(Box(bannerBg,20,row,18,16),0,14));
            if(blocked) p.Children.Add(Row("No settings or apps changed","Windows may already have a recent point. You can check protection or return to Review to change your choice.",Btn("Restore options",()=>Draw("Restore"),"",false,true)));
        } else if(issues>0){
            string bannerBg=dark?"#3B301B":"#FFF0D4";
            string badgeBg=dark?"#5B4824":"#FFE0A8";
            string accent=dark?"#FFD27D":"#7C4E00";
            var row=new DockPanel();
            var badge=Box(badgeBg,19,Glyph("\uE7BA",20,accent));badge.Width=badge.Height=44;
            row.Children.Add(Gap(badge,0,0,0,16));
            var text=Stack();
            text.Children.Add(Text("Completed with "+Summary(issues,"warning","warnings"),18,ink,true));
            text.Children.Add(Gap(Text("Review the activity log below for details.",14,sub),3));
            row.Children.Add(text);
            stageLabel=null;
            p.Children.Add(Gap(Box(bannerBg,20,row,18,16),0,14));
        } else if(complete || scanned || checkpoint){
            string detail=auxiliary?stage:complete?(restore?stage+".":"All selected changes finished. Restart when convenient. Ripple Windows will not restart Windows."):(stage!=""?stage+".":"Ready.");
            var row=new DockPanel();
            var badge=Box(dark?"#1D5C49":"#A6ECD2",19,Glyph("\uE73E",20,primary));badge.Width=badge.Height=44;
            row.Children.Add(Gap(badge,0,0,0,16));
            var text=Stack();
            text.Children.Add(Text("Completed",18,ink,true));
            text.Children.Add(Gap(Text(detail,14,sub),3));
            row.Children.Add(text);
            stageLabel=null;
            p.Children.Add(Gap(Box(tone,20,row,18,16),0,14));
        } else {
            stageLabel=Text(stage!=""?stage:"No runs yet",22,ink,true);p.Children.Add(Gap(stageLabel,4,12,4));
        }
        var head=new DockPanel();
        Right(head,Tool("Copy output","\uE8C8",()=>{try{Clipboard.SetText(transcript.ToString());}catch(Exception ex){MessageBox.Show(ex.Message);}}));
        head.Children.Add(Text("Activity log",16,ink,true));p.Children.Add(head);
        consoleBox=new TextBox{IsReadOnly=true,Height=280,FontFamily=new FontFamily("Consolas"),FontSize=14,
            Background=B("#0D211B"),Foreground=B("#D3F5E7"),BorderThickness=new Thickness(0),TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Text=transcript.ToString()};
        p.Children.Add(Box("#0D211B",20,consoleBox,16,16));
        if(!String.IsNullOrEmpty(logPath)) p.Children.Add(Gap(Text("Log file: "+logPath,12,sub),10,4,4));
        var actions=Stack(true);
        string dir=CurrentLogFolder();
        if(!String.IsNullOrEmpty(dir)){
            actions.Children.Add(Btn("Open log folder",()=>Open(dir),"\uE838"));
        }
        if(!repairing && !AdminReady && transcript.ToString().IndexOf("administrator",StringComparison.OrdinalIgnoreCase)>=0){
            actions.Children.Add(Gap(Btn("Allow admin access",RequestAdmin,"\uE7EF",false,true),0,0,10));
        }
        if(actions.Children.Count>0) p.Children.Add(Gap(actions,6));
    }
    void Confirm(string heading,string detail,string yes,Action apply){
        var dialog=new Window{Owner=this,Title="Ripple Windows",Width=450,SizeToContent=SizeToContent.Height,ShowInTaskbar=false,
            FontFamily=FontFamily,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=B(surface)};
        var s=Stack();s.Margin=new Thickness(26);s.Children.Add(Text(heading,24));s.Children.Add(Gap(new ScrollViewer{Content=Text(detail,15,sub),MaxHeight=Math.Min(300,SystemParameters.WorkArea.Height*0.45),VerticalScrollBarVisibility=ScrollBarVisibility.Auto},13,25));
        var bar=Stack(true);bar.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=Btn("Cancel",()=>dialog.DialogResult=false);cancel.IsCancel=true;
        bar.Children.Add(cancel);bar.Children.Add(Btn(yes,()=>dialog.DialogResult=true,"",true));s.Children.Add(bar);
        dialog.Content=s;Enter(s);if(dialog.ShowDialog()==true)apply();
    }
}


