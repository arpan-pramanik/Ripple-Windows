using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Text;
partial class RippleWindows {
    static void Check(bool good,string test){
        if(!good)throw new Exception("FAIL "+test);
        File.AppendAllText(@"build\results.txt","PASS "+test+Environment.NewLine);
    }
    static IEnumerable<Button> Buttons(DependencyObject el) {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(el);i++){
            var b=VisualTreeHelper.GetChild(el,i);
            if(b is Button)yield return (Button)b;
            foreach(var sub in Buttons(b))yield return sub;
        }
    }
    void Click(string label){
        var root=(FrameworkElement)Content;
        if(root.ActualWidth<=0){ root.Measure(new Size(1080,740)); root.Arrange(new Rect(0,0,1080,740)); root.UpdateLayout(); }
        var b=Buttons(root).First(x=>AutomationProperties.GetName(x)==label);
        if(!b.IsEnabled)throw new Exception("Button unexpectedly disabled: "+label);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    void RenderPage(string id,int w=1080,int h=740){
        var root=(FrameworkElement)Content;root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
        var b=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);b.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));
        using(var file=File.Create("build/"+id+".png"))png.Save(file);
    }
    static void TestPrerequisites(string future){
        Check(Missing(19045,false,528040,true,true).Count==0,"minimum desktop framework works");
        Check(Missing(22621,true,533319,true,true).SequenceEqual(new[]{Notice.FrameworkArm}),"ARM64 uses Framework 4.8.1");
        Check(Missing(22621,true,533320,true,true).Count==0,"ARM64 release threshold");
        Check(Missing(14393,false,528040,true,false).Count==0,"older Windows can scan without WinGet");
        Check(Missing(10240,false,0,false,false).SequenceEqual(new[]{Notice.Windows}),"old builds need Windows Update");
        var needs=Missing(19045,false,528039,false,false);
        Check(needs.SequenceEqual(new[]{Notice.Framework,Notice.Shell,Notice.WinGet}),"core requirements before optional downloads");
        var w=new RippleWindows();
        w.motion=false;
        w.account=new AccountState{mode="offline",terms=TermsRevision};
        w.waitingForEngine=true;
        w.SyncNotices(needs);w.Draw("Overview");
        w.available=future;w.RefreshUpdateBar();w.SyncNotices(needs);
        w.RenderPage("Prerequisites");
        Func<string,bool> has=label=>Buttons(w.updateBar).Any(b=>AutomationProperties.GetName(b)==label);
        Check(has("Install")&&!has("Update now")&&w.notices.Count==4,"late release waits behind one prerequisite banner");
        w.Click("Dismiss");w.Draw("Apps");
        Check(has("Repair")&&!has("Install")&&!has("Update now"),"dismiss advances exactly one notification across navigation");
        w.Click("Dismiss");w.SyncNotices(needs);w.RefreshUpdateBar();
        w.RenderPage("WinGetMissing",800,480);
        Check(has("Install") && w.notices.Count==2 && w.notices[0]==Notice.WinGet,"dismissed requirements stay deferred");
        w.available=null;w.RefreshUpdateBar();
        w.updating=true;w.setupStatus="Downloading App Installer";w.ReceiveUpdate(future);
        Check(w.notices.SequenceEqual(new[]{Notice.WinGet,Notice.Update}),"queue release discovered during prerequisite download");
        Check(!w.pageScroller.IsEnabled && Buttons(w.updateBar).Any(b=>b.IsEnabled&&AutomationProperties.GetName(b)=="Cancel"),"only banner remains interactive during download");
        w.Click("Cancel");
        Check(stopSignal.WaitOne(0)&&!has("Update now"),"cancel stops setup without showing another banner");
        w.ResetStop();w.updating=false;
        w.setupErrors[Notice.WinGet]="Check your connection.";w.RefreshUpdateBar();
        Check(has("Retry")&&!has("Update now"),"failed install can retry");
        w.SyncNotices(new List<Notice>());w.RefreshUpdateBar();
        Check(has("Update now")&&!has("Install"),"verified setup advances to waiting update");
        w.SyncNotices(needs);w.RefreshUpdateBar();
        Check(has("Update now")&&w.notices[0]==Notice.Update,"visible update keeps its place");
        w.Click("Dismiss");
        Check(has("Install")&&!has("Update now"),"next prerequisite after update dismissal");
        w.SyncNotices(new List<Notice>());w.RefreshUpdateBar();
        Check(w.updateBar.Visibility==Visibility.Collapsed&&w.pageScroller.IsEnabled,"no banner with all tasks handled");
        w.Close();
        foreach(int size in new[]{2,3,4}){
            bool good=true;
            try{CopySetupStream(new MemoryStream(new byte[size]),Stream.Null,3,null);}
            catch(InvalidDataException){good=false;}
            Check(good==(size==3),"check declared installer length "+size);
        }
        string temp=Path.Combine("build","setup-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        string bad=Path.Combine(temp,"test.exe");
        File.WriteAllText(bad,"wrong bytes");
        bool rejected=false;
        try{VerifyFile(bad,Framework48.hash);}catch(InvalidDataException){rejected=true;}
        Check(rejected,"reject altered installer");
        using(var input=new MemoryStream()){
            using(var zip=new System.IO.Compression.ZipArchive(input,System.IO.Compression.ZipArchiveMode.Create,true))
                zip.CreateEntry("../outside.appx");
            input.Position=0;rejected=false;
            try{ExtractFrameworks(input,"x64",temp);}catch(InvalidDataException){rejected=true;}
            Check(rejected && Directory.GetFiles(temp).Length==1,"only the expected dependency names can be extracted");
        }
        File.Delete(bad);Directory.Delete(temp);
    }
    static void TestUpdater(string next) {
        string folder=Path.GetFullPath(Path.Combine("build","portable-"+Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(folder);
        string exe=Path.Combine(folder,"RippleWindows.exe");
        string sentinel=Path.Combine(folder,"keep.txt");
        File.WriteAllText(exe,"old");
        File.WriteAllText(sentinel,"personal");
        string expected=Digest(sentinel);
        using(var data=new MemoryStream()){
            using(var zip=new System.IO.Compression.ZipArchive(data,System.IO.Compression.ZipArchiveMode.Create,true)){
                foreach(string item in new[]{"RippleWindows.exe","Roboto-Regular.ttf","Roboto-Medium.ttf","Roboto-LICENSE.txt"})
                    using(var output=zip.CreateEntry(item).Open()){
                        var bytes=Encoding.ASCII.GetBytes("personal");
                        output.Write(bytes,0,bytes.Length);
                    }
            }
            bool rejected=false;
            data.Position=0;
            try {ReplacePortable(data,folder,new string('0',64));} catch(InvalidDataException){rejected=true;}
            Check(rejected && File.ReadAllText(exe)=="old","incorrect payload leaves portable app intact");
            data.Position=0;
            ReplacePortable(data,folder,expected);
            Check(Digest(exe)==expected && File.ReadAllText(sentinel)=="personal","portable install preserves unrelated files");
            File.WriteAllText(exe,"old");
            using(var held=new FileStream(exe,FileMode.Open,FileAccess.Read,FileShare.None)){
                data.Position=0;
                File.WriteAllText(Path.Combine(folder,"Roboto-Regular.ttf"),"original");
                bool failed=false;
                try{ReplacePortable(data,folder,expected);}catch(IOException){failed=true;}
                Check(failed && File.ReadAllText(Path.Combine(folder,"Roboto-Regular.ttf"))=="original","locked executable rolls back portable files");
            }
        }
        File.WriteAllLines(Path.Combine(folder,"update.txt"),new[]{next,expected,expected,expected,Convert.ToBase64String(new byte[384])});
        bool invalid=false;
        try {ReadRecord(folder,next);}catch(InvalidDataException){invalid=true;}
        Check(invalid,"reject unsigned updates");
        Check(AssetName("v1.2.3",true)=="RippleWindows-1.2.3.msi" && AssetName("v1.2.3",false)=="RippleWindows-1.2.3-portable.zip","choose correct update package");
    }

    static void TestLibrary(){
        var w=new RippleWindows();
        w.motion=false;w.account=new AccountState{mode="offline",terms=TermsRevision};
        var catalog=OpenCatalog.Items;
        Check(catalog.Length>=80&&catalog.Select(x=>x[3]).Distinct().Count()==catalog.Length,"distinct open-source choices");
        Check(catalog.All(x=>x.Length==7&&x.All(v=>v.Length>0)&&Uri.IsWellFormedUriString("https://"+x[5],UriKind.Absolute)
            &&packages.Count(p=>p[2]==x[3])==1&&WingetArgs(x[3]).Contains("--exact")),"all project sites and package references");
        Check(catalog.Any(x=>Matches(x[1],"Windows Media Player")&&x[2]=="VLC")&&
            catalog.Any(x=>Matches(x[1],"Microsoft Office")&&x[2]=="LibreOffice"),"media and Office replacements");
        w.Draw("Alternatives");w.RenderPage("Alternatives",1080,695);
        foreach(int width in new[]{1080,800}){
            if(width==800)w.RenderPage("AlternativesSmall",width,480);
            var root=(FrameworkElement)w.Content;
            var buttons=Buttons(root).ToList();
            var sites=buttons.Where(b=>AutomationProperties.GetName(b).EndsWith(" website")).ToList();
            var installs=buttons.Where(b=>AutomationProperties.GetName(b)=="Install").ToList();
            Check(sites.Count==20 && installs.Count==sites.Count && sites.All(b=>b.Width==36&&b.ToolTip!=null),"website icon for each alternative at "+width);
            var install=installs.First();
            var site=sites.First();
            var a=site.TranslatePoint(new Point(0,0),root);
            var bpos=install.TranslatePoint(new Point(0,0),root);
            Check(Math.Abs(a.Y-bpos.Y)<1 && a.X+site.ActualWidth<bpos.X &&
                Math.Abs(bpos.X+install.ActualWidth-(width-36))<=1,"align website and install actions at "+width);
            var content=(FrameworkElement)w.pageScroller.Content;
            Check(Math.Abs(content.ActualWidth-(width-224-40))<=1,"equal page margins at "+width);
            w.pageScroller.ScrollToEnd();root.UpdateLayout();
            Check(w.pageScroller.VerticalOffset>0 && Math.Abs(w.pageScroller.VerticalOffset-w.pageScroller.ScrollableHeight)<1,"scroll to last result at "+width);
            w.pageScroller.ScrollToTop();root.UpdateLayout();
        }
        w.FollowTheme(true);w.Draw("Alternatives");w.RenderPage("AlternativesDark",1080,695);
        w.FollowTheme(false);w.Draw("Alternatives");
        w.Click("Show more");w.RenderPage("AlternativesMore");
        Check(Buttons((UIElement)w.Content).Count(b=>AutomationProperties.GetName(b)=="Install")==40,"show another page of alternatives");
        w.Click("Office");w.RenderPage("Office");
        Check(Buttons((UIElement)w.Content).Count(b=>AutomationProperties.GetName(b)=="Install")==catalog.Count(c=>c[0]=="Office"),"filter by category");
        w.Click("Uninstall");w.RenderPage("UninstallLoading");
        Check(w.page=="Uninstall","uninstaller has a dedicated page");
        w.CheckRailHighlights();
        w.ToggleRail();
        w.RenderPage("UninstallCollapsed");
        w.CheckRailHighlights();
        w.ToggleRail();
        var mock=new List<DesktopApp>{
            new DesktopApp{id="A",name="Sample browser",scope="All users",version="3.4.1",publisher="Example"},
            new DesktopApp{id="B",name="Sample editor",scope="This account",version="2.0",publisher="Example"}};
        var results=Stack();w.ProgramList(results,mock);w.Content=results;w.RenderPage("ProgramList",800,480);
        w.Click("This account");w.RenderPage("OneProgram",800,480);
        Check(w.programGroup=="This account"&&!mock[0].Same(mock[1]),"user program filter and identity check");
        Check(RemoveArguments("Example App").Contains("--name \"Example App\" --exact")&&RemoveArguments("Example App").Contains("--interactive"),"exact interactive uninstall");
        foreach(string bad in new[]{"","--all","/help","x\" --force","line\nbreak","C:\\app.exe"}){
            bool refused=false;
            try{RemoveArguments(bad);}catch(InvalidDataException){refused=true;}
            Check(refused,"reject unsafe program identifiers");
        }
        Check(InstalledPrograms().All(x=>!String.IsNullOrWhiteSpace(x.name)&&!x.name.StartsWith("Ripple Windows",StringComparison.OrdinalIgnoreCase)),"read-only desktop app inventory excludes self");
        foreach(string name in w.navNames){
            var filled=(Grid)w.RailIcon(name,w.primary,true,true);
            Check(GetIconGeometry(name)!=null&&filledRail.ContainsKey(name)&&filled.Children.Count==2&&filled.Children[1].Opacity==1&&filled.Children[0].Opacity==0,"selected icon with reduced motion "+name);
        }
        w.motion=true;
        var moving=(Grid)w.RailIcon("Apps",w.primary,true,true);
        Check(((FrameworkElement)moving.Children[1]).HasAnimatedProperties,"navigation icon animates on selection");
    }
    static void TestTools(){
        var t=new RippleWindows();
        t.motion=false;
        Check(choices.Length>=38 && choices.Select(x=>x[0]).Distinct().Count()==choices.Length,"unique settings");
        t.Draw("Tune");t.RenderPage("Tune");
        t.Click("Choose Show file extensions off");
        Check(t.picks.Contains("extensions") && t.Plan("apply").Contains("extensions") && !t.Plan("repair").Contains("extensions"),"settings go only to the reviewed maintenance plan");
        t.Draw("Get apps");t.RenderPage("Software");
        t.Click("Install 7-Zip off");
        Check(t.installs.Contains("7zip.7zip") && WingetArgs("7zip.7zip").Contains("--exact"),"catalog selection");
        bool rejected=false;
        try {WingetArgs("7zip.7zip --force");}catch(InvalidDataException){rejected=true;}
        Check(rejected,"reject unknown software");
        t.hide[0]=true;
        string json=t.ExportPlan(false);
        t.picks.Clear();t.installs.Clear();t.hide[0]=false;
        t.user=t.prefetch=t.system=true;
        t.ImportPlan(json);
        Check(t.hide[0]&&t.picks.Contains("extensions")&&t.installs.Count==1&&!t.system&&!t.user&&!t.prefetch,"profile round trip clears pending cleanup");
        rejected=false;
        try{t.ImportPlan(json.Replace("extensions","custom"));}catch(InvalidDataException){rejected=true;}
        Check(rejected&&t.ExportPlan(false)==json,"unknown settings leave the previous plan intact");
        t.Receive("APP|Recheck|Example|Remove");
        Check(!t.apps.Last().chosen,"scanning after profile import does not select removals");
        t.Draw("Profiles");t.RenderPage("Profiles");
        Check(ParsePlans("abc 381b4222-f694-41f0-9685-ff5bb260df2e (Balanced) *\ninvalid").Single()[2]=="*","active power scheme");
        for(int i=0;i<components.Length;i++){
            t.componentState[components[i][2]]=i%2==0?"Installed":"Disabled";
            Check(FixedJob(20+i*2).Contains(components[i][2]) && FixedJob(21+i*2).Contains(components[i][0]=="Feature"?"-NoRestart":"Remove-WindowsCapability"),"bounded feature action "+i);
        }
        Check(DownloadArgs("7zip.7zip",@"D:\Offline Apps").Contains("\"D:\\Offline Apps\""),"offline installer folder with spaces");
        Check(DriverFolder(@"C:\store\audio\sound.inf",@"C:\store")==@"C:\store\audio","driver package location");
        rejected=false;
        try{DriverFolder(@"C:\store\..\other\sound.inf",@"C:\store");}catch(InvalidDataException){rejected=true;}
        Check(rejected,"driver copies stay in the driver store");
        t.profileLoaded=false;
        t.Receive("APP|Example|Calculator|Optional");
        Check(!t.apps.Last().chosen,"extra apps are opt-in");
        t.Draw("Components");t.RenderPage("Components");
        t.setupLocale="en-IN";t.setupEdition="Windows 11 Pro & test";t.setupName="DESK-1";
        t.Draw("Setup media");t.RenderPage("Setup");
        t.Click("Installation media");t.RenderPage("Media");
        string xml=t.Answer().ToString();
        Check(xml.Contains("DESK-1")&&xml.Contains("en-IN")&&xml.Contains("Pro &amp; test")&&!xml.Contains("DiskConfiguration")&&!xml.Contains("Password"),"answer file escapes image names and leaves disks and accounts alone");
        t.disableExpress=t.skipRegistration=true;t.setupSystemLocale="fr-FR";
        xml=t.Answer().ToString();
        Check(xml.Contains("<SystemLocale>fr-FR") && xml.Contains("<ProtectYourPC>3") && xml.Contains("<HideOEMRegistrationScreen>true"),"optional setup defaults");
        t.setupName="bad/name";rejected=false;
        try{t.Answer();}catch(ArgumentException){rejected=true;}
        Check(rejected,"invalid computer name rejected");
        string source=Path.GetFullPath(Path.Combine("build","fixture-"+Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(source);Directory.CreateDirectory(source+@"\nested");
        File.WriteAllText(source+@"\nested\sample.txt","data");
        rejected=false;
        try{CheckFolder(source,source+@"\nested");}catch(IOException){rejected=true;}
        Check(rejected,"reject recursive media copy");
        var transaction=new MediaCopy();
        string temp=source+"-cancel";
        transaction.Tree(source,temp);
        File.WriteAllText(Path.Combine(temp,"unrelated.txt"),"keep");
        transaction.Rollback(x=>{});
        Check(!Directory.Exists(Path.Combine(temp,"nested"))&&File.Exists(Path.Combine(temp,"unrelated.txt")),"media rollback keeps unrelated files");
        string target=source+"-media";
        Directory.CreateDirectory(target);
        t.setupName="TEST-PC";
        string media=StageMedia(source,target,source+@"\nested",source+@"\nested",json,t.Answer(),false,false,x=>{});
        Check(File.ReadAllText(Path.Combine(media,"Autounattend.xml")).Contains("TEST-PC") &&
            File.Exists(Path.Combine(media,@"$WinPEDriver$\sample.txt")) && File.Exists(Path.Combine(media,@"Extras\sample.txt")) &&
            File.ReadAllText(Path.Combine(media,@"Ripple\My settings.ripple"))==json &&
            Directory.GetFiles(Path.Combine(media,"Ripple")).Length==5 && !File.Exists(Path.Combine(source,"Autounattend.xml")),
            "setup folder includes only the requested extras and portable files");
        new MediaCopy().Tree(source,source+"-output");
        rejected=false;
        try{new MediaCopy().Tree(source,source+"-output");}catch(IOException){rejected=true;}
        Check(rejected && File.ReadAllText(source+"-output"+@"\nested\sample.txt")=="data" && File.Exists(source+@"\nested\sample.txt"),"copy media without replacing files");
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out int data,int size);
    void CheckRailHighlights(){
        for(int i=0;i<railNavButtons.Count;i++){
            var row=railNavButtons[i];
            var label=railLabels[i];
            var shape=(Border)row.Template.FindName("indicator",row);
            double width=shape.ActualWidth,height=shape.ActualHeight;
            double right=label.TranslatePoint(new Point(label.ActualWidth,0),shape).X;
            bool fits=railCollapsed ? width==32 && height==32 :
                width<row.ActualWidth && Math.Abs(width-right-16)<1;
            var center=shape.TranslatePoint(new Point(16,height/2),row);
            Check(fits && shape.CornerRadius.Equals(new CornerRadius(9)) &&
                ((Border)row.Template.FindName("hover",row)).CornerRadius.Equals(shape.CornerRadius) &&
                ((Border)row.Template.FindName("press",row)).CornerRadius.Equals(shape.CornerRadius) &&
                Math.Abs(center.X-16)<1 && Math.Abs(center.Y-row.ActualHeight/2)<1,
                row.ToolTip+" highlight at "+width+" x "+height);
        }
    }
    static void CheckTitleAndLayout(){
        var app=new RippleWindows();
        app.motion=false;
        var handle=new System.Windows.Interop.WindowInteropHelper(app).EnsureHandle();
        foreach(bool night in new[]{true,false}){
            app.FollowTheme(night);
            app.scanned=true;
            app.railCollapsed=false;
            app.Draw("Appearance");
            app.RenderPage(night?"CoffeeDark":"CoffeeLight",800,480);
            var workspace=(FrameworkElement)app.Content;
            var support=Buttons(workspace).Single(b=>AutomationProperties.GetName(b)=="Buy me a coffee");
            var position=support.TranslatePoint(new Point(),workspace);
            Check(support.Background is ImageBrush && position.Y<24 &&
                Math.Abs(position.X+support.ActualWidth-780)<1,"coffee badge at top right in "+(night?"dark":"light")+" mode");
            bool applied=app.TintCaption(app);
            if(!SystemParameters.HighContrast&&Environment.OSVersion.Version.Build>=22000)
                Check(applied,night?"Windows accepted the dark title bar":"Windows accepted the light title bar");
            int caption;
            if(!SystemParameters.HighContrast && DwmGetWindowAttribute(handle,35,out caption,4)==0){
                Check(caption==ColorRef(B(app.bg)),night?"dark window caption matches page":"light window caption matches page");
            }
        }
        app.account=new AccountState{mode="offline",terms=TermsRevision};
        app.Draw("Overview");
        app.RenderPage("Sidebar",1080,740);
        app.CheckRailHighlights();
        var rows=app.railNavButtons;
        var scroller=app.railScroller;
        double regular=rows[0].ActualHeight;
        Check(regular>=30 && scroller.ScrollableHeight<1,"sidebar fits at normal window height");
        for(int i=1;i<rows.Count;i++){
            double gap=rows[i].TranslatePoint(new Point(),scroller).Y-
                rows[i-1].TranslatePoint(new Point(0,rows[i-1].ActualHeight),scroller).Y;
            Check(i==6 || i==12 ? gap>=30 : Math.Abs(gap-2)<1,"sidebar gap before "+rows[i].ToolTip);
        }
        app.RenderPage("SidebarTall",1400,980);
        app.CheckRailHighlights();
        app.ToggleRail();
        app.RenderPage("SidebarTallCollapsed",1400,980);
        app.CheckRailHighlights();
        app.ToggleRail();
        Check(rows[0].ActualHeight>regular && rows[0].ActualHeight<=40,"tall windows give the sidebar more room");
        app.RenderPage("SidebarLaptop",1080,695);
        app.CheckRailHighlights();
        Check(scroller.ScrollableHeight<1,"sidebar fits a laptop window");
        app.RenderPage("SidebarShort",800,480);
        scroller.ScrollToEnd();
        ((FrameworkElement)app.Content).UpdateLayout();
        var last=rows.Last();
        Check(scroller.VerticalOffset>0 && last.TranslatePoint(new Point(0,last.ActualHeight),scroller).Y<=scroller.ActualHeight+1,
            "last sidebar item can scroll above the footer");
        var log=new StringBuilder();
        foreach(string name in new[]{"Overview","Tune","Get apps","Activity","Profiles"}){
            var watch=System.Diagnostics.Stopwatch.StartNew();
            app.Draw(name);
            var root=(FrameworkElement)app.Content;
            root.Measure(new Size(1100,796));root.Arrange(new Rect(0,0,1100,796));root.UpdateLayout();
            log.AppendLine(name+" layout (ms) "+watch.ElapsedMilliseconds);
        }
        File.WriteAllText(@"build\layout-times.txt",log.ToString());
        app.Close();
    }
    static int Tests(){
        File.WriteAllText(@"build\results.txt","");
        var current=typeof(RippleWindows).Assembly.GetName().Version;
        string tag="v"+current.ToString(3);
        string future="v"+new Version(current.Major,current.Minor,current.Build+1);
        Check(Resource("project-license")==File.ReadAllText("LICENSE")&&Resource("project-license").Contains("Apache License"),"include Apache 2.0 in both builds");
        Check(NewerRelease("v2.9.0\nv2.10.0\nv9.0.0-beta")=="v2.10.0","compare version numbers");
        Check(NewerRelease(future.Substring(1))==future.Substring(1)&&AssetName("1.2.3",true)==AssetName("v1.2.3",true),"with or without v");
        foreach(string bad in new[]{future+"-alpha",future+"-beta.1",future+"-rc",future+"/bad","01.2.3","1.2.3.4"}){
            bool blocked=false;
            try{AssetName(bad,false);}catch(InvalidDataException){blocked=true;}
            Check(ReleaseNumber(bad)==null&&blocked,"reject invalid package version "+bad);
        }
        Check(NewerRelease(tag+"\n"+future+"\nv0.0.1")==future,"highest newer release");
        Check(NewerRelease(tag+"\nv0.0.1\nv999.0.0/evil")==null,"ignore old and malformed tags");
        var stopping=new RippleWindows();
        stopping.motion=false;stopping.busy=stopping.changing=stopping.repairing=true;
        stopping.Draw("Repair");stopping.RenderPage("RepairRunning");
        stopping.Click("Cancel");
        Check(stopSignal.WaitOne(0),"cancel signals both processes");
        stopping.gotDone=true;stopping.Finish(0);
        Check(!stopping.restartPending&&!stopping.repairing&&!stopping.busy&&stopping.cancelled,"cancelled repair cannot start a countdown");
        var stopLines=new List<string>();
        int stoppedCode=Execute(stopping.Plan("scan"),stopLines.Add);
        Check(stoppedCode==3 && stopLines.Any(x=>x.StartsWith("CANCELLED|")) && !stopLines.Any(x=>x.StartsWith("DONE|")),"read-only scan stops through the engine");
        stopping.ResetStop();
        Check(!stopSignal.WaitOne(0),"next run clears cancellation");
        TestLibrary();
        TestTools();
        TestPrerequisites(future);
        TestUpdater(future);
        var w=new RippleWindows();
        Check(w.paletteName=="sakura" && w.themeMode=="light" && !w.dark,"defaults to sakura light look");
        Check(AllowedJobs(w.Plan("scan")).Count==0 && AllowedJobs(w.Plan("restore")).Count==0,"account work stays local");
        Check(AllowedJobs(w.Plan("apply")).SequenceEqual(new[]{1,2}) && AllowedJobs(w.Plan("repair")).SequenceEqual(new[]{5}),"system requests match the reviewed plan");
        bool rejected=false;
        try { FixedJob(6); } catch(InvalidDataException){rejected=true;}
        Check(rejected,"unknown system request rejected");
        foreach(int op in new[]{1,2,3,4,5}){
            string command=FixedJob(op);
            Check(op==1 ? command=="New-VerifiedPoint" : op==5 ? command=="Invoke-RepairOnly" :
                command.Contains("$SkipRepair=$true") && command.EndsWith("Invoke-SystemStageDirect"),
                "fixed maintenance action "+op);
        }
        Check(OpenSession(),"separate worker connection");
        try {
            var messages=new List<string>();
            Check(AskWorker(3,messages.Add)==0 && messages.Single()=="LOG|Simulated task 3","verified worker returns simulated output");
            messages.Clear();
            string client=Resource("engine").Split(new[]{"$script:outcome = 'Incomplete'"},StringSplitOptions.None)[0]+"\r\nInvoke-RippleMaintenance 1\r\nexit 0";
            Check(RunPowerShell(client,messages.Add,false,AllowedJobs(w.Plan("checkpoint")))==0 && messages.Contains("LOG|Simulated task 1"),"account runner forwards approved request");
            messages.Clear();
            Check(RunPowerShell(client,messages.Add,false,AllowedJobs(w.Plan("scan")))!=0 && !messages.Contains("LOG|Simulated task 1"),"scan cannot forward admin requests");
        } finally { EndSession(); }
        Check(AskWorker(1,m=>{})!=0,"missing worker fails closed");
        Check(PublicTags("[{\"tag_name\":\"v9.0.0\",\"prerelease\":true},{\"tag_name\":\"v8.0.0\",\"draft\":true},{\"tag_name\":\""+future+"\"}]")==future,"ignore unpublished and preview releases");
        string urlPrefix="https://github.com/"+Repo+"/releases/tag/";
        Check(LatestRedirect(urlPrefix+future)==future&&LatestRedirect(urlPrefix+future+"-beta")==null&&
            LatestRedirect("https://example.com/"+future)==null,"public latest release fallback");
        w.motion=false;
        string verifier=GoogleAuthService.CreateVerifier();
        string challenge=GoogleAuthService.CreateChallenge(verifier);
        string state=GoogleAuthService.CreateState();
        string url=GoogleAuthService.BuildAuthUrl("test-client","http://127.0.0.1:43210/",challenge,state);
        Check(verifier.Length>=43 && challenge.Length==43 && !challenge.Contains("=") &&
            url.Contains("code_challenge_method=S256") && url.Contains(Uri.EscapeDataString("test-client")) &&
            url.Contains("scope=openid%20email%20profile") && url.Contains("state="+Uri.EscapeDataString(state)),
            "OAuth PKCE URL and state generation");
        w.account=new AccountState();
        w.FollowTheme(false);
        w.Draw("Welcome");
        w.RenderPage("Welcome",800,480);
        var welcomeButtons=Buttons((UIElement)w.Content).Select(x=>AutomationProperties.GetName(x)).ToList();
        Check(!welcomeButtons.Contains("Continue offline")&&welcomeButtons.Contains("Settings")&&welcomeButtons.Contains("Sign in with Google"),"login puts offline access in Settings");
        w.Click("Settings");w.RenderPage("WelcomeSettings");
        var options=Buttons((UIElement)w.Content).Select(x=>AutomationProperties.GetName(x)).ToArray();
        Check(options.Contains("Continue offline")&&options.Contains("Sign in with Google")&&options.Contains("Dark"),"settings shows both login options and theme");
        Func<bool> entryEnabled=()=>Buttons((UIElement)w.Content).Where(b=>new[]{"Continue offline","Sign in with Google"}.Contains(AutomationProperties.GetName(b))).All(b=>b.IsEnabled);
        Check(w.termsChoice.IsChecked==false&&!entryEnabled()&&!w.HasConsent(),"terms are opt-in before entry");
        w.StartSignIn();w.ContinueOffline();
        Check(!w.authBusy&&!w.started&&!w.account.HasDecided,"unchecked terms block both entry paths");
        w.termsChoice.IsChecked=true;
        Check(entryEnabled()&&w.accepted,"agreement enables both buttons");
        w.termsChoice.IsChecked=false;
        Check(!entryEnabled()&&!w.accepted,"withdrawing the tick blocks entry");
        w.account=new AccountState{mode="offline",terms="older"};
        Check(!w.HasConsent(),"changed terms require consent again");
        w.account.terms=TermsRevision;
        w.account=GoogleAuthService.DecodeAccount(GoogleAuthService.EncodeAccount(w.account));
        Check(w.HasConsent(),"agreement revision survives profile reload");
        w.account=new AccountState();
        Check(GoogleAuthService.DecodeAccount("{\"mode\":\"offline\",\"terms\":\""+TermsRevision+"\"}").terms=="","legacy plaintext cannot confirm the current terms");
        Check(LogFolderCandidates().All(x=>x.EndsWith(@"Ripple Windows\Logs")),"log locations use the app name");
        w.Click("Back");w.RenderPage("WelcomeFull");
        w.FollowTheme(true);
        w.RenderPage("WelcomeDark",810,525);
        w.FollowTheme(WindowsDark());
        w.account=new AccountState{mode="offline"};
        w.railCollapsed=true;w.railPinned=true;
        w.Draw("Overview");w.RenderPage("CompactRail",800,480);
        w.CheckRailHighlights();
        var keptMain=w.mainColumn;
        Check(w.railBorder.Width==64 && w.railNavButtons.All(b=>b.Width==32) && w.railFootCollapsed.Visibility==Visibility.Visible,"collapsed rail geometry and icons aligned");
        w.ToggleRail();
        Check(ReferenceEquals(w.mainColumn,keptMain) && w.railBorder.Width==224 && w.railNavButtons.All(b=>b.Width==192) && w.railFootExpanded.Visibility==Visibility.Visible,"rail expands in place without rebuilding page");
        w.railPinned=false;
        w.Draw("Overview");w.RenderPage("Compact",800,480);
        var compactAdmin=Buttons((UIElement)w.Content).First(x=>AutomationProperties.GetName(x)=="Allow admin access");
        Check(compactAdmin.ActualWidth>=((FrameworkElement)compactAdmin.Content).DesiredSize.Width+compactAdmin.Padding.Left+compactAdmin.Padding.Right-1,"admin action fits with expanded sidebar");
        Check(Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Sign in"),"offline sidebar sign-in button");
        int code=Execute(w.Plan("scan"),w.Receive);
        File.WriteAllText(@"build\scan.log",w.transcript.ToString());
        Check(w.gotDone&&code==0&&w.error=="","read-only scan, no UAC");
        Check(!String.IsNullOrEmpty(w.logPath) && File.Exists(w.logPath),"run log file created on scan");
        string logContent=File.ReadAllText(w.logPath);
        Check(logContent.StartsWith("====") && logContent.Contains("Mode         : scan") &&
              logContent.Contains("Outcome      : Scan complete") &&
              System.Text.RegularExpressions.Regex.IsMatch(logContent,@"\[\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3}\] \[(STAGE|INFO)\]"),
              "log has header, timestamps, and completion footer");
        Check(LogFolderCandidates().Contains(Path.GetDirectoryName(w.logPath),StringComparer.OrdinalIgnoreCase),
              "log saved on Windows drive or fallback");
        string testLogToClean=w.logPath;
        w.Finish(code);
        Check(w.scanned&&w.windowsBuild>=10240,"received scan and Windows build");
        Check(!w.apps.Any(x=>x.Used&&x.chosen),"used apps default to kept");
        Check(!w.hide.Any(x=>x),"appearance defaults unchanged");
        w.SetThemeMode("system");
        Check(w.dark==WindowsDark(),"system mode follows Windows app mode");
        w.SetThemeMode("light");
        w.SetPalette("sakura");
        w.available=future;
        w.RefreshUpdateBar();
        w.RenderPage("UpdateAvailable");
        Check(Buttons((UIElement)w.Content).Any(b=>AutomationProperties.GetName(b)=="Update now"),"update banner action");
        w.busy=true;w.RefreshUpdateBar();
        Check(!Buttons((UIElement)w.Content).First(b=>AutomationProperties.GetName(b)=="Update now").IsEnabled,"busy blocks updates");
        w.busy=false;w.available=null;w.Draw("Overview");
        w.RenderPage("Overview");
        w.Click("Appearance");w.RenderPage("Appearance");
        Check(Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Sakura") &&
              Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Mint") &&
              Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Mono") &&
              Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Light") &&
              Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Dark") &&
              Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="System"),"look palette and mode options exist");
        w.Click("Mint");w.RenderPage("MintAppearance");
        Check(w.paletteName=="mint","switches palette to mint");
        w.Click("Mono");w.Click("Dark");w.RenderPage("MonoDark");
        Check(w.paletteName=="mono" && w.dark,"switches palette to mono dark");
        w.Click("Sakura");w.Click("Light");
        w.Click("Disable Transparency off");
        Check(w.hide[0]&&w.Plan("apply").Contains("\"visuals\":[1]"),"appearance switch changes plan");
        w.Click("Apps");w.RenderPage("Apps");
        w.Click("Cleanup");w.RenderPage("Cleanup");
        Check(!w.prefetch,"keep launch cache by default");
        w.Click("Prefetch traces off");
        Check(w.prefetch,"prefetch opt in");
        w.Click("Prefetch traces on");
        Check(!w.prefetch,"prefetch opt out");
        w.Click("Windows");w.RenderPage("Windows");
        w.Click("Repair Windows");w.RenderPage("Repair");
        Check(w.page=="Repair" && !Buttons((UIElement)w.Content).Any(b=>AutomationProperties.GetName(b)=="Apps" || AutomationProperties.GetName(b)=="Review changes"),"standalone repair screen");
        string only=w.Plan("repair");
        Check(only.Contains("\"repair\":true") && !only.Contains("apps") && !only.Contains("visuals") && !only.Contains("tune") && w.Plan("apply").Contains("\"repair\":false"),"exclusive repair payload");
        Check(RepairSucceeded(0,true,"",0) && !RepairSucceeded(2,true,"",0) && !RepairSucceeded(0,false,"",0) && !RepairSucceeded(0,true,"",1) && !RepairSucceeded(0,true,"error",0),"restart only on clean completion");
        Check(!HasRestarted("boot1","boot1") && HasRestarted("boot1","boot2"),"restart reminder follows boot session");
        var r=new RippleWindows();
        r.repairing=r.busy=r.changing=true;r.gotDone=true;r.issues=1;
        r.Finish(2);
        Check(!r.restartPending && r.restartTimer==null,"warning prevents restart");
        r.repairing=r.busy=r.changing=true;r.gotDone=true;r.issues=0;r.error="";
        r.Finish(0);
        Check(r.restartPending && r.restartSeconds==60 && r.restartTimer.IsEnabled,"clean repair starts countdown");
        r.TickRestart();r.PauseRestart();r.TickRestart();
        Check(r.restartSeconds==59 && !r.restartTimer.IsEnabled && r.restartPending,"restart later pauses timer and keeps cleanup locked");
        r.restartTimer.Start();r.restartSeconds=1;r.TickRestart();
        Check(!r.restartTimer.IsEnabled && r.restartMessage!=null,"countdown requests restart once without running shutdown in tests");
        w.restartPending=true;
        w.Draw("Apps");w.RenderPage("Reboot");
        Check(w.page=="Repair" && !Buttons((UIElement)w.Content).Any(b=>AutomationProperties.GetName(b)=="Back"),"restart blocks cleanup");
        w.restartPending=false;w.Draw("Windows");w.RenderPage("Windows");
        w.Click("Review changes");w.RenderPage("Review");
        Check(w.page=="Review","review screen");
        Check(w.Plan("apply").Contains("\"protect\":true"),"restore point enabled initially");
        if (!AdminReady) {
            Check(Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Allow admin access"),
                  "review offers Allow admin access when not elevated");
        }
        w.Click("Create a Windows restore point on");
        Check(w.Plan("apply").Contains("\"protect\":false"),"restore point choice sent to engine");
        w.Click("Restore");w.RenderPage("Restore");
        Check(Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Open wizard"),"dedicated recovery page");
        w.Click("Activity");w.RenderPage("Activity");
        Check(w.transcript.ToString().Contains("[DONE] Completed"),"activity transcript marks completion");
        Check(Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Open log") &&
              Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Open log folder"),
              "activity page exposes log file and folder");
        w.account=new AccountState{mode="google",name="Arpan",email="arpan@example.com"};
        string stored=GoogleAuthService.EncodeAccount(w.account);
        Check(!stored.Contains(w.account.email) && GoogleAuthService.DecodeAccount(stored).email==w.account.email,
              "new profiles are protected for this Windows user");
        Check(GoogleAuthService.DecodeAccount("{\"mode\":\"offline\"}").mode=="offline","read older offline profiles");
        Check(!url.Contains("access_type=offline"),"no Google refresh token requested");
        string request=w.Plan("scan");
        Check(w.account.LogLabel=="Google" && !request.Contains(w.account.email) && !request.Contains(w.account.name),
              "run plans omit the Google profile");
        w.Draw("Overview");w.RenderPage("Compact",800,480);
        Check(Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Sign out"),"signed-in sidebar sign-out button");
        w.RenderPage("SignedIn");
        w.account=new AccountState{mode="offline"};
        w.Draw("Activity");
        w.FollowTheme(true);w.RenderPage("Dark",810,525);
        Check(w.dark && w.page=="Activity" && w.hide[0],"theme updates preserve page and user choices");
        w.Draw("Overview");w.RenderPage("Small",810,525);
        w.changing=true;w.busy=true;w.Draw("Activity");
        w.Receive("LOG|Starting DISM.exe");w.Receive("LOG|[==== 42.5%      ]");
        Check(w.percent==42,"live repair output");
        w.RenderPage("Progress");
        Check(w.track.Width>250 && w.track.Width<410,"progress bar follows layout");
        Check(w.activeProgress!=null && !w.activeProgress.IsRenderHooked,"progress loop suspends when reduced motion is enabled");
        double s0,e0,s1,e1,s2,e2;
        LinearProgressBar.ComputeIndeterminateSpan(0.24,out s0,out e0);
        LinearProgressBar.ComputeIndeterminateSpan(0.76,out s1,out e1);
        LinearProgressBar.ComputeIndeterminateSpan(0.95,out s2,out e2);
        Check(s0==0 && e0>0.55 && e1==1.0 && s1>0.65 && s2==1.0 && e2==1.0,"loading bar expands forward and contracts at right end");
        w.activeProgress.ForceSample(0.28,-1);
        w.RenderPage("ProgressIndeterminate");
        w.activeProgress.ForceSample(0.78,-1);
        w.RenderPage("LoadingContracting");
        w.activeProgress.ForceSample(0,42);
        w.FollowTheme(false);w.RenderPage("ProgressLight");
        w.FollowTheme(true);
        // Verify theme change preserves active page, scroll, and selections without replaying entrance.
        w.Draw("Appearance");
        w.SetPalette("mint");
        Check(w.page=="Appearance" && w.paletteName=="mint" && w.hide[0],"theme change preserves page and choices");
        w.SetPalette("sakura");
        w.changing=w.busy=false;
        w.Draw("Overview");w.RenderPage("DarkOverview");
        w.changing=w.busy=true;w.page="Activity";
        w.Receive("BLOCKED|No restore point was created.");w.Finish(2);
        Check(w.scanned && !w.complete && w.blocked && !w.busy && w.transcript.ToString().Contains("[FAILED]"),"blocked restore point allows review and marks failure");
        w.RenderPage("Blocked");
        CheckTitleAndLayout();
        // Reset persisted test look back to Sakura + Light.
        w.SetPalette("sakura");w.SetThemeMode("light");
        try { if (File.Exists(testLogToClean)) File.Delete(testLogToClean); } catch(Exception) { }
        return 0;
    }
}
