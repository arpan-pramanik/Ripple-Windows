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
        var b=Buttons((UIElement)Content).First(x=>AutomationProperties.GetName(x)==label);
        if(!b.IsEnabled)throw new Exception("Button unexpectedly disabled: "+label);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    void RenderPage(string id,int w=1080,int h=740){
        var root=(FrameworkElement)Content;root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
        var b=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);b.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));
        using(var file=File.Create("build/"+id+".png"))png.Save(file);
    }
    static int Tests(){
        File.WriteAllText(@"build\results.txt","");
        var current=typeof(RippleWindows).Assembly.GetName().Version;
        string tag="v"+current.ToString(3);
        string future="v"+new Version(current.Major,current.Minor,current.Build+1)+"-alpha";
        Check(NewerRelease(tag+"\n"+future+"\nv0.0.1")==future,"highest newer release");
        Check(NewerRelease(tag+"\nv0.0.1\nv999.0.0/evil")==null,"ignore old and malformed tags");
        var w=new RippleWindows();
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
        Check(welcomeButtons.Contains("Continue offline") && welcomeButtons.Contains("Sign in with Google"),
              "first launch works without Google setup");
        w.RenderPage("WelcomeFull");
        w.FollowTheme(true);
        w.RenderPage("WelcomeDark",810,525);
        w.FollowTheme(WindowsDark());
        w.account=new AccountState{mode="offline"};
        w.Draw("Overview");w.RenderPage("Compact",800,480);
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
        Check(w.dark==WindowsDark(),"follows Windows app mode on startup");
        w.FollowTheme(false);
        Check(!Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x).Contains("colors")),"no manual theme controls");
        w.RenderPage("Overview");
        w.Click("Appearance");w.RenderPage("Appearance");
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
        w.Click("Repair Windows on");
        Check(!w.repair&&w.system,"separate system and repair choices");
        w.Click("Review changes");w.RenderPage("Review");
        Check(w.page=="Review","review screen");
        Check(w.Plan("apply").Contains("\"protect\":true"),"restore point enabled initially");
        if (!IsAdmin) {
            Check(Buttons((UIElement)w.Content).Any(x=>AutomationProperties.GetName(x)=="Restart as admin"),
                  "review offers Restart as admin when not elevated");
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
        w.changing=w.busy=false;
        w.Draw("Overview");w.RenderPage("DarkOverview");
        w.changing=w.busy=true;w.page="Activity";
        w.Receive("BLOCKED|No restore point was created.");w.Finish(2);
        Check(w.scanned && !w.complete && w.blocked && !w.busy && w.transcript.ToString().Contains("[FAILED]"),"blocked restore point allows review and marks failure");
        w.RenderPage("Blocked");
        try { if (File.Exists(testLogToClean)) File.Delete(testLogToClean); } catch(Exception) { }
        return 0;
    }
}
