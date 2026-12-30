using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Web.Script.Serialization;

partial class RippleWindows {
    const string Repo="arpan-pramanik/Ripple-Windows";
    Timer releaseTimer;
    string available,updateError;
    bool updating;
    bool updateDismissed;
    Border updateBar;

    // ota update fix
    // Only a three-part version can select a package. Keep the original tag for signature checks.
    static Version ReleaseNumber(string tag){
        if(String.IsNullOrEmpty(tag)||!Regex.IsMatch(tag,@"\Av?[0-9]{1,8}\.[0-9]{1,8}\.[0-9]{1,8}\z"))return null;
        var digits=tag[0]=='v'?tag.Substring(1):tag;
        Version version;
        return Version.TryParse(digits,out version)&&version.ToString(3)==digits?version:null;
    }

    static string NewerRelease(string tags) {
        Version current=typeof(RippleWindows).Assembly.GetName().Version;
        Version best=new Version(current.Major,current.Minor,current.Build);
        string result=null;
        foreach(string line in tags.Split('\n')){
            string tag=line.Trim();
            Version candidate=ReleaseNumber(tag);
            if(candidate!=null&&candidate>best){
                best=candidate;
                result=tag;
            }
        }
        return result;
    }

    void ShowBody(FrameworkElement content) {
        Content=content;
        RefreshUpdateBar();
    }

    void RefreshUpdateBar() {
        if(updateBar==null)return;
        if(available==null || updateDismissed)notices.Remove(Notice.Update);
        else if(!notices.Contains(Notice.Update))notices.Add(Notice.Update);
        bool shouldShow=page!="Repair" && page!="Welcome" && notices.Count>0;
        if(!shouldShow){
            if(updateBarVisible && motion && updateBar.Child!=null){
                updateBarVisible=false;
                updateBar.IsEnabled=false;
                var closingBar=updateBar;
                AnimateDouble(closingBar,closingBar,OpacityProperty,0.0,MotionQuick,ExitEase,delegate {
                    if(!updateBarVisible && updateBar==closingBar){
                        updateBar.Child=null;
                        updateBar.Visibility=Visibility.Collapsed;
                        updateBar.IsEnabled=true;
                    }
                });
            } else {
                updateBarVisible=false;
                updateBar.BeginAnimation(OpacityProperty,null);
                updateBar.Opacity=1;
                updateBar.Child=null;
                updateBar.Visibility=Visibility.Collapsed;
                updateBar.IsEnabled=true;
            }
            LockWorkspace(false);
            return;
        }
        bool justAppeared=!updateBarVisible;
        updateBarVisible=true;
        updateBar.IsEnabled=true;
        updateBar.Visibility=Visibility.Visible;
        var row=new DockPanel();
        if(notices[0]==Notice.Update)UpdateBanner(row);
        else SetupBanner(row,notices[0]);
        updateBar.Child=Box(surface,ShapeXL,row,14,10);
        updateBar.Margin=new Thickness(0,0,0,12);
        if(justAppeared && motion){
            updateBar.Opacity=0.0;
            AnimateDouble(updateBar,updateBar,OpacityProperty,1.0,MotionShort,EnterEase);
        } else {
            updateBar.BeginAnimation(OpacityProperty,null);
            updateBar.Opacity=1.0;
        }
        LockWorkspace(updating);
    }
    // Leave the banner interactive so Cancel works during a download.
    void LockWorkspace(bool locked){
        if(railBorder!=null)railBorder.IsEnabled=!locked;
        var panel=mainColumn as DockPanel;
        if(panel!=null)foreach(UIElement child in panel.Children)
            if(child!=updateBar)child.IsEnabled=!locked;
    }
    void UpdateBanner(DockPanel row){
        if(!updating){
            var actions=Stack(true);
            var button=Btn("Update now",BeginUpdate,"\uE896",true);
            button.IsEnabled=!busy && !authBusy && !changing && !IsAdmin;
            actions.Children.Add(button);
            var dismiss=Tool("Dismiss","\uE711",()=>DismissNotice(Notice.Update));
            dismiss.Margin=new Thickness(6,0,0,0);
            actions.Children.Add(dismiss);
            Right(row,Gap(actions,0,0,12,0));
        } else if(!updateHandoff)Right(row,StopButton());
        row.Children.Add(Gap(BadgeIcon("\uE896",0,36),0,0,0,12));
        var info=Stack();
        string heading=updating?"Updating Ripple Windows":updateError!=null?"Update failed":"Update available";
        string detail=updating?"Downloading and verifying "+available+"...":updateError??("Ripple Windows "+available+" is ready to install.");
        if(!updating && IsAdmin) detail="Reopen Ripple without administrator rights to update.";
        else if(!updating && (busy || changing || authBusy)) detail="Available once the current task finishes.";
        info.Children.Add(Text(heading,14,ink,true));
        info.Children.Add(Gap(Text(detail,12,sub),1,0));
        if(updating) info.Children.Add(Gap(ProgressIndicator(),6,0));
        row.Children.Add(info);
    }

    static string GitHub(string args,string dir) {
        try {
            string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GitHub CLI","gh.exe");
            if(!File.Exists(exe))return null;
            var info=new ProcessStartInfo(exe,args+" --repo github.com/"+Repo){
                WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
            };
            info.EnvironmentVariables["GH_PROMPT_DISABLED"]="1";
            info.EnvironmentVariables["GH_NO_UPDATE_NOTIFIER"]="1";
            using(var process=Process.Start(info)){
                var output=process.StandardOutput.ReadToEndAsync();
                process.StandardError.ReadToEndAsync();
                if(!process.WaitForExit(90000)){return null;}
                return process.ExitCode==0 && output.Wait(2000)?output.Result:null;
            }
        } catch(System.ComponentModel.Win32Exception){return null;}
    }

    // Public releases also work without GitHub CLI. Private access stays with gh.
    static void ReadPublic(string url,Stream output,int limit) {
        ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
        var request=(HttpWebRequest)WebRequest.Create(url);
        request.UserAgent="RippleWindows";
        request.Timeout=request.ReadWriteTimeout=30000;
        using(var response=request.GetResponse())
        using(var input=response.GetResponseStream()){
            if(response.ResponseUri.Scheme!="https")throw new InvalidDataException();
            var buffer=new byte[32768];
            int count;
            while((count=input.Read(buffer,0,buffer.Length))>0){
                limit-=count;
                if(limit<0)throw new InvalidDataException();
                output.Write(buffer,0,count);
            }
        }
    }

    class ReleaseInfo {
        public string tag_name {get;set;}
        public bool draft {get;set;}
        public bool prerelease {get;set;}
    }
    static string PublicTags(string json){
        var releases=new JavaScriptSerializer().Deserialize<ReleaseInfo[]>(json);
        if(releases==null)return null;
        return NewerRelease(String.Join("\n",releases.Where(r=>r!=null&&!r.draft&&!r.prerelease).Select(r=>r.tag_name)));
    }
    static string LatestRedirect(string location){
        string prefix="https://github.com/"+Repo+"/releases/tag/";
        if(location==null||!location.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return null;
        string tag=location.Substring(prefix.Length);
        return ReleaseNumber(tag)==null?null:NewerRelease(tag);
    }
    static string PublicLatest(){
        // The Atom feed also includes prereleases. GitHub's latest redirect points at a full release.
        var request=(HttpWebRequest)WebRequest.Create("https://github.com/"+Repo+"/releases/latest");
        request.Method="HEAD";
        request.AllowAutoRedirect=false;
        request.UserAgent="RippleWindows";
        request.Timeout=request.ReadWriteTimeout=30000;
        using(var response=(HttpWebResponse)request.GetResponse())
            return LatestRedirect(response.Headers[HttpResponseHeader.Location]);
    }
    static string LatestTag(){
        string tags=GitHub("release list --exclude-drafts --exclude-pre-releases --json tagName --jq .[].tagName",Environment.SystemDirectory);
        if(tags!=null)return NewerRelease(tags);
        try{
            using(var data=new MemoryStream()){
                ReadPublic("https://api.github.com/repos/"+Repo+"/releases",data,2000000);
                return PublicTags(Encoding.UTF8.GetString(data.ToArray()));
            }
        }catch(WebException){return PublicLatest();}
    }

    static void Fetch(string dir,string tag,string file,int limit) {
        string path=Path.Combine(dir,file);
        if(GitHub("release download "+tag+" --pattern "+file,dir)==null) {
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
                ReadPublic("https://github.com/"+Repo+"/releases/download/"+tag+"/"+file,output,limit);
        }
        if(new FileInfo(path).Length>limit)throw new InvalidDataException();
    }

    void ReceiveUpdate(string tag){
        if(updating && notices.Count>0 && notices[0]==Notice.Update)return;
        if(available!=tag){updateDismissed=false;updateError=null;}
        available=tag;
        RefreshUpdateBar();
    }
    void StartReleaseChecks() {
        releaseTimer=new Timer(delegate(object state){
            try {
                string tag=LatestTag();
                if(tag==null)return;
                Dispatcher.BeginInvoke(new Action(delegate {
                    ReceiveUpdate(tag);
                }));
            } catch(Exception ex){Debug.WriteLine(ex.Message);}
        },null,2000,6*60*60*1000);
        Closed+=delegate{releaseTimer.Dispose();};
    }

    void BeginUpdate(){
        if(notices.Count==0 || notices[0]!=Notice.Update || page=="Repair" || updating || busy || changing || authBusy || IsAdmin || available==null)return;
        ResetStop();updating=true;
        RefreshUpdateBar();
        string tag=available;
        ThreadPool.QueueUserWorkItem(delegate {
            try {
                string dir=Path.Combine(UpdateRoot(),Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                if(!IsSafeDirectory(dir))throw new IOException();
                string original=typeof(RippleWindows).Assembly.Location;
                bool installed=Installed(original);
                Fetch(dir,tag,"update.txt",4096);
                CheckStop();var record=ReadRecord(dir,tag);
                string file=AssetName(tag,installed);
                Fetch(dir,tag,file,32*1024*1024);
                VerifyFile(Path.Combine(dir,file),record[installed?1:2]);
                string helper=Path.Combine(dir,"Apply.exe");
                Dispatcher.Invoke(new Action(()=>{if(!stopSignal.WaitOne(0)){updateHandoff=true;RefreshUpdateBar();}}));
                CheckStop();File.Copy(original,helper);
                string target=Convert.ToBase64String(Encoding.UTF8.GetBytes(original));
                Process.Start(new ProcessStartInfo(helper,"--apply-update "+Process.GetCurrentProcess().Id+" "+tag+" "+target){
                    UseShellExecute=false,WorkingDirectory=dir
                });
                Dispatcher.BeginInvoke(new Action(delegate {updating=false;Close();}));
            } catch(Exception ex){
                Debug.WriteLine(ex.Message);
                Dispatcher.BeginInvoke(new Action(delegate{
                    updating=false;
                    updateError=stopSignal.WaitOne(0)?null:"Couldn’t download or verify the update. Check your connection and release access.";
                    RefreshUpdateBar();
                }));
            }
        });
    }
}
