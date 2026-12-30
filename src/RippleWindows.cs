using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Principal;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Interop;
using Microsoft.Win32;

[assembly:AssemblyTitle("Ripple Windows")]
[assembly:AssemblyCompany("Arpan Pramanik")]
[assembly:AssemblyVersion("1.0.0.0")]
[assembly:AssemblyFileVersion("1.0.0.0")]
[assembly:AssemblyInformationalVersion("1.0.0")]

partial class RippleWindows : Window {
    class AppItem {
        public string id,name,state;
        public bool chosen;
        public bool Used { get {return state=="Ask" || state=="Running";} }
    }
    readonly List<AppItem> apps = new List<AppItem>();
    readonly bool[] hide = new bool[8];
    readonly StringBuilder transcript = new StringBuilder();
    bool user=true,system=true,prefetch=false,tune=true;
    bool busy,scanned,changing,complete,dark,restore,needsScan,profileLoaded;
    bool protect=true,blocked,checkpoint;
    bool authBusy,railCollapsed,railPinned;
    int issues,windowsBuild,preferenceCount,percent=-1;
    long files,bytes;
    string stage="",logPath="",error="",page="Overview",authStatus="",authError="";
    AccountState account = new AccountState();
    readonly GoogleAuthService authService = new GoogleAuthService();
    string[] navNames={"Overview","Appearance","Apps","Cleanup","Windows","Activity","Restore","Tune","Get apps","Components","Profiles","Setup media","Alternatives","Uninstall"};
    string[] navIcons={"\uE80F","\uE790","\uE71D","\uE74D","\uE770","\uE81C","\uE7A7","\uE9E9","\uE896","\uE74C","\uE77B","\uE7F1","Alternatives","Uninstall"};
    TextBox consoleBox;
    TextBlock stageLabel;
    Border track;
    static string Resource(string name) {
        using(var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name))) return r.ReadToEnd();
    }
    static bool CheckIsAdmin() {
        try {
            using (var identity = WindowsIdentity.GetCurrent()) {
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        } catch (Exception) { throw new InvalidOperationException("Could not verify Windows access."); }
    }
    static readonly bool IsAdmin = CheckIsAdmin();
#if !TEST
    static Mutex appMutex;
#endif
    [STAThread] static int Main(string[] args) {
        try {
            if(args.Length>0 && args[0]=="--maintenance"){
                try {return RunWorker(args);} catch(Exception ex){Debug.WriteLine(ex.Message);return 1;}
            }
#if !TEST
            if(IsAdmin){
                MessageBox.Show("Open Ripple normally from the Start menu or the app folder. It requests administrator access in a separate process.","Ripple Windows");
                return 1;
            }
#endif
            var app = new Application();
            app.Resources = (ResourceDictionary)XamlReader.Parse(Resource("theme"));
#if TEST
            return Tests();
#else
            if(args.Length>0 && args[0]=="--apply-update")return ApplyUpdate(args);
            bool first;
            appMutex = new Mutex(true, @"Local\RippleWindowsDesktop", out first);
            if (!first) { MessageBox.Show("Ripple Windows is already open.","Ripple Windows"); return 0; }
            try {
                var w=new RippleWindows();
                w.account = GoogleAuthService.LoadAccount();
                w.Loaded += delegate {
                    w.EnterApp();
                };
                return app.Run(w);
            } finally {
                EndSession();
                if (appMutex != null) {
                    try { appMutex.ReleaseMutex(); } catch (Exception) { }
                    appMutex.Dispose();
                    appMutex = null;
                }
            }
#endif
        } catch(Exception ex) {
#if TEST
            File.WriteAllText(@"build\results.txt", ex.ToString());
#else
            MessageBox.Show(ex.Message,"Ripple Windows could not start",MessageBoxButton.OK,MessageBoxImage.Error);
#endif
            return 1;
        }
    }
    static bool WindowsDark(){
        try {
            return Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1),0);
        } catch (Exception) { return false; }
    }
    void FollowTheme(bool useDark){
        if(dark==useDark)return;
        dark=useDark;
        Background=B(bg);TintCaption(this);
        if(Content!=null)Draw(page,DrawReason.ThemeChange);
    }
    IntPtr ThemeNotice(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(msg==0x001A || msg==0x031A){ // WM_SETTINGCHANGE, WM_THEMECHANGED
            Dispatcher.BeginInvoke(new Action(delegate {
                RefreshMotionPreference();
                if(themeMode=="system") FollowTheme(WindowsDark());
            }));
        }
        return IntPtr.Zero;
    }
    RippleWindows(){
        LoadLook();
        dark=EffectiveDark();
        SourceInitialized+=delegate {
            TintCaption(this);
            var source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            if(source!=null)source.AddHook(ThemeNotice);
        };
        Activated+=delegate {
            RefreshMotionPreference();
            if(themeMode=="system") FollowTheme(WindowsDark());
        };
        Title="Ripple Windows   •   v1.0.0";
        Width=Math.Min(1100,SystemParameters.WorkArea.Width);
        Height=Math.Min(796,SystemParameters.WorkArea.Height);
        MinWidth=Math.Min(816,Width); MinHeight=Math.Min(544,Height);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new FontFamily(new Uri(AppDomain.CurrentDomain.BaseDirectory),"./#Roboto, Segoe UI");
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        UseLayoutRounding=true;
        Background=B(bg);TintCaption(this);
        SizeChanged+=delegate { UpdateRailMode(); };
        Closing += delegate(object s, System.ComponentModel.CancelEventArgs e){
            if(updating){ e.Cancel=true; return; }
            if(changing) { e.Cancel=true; MessageBox.Show(this,"Wait for Windows to finish. You can minimize Ripple Windows while it works.","Ripple Windows"); return; }
            if(restartTimer!=null)restartTimer.Stop();
            if(activeProgress!=null)activeProgress.SetState(percent,false);
            if(authBusy) authService.Cancel();
        };
    }
    void UpdateRailMode(){
        if(railPinned)return;
        bool wantCompact=ActualWidth>0 && ActualWidth<900;
        if(wantCompact!=railCollapsed){
            railCollapsed=wantCompact;
            if(railBorder!=null) ApplyRailState(motion);
        }
    }
    void ToggleRail(){
        railPinned=true;
        railCollapsed=!railCollapsed;
        if(railBorder!=null) ApplyRailState(motion);
        else Draw(page,DrawReason.RailToggle);
    }
    static bool IsSafeDirectory(string path) {
        try {
            if (String.IsNullOrEmpty(path)) return false;
            string full = Path.GetFullPath(path);
            if (!String.Equals(full.TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return false;
            var dir = new DirectoryInfo(full);
            while (dir != null) {
                var attr = File.GetAttributes(dir.FullName);
                if ((attr & FileAttributes.Directory) == 0 || (attr & FileAttributes.ReparsePoint) != 0) return false;
                dir = dir.Parent;
            }
            return true;
        } catch (Exception) { return false; }
    }
    static string[] LogFolderCandidates() {
        return new string[] {
            Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "Ripple Windows", "Logs"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ripple Windows", "Logs")
        };
    }
    static string ResolveLogFolder() {
        foreach (string dir in LogFolderCandidates()) {
            try {
                Directory.CreateDirectory(dir);
                if (!IsSafeDirectory(dir)) continue;
                string probe = Path.Combine(dir, ".ripple-windows-probe-" + Guid.NewGuid().ToString("N"));
                File.Open(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None).Dispose();
                File.Delete(probe);
                return dir;
            } catch (Exception) { }
        }
        return "";
    }
    static void LogAuthEvent(string message) {
        try {
            string dir = ResolveLogFolder();
            if (String.IsNullOrEmpty(dir)) return;
            string file = Path.Combine(dir, "ripple-windows-auth.log");
            string line = "[" + DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture) + "] [AUTH] " + message + Environment.NewLine;
            if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return;
            File.AppendAllText(file, line, Encoding.UTF8);
        } catch (Exception) { }
    }
    void StartSignIn() {
        if (authBusy || changing || !accepted) return;
        authService.Prepare();
        signInCancelled=false;
        authBusy = true;
        authError = "";
        authStatus = "Opening Google sign-in in your browser…";
        Draw("Welcome");
        ThreadPool.QueueUserWorkItem(delegate {
            try {
                var result = authService.SignIn(msg => Dispatcher.BeginInvoke(new Action(() => {
                    authStatus = msg;
                    if (stageLabel != null && page == "Welcome") stageLabel.Text = authStatus;
                })));
                Dispatcher.BeginInvoke(new Action(() => {
                    authBusy = false;
                    authStatus = "";
                    if(signInCancelled){authError="Sign-in cancelled.";Draw("Welcome");return;}
                    try {GoogleAuthService.SaveAccount(result);}
                    catch(Exception){authError="Couldn’t save the profile. Check your local account folder.";Draw("Welcome");return;}
                    authError = "";
                    account = result;
                    LogAuthEvent("Signed in with Google");
                    EnterApp();
                }));
            } catch (OperationCanceledException) {
                Dispatcher.BeginInvoke(new Action(() => {
                    authBusy = false;
                    authStatus = "";
                    authError = "Sign-in cancelled.";
                    LogAuthEvent("Google sign-in cancelled by user");
                    Draw("Welcome");
                }));
            } catch (Exception ex) {
                Dispatcher.BeginInvoke(new Action(() => {
                    authBusy = false;
                    authStatus = "";
                    authError = signInCancelled?"Sign-in cancelled.":ex.Message;
                    LogAuthEvent("Google sign-in failed");
                    Draw("Welcome");
                }));
            }
        });
    }
    bool signInCancelled;
    void CancelSignIn() {
        if (!authBusy) return;
        signInCancelled=true;
        authService.Cancel();
    }
    void ContinueOffline() {
        if(authBusy || changing || !accepted) return;
        account=new AccountState{mode="offline",terms=TermsRevision};
        try { GoogleAuthService.SaveAccount(account); }
        catch(Exception ex) { Debug.WriteLine(ex.Message); }
        EnterApp();
    }
    void OpenSignIn() {
        if (changing) return;
        accepted=welcomeSettings=false;
        authError = "";
        authStatus = "";
        Draw("Welcome");
    }
    void SignOut() {
        if (changing) return;
        string prev = account.LogLabel;
        GoogleAuthService.ClearAccount();
        account = new AccountState();
        accepted=welcomeSettings=false;
        authError = "";
        authStatus = "";
        LogAuthEvent("Signed out: " + prev);
        Draw("Welcome");
    }
    string Plan(string mode){
        if(mode=="repair")return new JavaScriptSerializer().Serialize(new {
            mode="repair",repair=true,account=account.LogLabel
        });
        var selected=apps.Where(x=>x.chosen).ToList();
        var p=new { mode=mode, protect=protect, user=user, system=system, prefetch=prefetch, repair=false, tune=tune,
            account=account.LogLabel,
            choices=picks.ToArray(),
            visuals=Enumerable.Range(1,8).Where(i=>hide[i-1]).ToArray(),
            apps=selected.Select(x=>x.id).ToArray(),
            consented=selected.Where(x=>x.Used).Select(x=>x.id).ToArray() };
        return new JavaScriptSerializer().Serialize(p);
    }
    void Run(string mode) {
        if(busy || updating || restartPending || (mode=="repair")!=(page=="Repair")) return;
        if(mode=="apply" && (!scanned || needsScan || page!="Review" || !Any())) return;
        if((mode=="restore"||mode=="checkpoint")&&page!="Restore")return;
        auxiliary=false;
        string plan=Plan(mode);
        ResetStop();gotDone=false;repairing=mode=="repair";
        blocked=false;checkpoint=mode=="checkpoint";
        changing=mode!="scan"; restore=mode=="restore";
        if(!changing) { apps.Clear(); scanned=false; needsScan=false; files=bytes=0; }
        busy=true; complete=false; error=logPath=""; issues=0; percent=-1;
        stage=repairing?"Preparing Windows repair":changing ? "Preparing changes" : "Checking your PC";
        transcript.Clear();
        Draw(repairing?"Repair":changing?"Activity":"Overview",DrawReason.StateUpdate);
        ThreadPool.QueueUserWorkItem(delegate {
            int code=-1;
            try { code=Execute(plan, line=>Dispatcher.BeginInvoke(new Action(()=>Receive(line)))); }
            catch(Exception e){ Dispatcher.BeginInvoke(new Action(()=>Receive("ERROR|"+e.Message))); }
            Dispatcher.BeginInvoke(new Action(()=>Finish(code)));
        });
    }
    static int Execute(string plan,Action<string> receive){
        string script=StopScript(sessionName)+"$request='"+Convert.ToBase64String(Encoding.UTF8.GetBytes(plan))+"'\r\n"+Resource("engine");
#if TEST
        if(IsAdmin && new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(plan)["mode"].ToString()=="scan")
            script="$isolatedTestScan=$true\r\n"+script;
#endif
        return RunPowerShell(script,receive,false,AllowedJobs(plan));
    }
    static Queue<int> AllowedJobs(string request){
        var plan=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(request);
        var jobs=new Queue<int>();
        string mode=(string)plan["mode"];
        if(mode=="checkpoint")jobs.Enqueue(1);
        if(mode=="repair")jobs.Enqueue(5);
        if(mode=="apply"){
            if((bool)plan["protect"])jobs.Enqueue(1);
            bool temp=(bool)plan["system"], traces=(bool)plan["prefetch"];
            if(temp || traces)jobs.Enqueue(temp?(traces?4:2):3);
        }
        return jobs;
    }
    static int RunPowerShell(string script,Action<string> receive,bool elevated,Queue<int> jobs=null){
        // A 32-bit host on 64-bit Windows still needs the native maintenance tools.
        string systemDir=Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Sysnative")
            : Environment.SystemDirectory;
        string exe=Path.Combine(systemDir,@"WindowsPowerShell\v1.0\powershell.exe");
        var psi=new ProcessStartInfo(exe,"-NoLogo -NoProfile -NonInteractive -Command \"& ([scriptblock]::Create([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::ReadLine()))))\""){
            UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8
        };
        if(elevated){
            psi.EnvironmentVariables["PSModulePath"]=Path.Combine(systemDir,@"WindowsPowerShell\v1.0\Modules");
            psi.EnvironmentVariables["PATH"]=systemDir+";"+Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        }
        using(var p=Process.Start(psi)){
            var err=p.StandardError.ReadToEndAsync();
            p.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(script)));
            p.StandardInput.Flush();
            string line;
            while((line=p.StandardOutput.ReadLine())!=null){
                if(!elevated && line.Length==7 && line.StartsWith("ADMIN|",StringComparison.Ordinal)){
                    int op=line[6]-'0';
                    if(jobs==null || jobs.Count==0 || jobs.Dequeue()!=op){
                        p.StandardInput.WriteLine("EXIT|1");
                        p.StandardInput.Flush();
                        continue;
                    }
                    int result=AskWorker(op,delegate(string message){
                        p.StandardInput.WriteLine("LINE|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(message)));
                        p.StandardInput.Flush();
                    });
                    p.StandardInput.WriteLine("EXIT|"+result);
                    p.StandardInput.Flush();
                } else receive(line);
            }
            p.WaitForExit();
            if(!String.IsNullOrWhiteSpace(err.Result)) receive("ERROR|"+err.Result.Trim());
            return p.ExitCode;
        }
    }
    bool gotDone;
    readonly StringBuilder pendingLog=new StringBuilder();
    bool flushQueued;
    void QueueConsole(string message){
        if(consoleBox==null)return;
        pendingLog.AppendLine(message);
        if(flushQueued)return;
        flushQueued=true;
        var view=consoleBox;
        Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
            flushQueued=false;
            if(consoleBox==view){
                bool follow=view.VerticalOffset+view.ViewportHeight>=view.ExtentHeight-4;
                view.AppendText(pendingLog.ToString());
                if(follow)view.ScrollToEnd();
            }else if(consoleBox!=null)consoleBox.Text=transcript.ToString();
            pendingLog.Clear();
        }));
    }
    // The first word tells us where each engine update goes.
    void Receive(string raw){
        string[] a=raw.Split('|');
        string msg=raw.Substring(raw.IndexOf('|')+1);
        switch(a[0]){
            case "APP":
                if(a.Length==4) apps.Add(new AppItem{id=a[1],name=a[2],state=a[3],chosen=!profileLoaded&&a[3]=="Remove"});
                break;
            case "CACHE": files=long.Parse(a[1]);bytes=long.Parse(a[2]);break;
            case "SETTINGS": preferenceCount=int.Parse(a[1]);windowsBuild=int.Parse(a[2]);break;
            case "FILE":logPath=msg;break;
            case "BLOCKED":blocked=true;error=msg;break;
            case "DONE":issues=int.Parse(msg);gotDone=true;break;
            case "STAGE":stage=msg;percent=-1;break;
            default:
                if(a[0]=="ERROR") error=msg;
                if(msg.StartsWith("Starting DISM")) {stage="Repairing the Windows image";percent=-1;}
                if(msg.StartsWith("Starting sfc")) {stage="Checking protected system files";percent=-1;}
                if(msg.StartsWith("Windows Temp") || msg.StartsWith("Prefetch traces")) stage="Cleaning Windows caches";
                var m=Regex.Match(msg,@"\b(\d{1,3})(?:[.,]\d+)?\s*%");
                if(m.Success) percent=Math.Min(100,int.Parse(m.Groups[1].Value));
                transcript.AppendLine(msg);
                QueueConsole(msg);
                break;
        }
        if(stageLabel!=null) stageLabel.Text=stage+(percent>=0?"   "+percent+"%":"");
        if(track!=null) ProgressWidth();
        if(activeProgress!=null) activeProgress.SetState(percent,busy || authBusy || updating);
    }
    void ProgressWidth(){
        var parent=track.Parent as Grid;
        if(parent==null || parent.ActualWidth<=0) return;
        if(percent<0){
            track.Width=parent.ActualWidth*0.30;
        } else {
            track.Width=Math.Max(0,Math.Min(parent.ActualWidth,parent.ActualWidth*percent/100.0));
        }
    }
    void Finish(int code){
        if(code==3 || (repairing&&stopSignal.WaitOne(0))){Stopped();return;}
        if(repairing){FinishRepair(code);return;}
        if((!gotDone || (code!=0 && code!=2)) && error=="") error="The Windows process stopped early. Check the activity log.";
        gotDone=false;
        if(blocked || checkpoint){complete=false;}
        else if(changing){needsScan=true; complete=true; scanned=false;}
        else scanned=error=="";
        busy=changing=false;
        if(activeProgress!=null) activeProgress.SetState(percent,false);
        stage=blocked?"Restore point unavailable":error!=""?"Could not finish":checkpoint?"Restore point verified":issues>0?"Finished with warnings":complete?(restore?"Preferences restored":"Finished"):"Scan complete";
        if(restore && error=="" && issues==0) {
            picks.Clear();Array.Clear(hide,0,hide.Length);
            if(preferenceCount==0)stage="No saved changes to restore";
        }
        string ts=DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff",System.Globalization.CultureInfo.InvariantCulture);
        if(blocked || error!="") transcript.AppendLine("["+ts+"] [FAILED] "+stage+(error!=""?" - "+error:""));
        else if(issues>0) transcript.AppendLine("["+ts+"] [DONE] Completed with "+Summary(issues,"warning","warnings"));
        else transcript.AppendLine("["+ts+"] [DONE] Completed - "+stage);
        if(complete)protect=true;
        percent=-1;
        Draw(page,DrawReason.StateUpdate);
    }
    bool Any(){ return picks.Count>0||tune||user||system||prefetch||hide.Any(x=>x)||apps.Any(x=>x.chosen); }
    string SizeText(){ return bytes<1048576? (bytes/1024d).ToString("0.#")+" KB" : bytes<1073741824?(bytes/1048576d).ToString("0.#")+" MB":(bytes/1073741824d).ToString("0.0")+" GB"; }
    void RequestAdmin(){
        if(busy || updating || authBusy || restartPending)return;
        if(!OpenSession())MessageBox.Show(this,"Ripple is still running with account access only. Windows maintenance will stay off.","Ripple Windows");
        Draw(page);
    }
    void Open(string target) {
        try { Process.Start(new ProcessStartInfo(target){UseShellExecute=true}); }
        catch(Exception ex) {MessageBox.Show(this,ex.Message,"Ripple Windows");}
    }
}
