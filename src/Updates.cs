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
    FrameworkElement body;

    static string NewerRelease(string tags) {
        Version current = typeof(RippleWindows).Assembly.GetName().Version;
        Version best = new Version(current.Major,current.Minor,current.Build);
        string result = null;
        foreach(string line in tags.Split('\n')) {
            string tag = line.Trim();
            var match = Regex.Match(tag,@"^v(\d{1,8}\.\d{1,8}\.\d{1,8})(?:-[a-zA-Z0-9.-]+)?$");
            Version candidate;
            if(match.Success && Version.TryParse(match.Groups[1].Value,out candidate) && candidate > best) {
                best = candidate;
                result = tag;
            }
        }
        return result;
    }

    void ShowBody(FrameworkElement content) {
        body=content;
        Content=content;
        RefreshUpdateBar();
    }

    void RefreshUpdateBar() {
        if(updateBar==null)return;
        bool shouldShow=!(page=="Repair" || page=="Welcome" || available==null || (updateDismissed && !updating));
        if(!shouldShow){
            if(updateBarVisible && motion && updateBar.Child!=null){
                updateBarVisible=false;
                updateBar.IsEnabled=false;
                AnimateDouble(updateBar,updateBar,OpacityProperty,0.0,MotionQuick,ExitEase,delegate {
                    if(!updateBarVisible){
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
            if(body!=null) body.IsEnabled=true;
            return;
        }
        bool justAppeared=!updateBarVisible;
        updateBarVisible=true;
        updateBar.IsEnabled=true;
        updateBar.Visibility=Visibility.Visible;
        var row=new DockPanel();
        if(!updating){
            var actions=Stack(true);
            var button=Btn("Update now",BeginUpdate,"\uE896",true);
            button.IsEnabled=!busy && !authBusy && !changing && !IsAdmin;
            actions.Children.Add(button);
            var dismiss=Tool("Dismiss","\uE711",()=>{ updateDismissed=true; RefreshUpdateBar(); });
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
        updateBar.Child=Box(surface,ShapeXL,row,14,10);
        updateBar.Margin=new Thickness(0,0,12,12);
        if(justAppeared && motion){
            updateBar.Opacity=0.0;
            AnimateDouble(updateBar,updateBar,OpacityProperty,1.0,MotionShort,EnterEase);
        } else {
            updateBar.BeginAnimation(OpacityProperty,null);
            updateBar.Opacity=1.0;
        }
        if(body!=null) body.IsEnabled=!updating;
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

    class ReleaseInfo { public string tag_name {get;set;} public bool draft {get;set;} }
    static string FeedTags(Stream data,string repo){
        var settings=new System.Xml.XmlReaderSettings{XmlResolver=null,DtdProcessing=System.Xml.DtdProcessing.Prohibit,MaxCharactersInDocument=2000000};
        var tags=new StringBuilder();
        string prefix="https://github.com/"+repo+"/releases/tag/";
        using(var xml=System.Xml.XmlReader.Create(data,settings)){
            while(xml.Read()){
                if(xml.NodeType!=System.Xml.XmlNodeType.Element || xml.LocalName!="link" || xml.Depth!=2)continue;
                var link=xml.GetAttribute("href");
                if(link!=null && link.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
                    tags.AppendLine(link.Substring(prefix.Length));
            }
        }
        return tags.ToString();
    }
    static string PublicFeed(string repo){
        using(var data=new MemoryStream()){
            ReadPublic("https://github.com/"+repo+"/releases.atom",data,2000000);
            data.Position=0;
            return NewerRelease(FeedTags(data,repo));
        }
    }
    static string LatestTag() {
        string tags=GitHub("release list --exclude-drafts --json tagName --jq .[].tagName",Environment.SystemDirectory);
        if(tags!=null)return NewerRelease(tags);
        try {
            using(var data=new MemoryStream()) {
                ReadPublic("https://api.github.com/repos/"+Repo+"/releases",data,2000000);
                var list=new JavaScriptSerializer().Deserialize<ReleaseInfo[]>(Encoding.UTF8.GetString(data.ToArray()));
                return NewerRelease(String.Join("\n",list.Where(r=>!r.draft).Select(r=>r.tag_name)));
            }
        } catch(WebException) { return PublicFeed(Repo); }
    }

    static void Fetch(string dir,string tag,string file,int limit) {
        string path=Path.Combine(dir,file);
        if(GitHub("release download "+tag+" --pattern "+file,dir)==null) {
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
                ReadPublic("https://github.com/"+Repo+"/releases/download/"+tag+"/"+file,output,limit);
        }
        if(new FileInfo(path).Length>limit)throw new InvalidDataException();
    }

    void StartReleaseChecks() {
        releaseTimer=new Timer(delegate(object state){
            try {
                string tag=LatestTag();
                if(tag==null)return;
                Dispatcher.BeginInvoke(new Action(delegate {
                    if(updating)return;
                    if(available!=tag) updateDismissed=false;
                    available=tag;
                    RefreshUpdateBar();
                }));
            } catch(Exception ex){Debug.WriteLine(ex.Message);}
        },null,2000,6*60*60*1000);
        Closed+=delegate{releaseTimer.Dispose();};
    }

    void BeginUpdate(){
        if(page=="Repair" || updating || busy || changing || authBusy || IsAdmin || available==null)return;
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
