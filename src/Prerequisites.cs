using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class RippleWindows {
    enum Notice { Update, Windows, Framework, FrameworkArm, Shell, WinGet }
    readonly List<Notice> notices=new List<Notice>();
    readonly HashSet<Notice> deferred=new HashSet<Notice>();
    readonly Dictionary<Notice,string> setupErrors=new Dictionary<Notice,string>();
    string setupStatus;
    bool waitingForEngine,setupNeedsRestart;

    static string NativeSystem {
        get {return Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Sysnative")
            : Environment.SystemDirectory;}
    }
    static string ShellPath {
        get {return Path.Combine(NativeSystem,@"WindowsPowerShell\v1.0\powershell.exe");}
    }
    static string WinGetPath {
        get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\winget.exe");}
    }
    static string MachineValue(string path,string name,RegistryView view){
        using(var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))
        using(var key=machine.OpenSubKey(path))
            return key==null?"":Convert.ToString(key.GetValue(name));
    }
    static string NativeArch(){
        string cpu=MachineValue(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment","PROCESSOR_ARCHITECTURE",RegistryView.Default);
        if(cpu.Equals("ARM64",StringComparison.OrdinalIgnoreCase))return "arm64";
        return Environment.Is64BitOperatingSystem?"x64":"x86";
    }
    static List<Notice> Missing(int build,bool arm,int release,bool shell,bool winget){
        var result=new List<Notice>();
        if(build<14393 || (arm && build<22000)){result.Add(Notice.Windows);return result;}
        if(arm && release<533320)result.Add(Notice.FrameworkArm);
        else if(release<528040)result.Add(Notice.Framework);
        if(!shell)result.Add(Notice.Shell);
        if(!winget && build>=17763)result.Add(Notice.WinGet);
        return result;
    }
    static List<Notice> Detect(){
        try{
            int release;
            Int32.TryParse(MachineValue(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full","Release",RegistryView.Registry32),out release);
            Version ps;
            bool shell=File.Exists(ShellPath) && Version.TryParse(MachineValue(@"SOFTWARE\Microsoft\PowerShell\3\PowerShellEngine",
                "PowerShellVersion",Environment.Is64BitOperatingSystem?RegistryView.Registry64:RegistryView.Registry32),out ps) && ps>=new Version(5,1);
            return Missing(Environment.OSVersion.Version.Build,NativeArch()=="arm64",release,shell,File.Exists(WinGetPath));
        }catch(Exception e){
            Debug.WriteLine(e.Message);
            return new List<Notice>{Notice.Windows};
        }
    }
    // Keep the current banner in place when another check finishes.
    void SyncNotices(List<Notice> missing){
        notices.RemoveAll(n=>n!=Notice.Update && !missing.Contains(n));
        deferred.RemoveWhere(n=>!missing.Contains(n));
        foreach(var n in missing)
            if(!deferred.Contains(n)&&!notices.Contains(n))notices.Add(n);
    }
    void DismissNotice(Notice notice){
        if(updating)return;
        if(notice==Notice.Update)updateDismissed=true;
        else deferred.Add(notice);
        notices.Remove(notice);
        setupErrors.Remove(notice);
        RefreshUpdateBar();
    }
    bool RequirementsReady(bool apps=false,bool automatic=false){
        if(!started)return true;
        if(setupNeedsRestart){
            MessageBox.Show(this,"Save your work and restart Windows before continuing setup.","Ripple Windows");
            return false;
        }
        var missing=Detect();
        if(apps && Environment.OSVersion.Version.Build<17763)missing.Insert(0,Notice.Windows);
        if(!automatic)foreach(var n in missing)if(apps||n!=Notice.WinGet)deferred.Remove(n);
        SyncNotices(missing);
        bool ready=!missing.Any(n=>apps||n!=Notice.WinGet);
        if(!ready){
            if(!scanned && missing.Any(n=>n!=Notice.WinGet))waitingForEngine=true;
            if(page=="Repair")Draw("Overview");
            else RefreshUpdateBar();
        }
        return ready;
    }
    static string RequirementName(Notice n){
        switch(n){
            case Notice.Framework:return ".NET Framework 4.8";
            case Notice.FrameworkArm:return ".NET Framework 4.8.1";
            case Notice.Shell:return "Windows PowerShell 5.1";
            case Notice.WinGet:return "WinGet";
            default:return "Windows Update";
        }
    }
    static string RequirementDetail(Notice n){
        if(n==Notice.Windows)return "Check for Windows updates, then reopen Ripple to check the requirements again.";
        if(n==Notice.WinGet)return "App Installer lets you download and install apps. You can skip this for cleanup.";
        if(n==Notice.Shell)return "Ripple needs Windows PowerShell for scans. Windows can repair this built-in component.";
        return "Install the Microsoft runtime to start scanning this PC.";
    }
    void SetupBanner(DockPanel row,Notice n){
        var buttons=Stack(true);
        string detail;
        if(updating){
            if(!updateHandoff)buttons.Children.Add(StopButton());
            detail=stopSignal.WaitOne(0)?"Stopping safely…":setupStatus;
        }else{
            string action=n==Notice.Windows?"Open settings":n==Notice.Shell?"Repair":setupErrors.ContainsKey(n)?"Retry":"Install";
            var begin=Btn(action,()=>OfferSetup(n),"\uE896",true);
            begin.IsEnabled=!busy&&!changing&&!authBusy&&!IsAdmin;
            if(n==Notice.WinGet && setupErrors.ContainsKey(n)){
                var store=Tool("Open App Installer in Microsoft Store","ExternalLink",()=>Open("ms-windows-store://pdp/?ProductId=9NBLGGH4NNS1"));
                store.IsEnabled=begin.IsEnabled;
                buttons.Children.Add(Gap(store,0,0,0,6));
            }
            buttons.Children.Add(begin);
            buttons.Children.Add(Gap(Tool("Dismiss","\uE711",()=>DismissNotice(n)),0,0,6));
            if(!setupErrors.TryGetValue(n,out detail))detail=RequirementDetail(n);
        }
        Right(row,Gap(buttons,0,0,12));
        row.Children.Add(Gap(BadgeIcon("\uE896",0,36),0,0,0,12));
        var info=Stack();
        info.Children.Add(Text(RequirementName(n),14,ink,true));
        info.Children.Add(Gap(Text(detail,12,sub),1));
        if(updating)info.Children.Add(Gap(ProgressIndicator(),6));
        row.Children.Add(info);
    }
    void OfferSetup(Notice n){
        if(updating||busy||authBusy||changing||IsAdmin||!HasConsent()||notices.Count==0||notices[0]!=n)return;
        if(n==Notice.Windows){Open("ms-settings:windowsupdate");return;}
        var missing=Detect();
        if(!missing.Contains(n)){FinishSetup(n,null);return;}
        if(n==Notice.WinGet && missing.Any(x=>x!=Notice.WinGet)){
            DismissNotice(n);
            RequirementsReady(true);
            return;
        }
        bool repair=n==Notice.Shell;
        string detail=repair?"Windows will run DISM and System File Checker to repair built-in files. Save your work first. Accept both administrator prompts. Windows may download repair files. Ripple won’t restart your PC.":
            n==Notice.WinGet?"Download Microsoft App Installer and its dependencies (about 302 MB) and install them for this account. Your selected apps will stay uninstalled until you choose them again.":
            "Download and verify Microsoft’s offline installer. Windows will ask for permission. Close other apps first. You may need to restart afterwards.";
        Confirm((repair?"Repair ":"Install ")+RequirementName(n)+"?",detail,repair?"Repair":"Download and install",()=>StartSetup(n));
    }
    void StartSetup(Notice n){
        if(updating||busy||changing||authBusy||IsAdmin||!HasConsent()||notices.Count==0||notices[0]!=n)return;
        ResetStop();updating=true;setupStatus="Preparing…";
        RefreshUpdateBar();
        ThreadPool.QueueUserWorkItem(delegate{
            string failure=null;
            bool restart=false;
            try{
                string logs=ResolveLogFolder();
                if(String.IsNullOrEmpty(logs))throw new IOException();
                string path=Path.Combine(logs,"setup-"+Guid.NewGuid().ToString("N")+".log");
                using(var log=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read))){
                    Action<string,bool> report=(message,handoff)=>{
                        log.WriteLine(DateTimeOffset.Now.ToString("o")+" "+message);log.Flush();
                        Dispatcher.Invoke(new Action(()=>{
                            CheckStop();setupStatus=message;updateHandoff=handoff;RefreshUpdateBar();
                        }));
                    };
                    try{
                        report("Checking "+RequirementName(n),false);
                        if(Detect().Contains(n))restart=InstallRequirement(n,report);
                        CheckStop();
                        if(restart)failure="Restart Windows to finish setup.";
                        else if(Detect().Contains(n))failure=n==Notice.WinGet?"Check App Installer and the WinGet app execution alias in Settings, then retry.":"Restart Windows, then reopen Ripple to check again.";
                    }catch(OperationCanceledException){failure="Setup cancelled.";}
                    catch(System.ComponentModel.Win32Exception e){failure=e.NativeErrorCode==1223?"Setup cancelled.":"Windows couldn’t start setup. Check your permissions and retry.";}
                    catch(InvalidDataException){failure="The download didn’t match the expected Microsoft package. Nothing was launched.";}
                    catch(Exception e){Debug.WriteLine(e.Message);failure="Setup couldn’t finish. Check your connection and Windows Update, then retry.";}
                    log.WriteLine(DateTimeOffset.Now.ToString("o")+" "+(failure??"Verified "+RequirementName(n)));
                }
            }catch(Exception e){Debug.WriteLine(e.Message);failure="Check that Ripple can write to its log folder.";}
            Dispatcher.BeginInvoke(new Action(()=>{
                setupNeedsRestart=restart;
                FinishSetup(n,failure);
            }));
        });
    }
    void FinishSetup(Notice n,string failure){
        updating=updateHandoff=false;
        if(setupNeedsRestart){
            notices.RemoveAll(x=>x!=Notice.Update);
            RefreshUpdateBar();
            MessageBox.Show(this,"Save your work and restart Windows to finish setup. Reopen Ripple afterwards.","Ripple Windows");
            return;
        }
        if(failure!=null)setupErrors[n]=failure;
        else setupErrors.Remove(n);
        var missing=Detect();
        SyncNotices(missing);
        RefreshUpdateBar();
        if(waitingForEngine && !missing.Any(x=>x!=Notice.WinGet) && HasConsent()){
            waitingForEngine=false;
            OpenSession();
            Run("scan");
        }
    }
}
