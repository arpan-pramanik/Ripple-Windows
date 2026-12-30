using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

partial class RippleWindows {
    static readonly string[][] packages=@"Browsers|Firefox|Mozilla.Firefox
Browsers|Google Chrome|Google.Chrome
Browsers|Brave|Brave.Brave
Browsers|Vivaldi|Vivaldi.Vivaldi
Browsers|Opera|Opera.Opera
Media|VLC|VideoLAN.VLC
Media|OBS Studio|OBSProject.OBSStudio
Media|Audacity|Audacity.Audacity
Media|HandBrake|HandBrake.HandBrake
Media|Spotify|Spotify.Spotify
Documents|LibreOffice|TheDocumentFoundation.LibreOffice
Documents|Sumatra PDF|SumatraPDF.SumatraPDF
Documents|Adobe Acrobat Reader|Adobe.Acrobat.Reader.64-bit
Documents|Calibre|calibre.calibre
Documents|Obsidian|Obsidian.Obsidian
Documents|Joplin|Joplin.Joplin
Creative|Krita|KDE.Krita
Creative|GIMP|GIMP.GIMP.3
Creative|Inkscape|Inkscape.Inkscape
Creative|Blender|BlenderFoundation.Blender
Creative|Paint.NET|dotPDN.PaintDotNet
Creative|IrfanView|IrfanSkiljan.IrfanView
Chat|Discord|Discord.Discord
Chat|Signal|OpenWhisperSystems.Signal
Chat|Telegram|Telegram.TelegramDesktop
Chat|Zoom|Zoom.Zoom
Chat|Thunderbird|Mozilla.Thunderbird
Chat|Slack|SlackTechnologies.Slack
Utilities|7-Zip|7zip.7zip
Utilities|PowerToys|Microsoft.PowerToys
Utilities|Everything|voidtools.Everything
Utilities|WinDirStat|WinDirStat.WinDirStat
Utilities|WizTree|AntibodySoftware.WizTree
Utilities|ShareX|ShareX.ShareX
Utilities|Bitwarden|Bitwarden.Bitwarden
Utilities|KeePassXC|KeePassXCTeam.KeePassXC
Utilities|Rufus|Rufus.Rufus
Utilities|CrystalDiskInfo|CrystalDewWorld.CrystalDiskInfo
Development|Visual Studio Code|Microsoft.VisualStudioCode
Development|Git|Git.Git
Development|Windows Terminal|Microsoft.WindowsTerminal
Development|PowerShell|Microsoft.PowerShell
Development|Python 3.13|Python.Python.3.13
Development|Node.js LTS|OpenJS.NodeJS.LTS
Development|Notepad++|Notepad++.Notepad++
Development|GitHub Desktop|GitHub.GitHubDesktop
Games|Steam|Valve.Steam
Games|Epic Games Launcher|EpicGames.EpicGamesLauncher
Games|GOG Galaxy|GOG.Galaxy
Games|Playnite|Playnite.Playnite".Replace("\r","").Split('\n').Select(s=>s.Split('|')).ToArray();
    static readonly string[] inbox={"Calculator","Clock","Microsoft Photos","Paint","Notepad","Snipping Tool","Windows Camera","Xbox","Xbox Game Bar","Feedback Hub","Microsoft Copilot","MSN Weather","Microsoft News","Windows Maps","Phone Link","Microsoft To Do","Microsoft Sticky Notes","Windows Sound Recorder","Microsoft Clipchamp","Microsoft Solitaire Collection","Media Player","Movies & TV","Get Help","3D Viewer"};
    static readonly string[][] components=@"Feature|Microsoft Print to PDF|Printing-PrintToPDFServices-Features
Feature|XPS document writer|Printing-XPSServices-Features
Feature|.NET Framework 3.5|NetFx3
Feature|Legacy DirectPlay|DirectPlay
Feature|Windows Media Player Legacy|WindowsMediaPlayer
Feature|Windows Subsystem for Linux|Microsoft-Windows-Subsystem-Linux
Feature|Virtual Machine Platform|VirtualMachinePlatform
Feature|Windows Sandbox|Containers-DisposableClientVM
Feature|Windows TIFF filter|TIFFIFilter
Capability|OpenSSH client|OpenSSH.Client
Capability|XPS viewer|XPS.Viewer
Capability|Graphics tools|Tools.Graphics.DirectX
Capability|Wireless display|App.WirelessDisplay.Connect
Capability|Steps recorder|App.StepsRecorder
Capability|Windows Fax and Scan|Print.Fax.Scan
Capability|PowerShell ISE|Microsoft.Windows.PowerShell.ISE
Capability|Math recognizer|MathRecognizer".Replace("\r","").Split('\n').Select(s=>s.Split('|')).ToArray();

    readonly Dictionary<string,string> componentState=new Dictionary<string,string>();
    readonly Dictionary<int,bool> changes=new Dictionary<int,bool>();
    string componentGroup="All";
    bool auxiliary;
    static string ComponentCommand(int code){
        if(code==11)return @"Get-WindowsDriver -Online | ForEach-Object { [Console]::WriteLine('DRIVER|'+$_.OriginalFileName) }";
        if(code==10)return @"
Get-WindowsOptionalFeature -Online | ForEach-Object { [Console]::WriteLine('ITEM|'+$_.FeatureName+'|'+$_.State) }
Get-WindowsCapability -Online | ForEach-Object { [Console]::WriteLine('ITEM|'+$_.Name.Split('~')[0]+'|'+$_.State) }";
        int index=(code-20)/2;
        if(code<20 || index>=components.Length)throw new InvalidDataException();
        var item=components[index];
        bool add=code%2==0;
        // Only bundled names can reach Windows servicing.
        string target="'"+item[2]+"'";
        if(item[0]=="Feature"){
            return "$item=Get-WindowsOptionalFeature -Online -FeatureName "+target+"\r\n"+
                (add?"if($item.State -notlike 'Disabled*'){throw 'Refresh the feature list'}\r\n$r=Enable-WindowsOptionalFeature -Online -FeatureName "+target+" -All -NoRestart":
                "if($item.State -ne 'Enabled'){throw 'Refresh the feature list'}\r\n$r=Disable-WindowsOptionalFeature -Online -FeatureName "+target+" -NoRestart")+
                "\r\nif($r.RestartNeeded){ Report 'Restart Windows to finish.' }";
        }
        return "$items=@(Get-WindowsCapability -Online | Where-Object {$_.Name.Split('~')[0] -eq "+target+"})\r\n"+
            "if($items.Count -ne 1){ throw 'This option is unavailable.' }\r\n"+
            (add?"if($items[0].State -ne 'NotPresent'){throw 'Refresh the capability list'}\r\n$r=Add-WindowsCapability -Online -Name $items[0].Name":
            "if($items[0].State -ne 'Installed'){throw 'Refresh the capability list'}\r\n$r=Remove-WindowsCapability -Online -Name $items[0].Name")+
            "\r\nif($r.RestartNeeded){ Report 'Restart Windows to finish.' }";
    }
    void TaskRun(string title,Action<Action<string>> work,Action success=null){
        if(busy||updating||restartPending||authBusy)return;
        var dir=ResolveLogFolder();
        if(String.IsNullOrEmpty(dir)){MessageBox.Show(this,"Couldn't open a log folder.");return;}
        logPath=Path.Combine(dir,"run-"+Guid.NewGuid().ToString("N")+".log");
        transcript.Clear();stage=title;percent=-1;issues=0;blocked=complete=checkpoint=restore=false;error="";
        auxiliary=busy=changing=true;Draw("Activity");
        ThreadPool.QueueUserWorkItem(delegate{
            string failure="";
            try{
                using(var file=new StreamWriter(new FileStream(logPath,FileMode.CreateNew,FileAccess.Write,FileShare.Read),Encoding.UTF8)){
                    file.AutoFlush=true;
                    Action<string> say=message=>{
                        string line="["+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"] "+message;
                        file.WriteLine(line);
                        Dispatcher.BeginInvoke(new Action(()=>Receive("LOG|"+line)));
                    };
                    say(title);
                    try {work(say);say("Finished");}
                    catch(Exception ex){failure=ex.Message;say("Stopped. "+failure);}
                }
            }catch(Exception ex){failure=ex.Message;}
            Dispatcher.BeginInvoke(new Action(()=>{
                busy=changing=false;error=failure;complete=error=="";
                stage=complete?title+" finished":"Task stopped";
                Draw("Activity");
                if(complete && success!=null)success();
            }));
        });
    }
    void GetApps(StackPanel p){
        var bar=new DockPanel();
        var go=Btn("Install selected",InstallSelected,"\uE896",true);
        var count=Text("",14,sub,true);
        Action refresh=()=>{go.IsEnabled=installs.Count>0&&!busy;count.Text=installs.Count+" selected";};
        Right(bar,go);Right(bar,Btn("Download",DownloadSelected,"",false,true));Right(bar,Btn("Clear",()=>{installs.Clear();Draw("Get apps");}));
        bar.Children.Add(count);refresh();p.Children.Add(Gap(bar,0,12));
        Note(p,"Install with WinGet or download installers for another PC. Windows apps open in Microsoft Store.");
        Browser(p,"Find an app",new[]{"All","Windows apps"}.Concat(packages.Select(c=>c[0])),packageGroup,x=>packageGroup=x,(list,group,q)=>{
            foreach(var pack in packages.Where(s=>(group=="All"||group==s[0]) && Matches(String.Join(" ",s),q))){
                string id=pack[2];
                list.Children.Add(Row(pack[1],pack[0]+"  /  "+id,Switch("Install "+pack[1],installs.Contains(id),on=>{
                    if(on)installs.Add(id);else installs.Remove(id);refresh();return true;
                })));
            }
            if(group=="All"||group=="Windows apps")foreach(string name in inbox.Where(x=>Matches(x,q))){
                string url="ms-windows-store://search/?query="+Uri.EscapeDataString(name);
                list.Children.Add(Row(name,"Windows apps",Btn("Store",()=>Open(url),"",false,true)));
            }
            if(list.Children.Count==0)Note(list,"Try a different app name.");
        });
    }
    static string WingetArgs(string id){
        if(!packages.Any(c=>c[2]==id))throw new InvalidDataException("Unknown package.");
        return "install --id "+id+" --exact --source winget";
    }
    static string DownloadArgs(string id,string folder){
        if(!packages.Any(c=>c[2]==id)||folder.Contains("\"")||folder.EndsWith("\\"))throw new InvalidDataException();
        return "download --id "+id+" --exact --source winget --download-directory \""+folder+"\"";
    }
    void DownloadSelected(){
        var queue=packages.Where(c=>installs.Contains(c[2])).ToArray();
        if(queue.Length==0){MessageBox.Show(this,"Select one or more apps first.");return;}
        string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\winget.exe");
        if(!File.Exists(exe)){MessageBox.Show(this,"Install App Installer from Microsoft Store first.");return;}
        using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description="Save offline installers in a new folder here"}){
            if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
            if(!IsSafeDirectory(picker.SelectedPath)||picker.SelectedPath.StartsWith(@"\\"))
                {MessageBox.Show(this,"Choose a local folder without links.");return;}
            string folder=Path.Combine(picker.SelectedPath,"Installers-"+Guid.NewGuid().ToString("N"));
            Confirm("Download selected apps?",String.Join(", ",queue.Select(c=>c[1]))+". Some installers still need internet. Find the folder in Activity when done.","Download",()=>TaskRun("Offline installers",log=>{
                Directory.CreateDirectory(folder);
                if(!IsSafeDirectory(folder))throw new IOException("Check the destination folder.");
                log(folder);
                int failed=0;
                foreach(var app in queue){
                    string target=Path.Combine(folder,app[2]);
                    log("Downloading "+app[1]);
                    using(var proc=Process.Start(new ProcessStartInfo(exe,DownloadArgs(app[2],target)){UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory})){
                        if(proc==null)throw new IOException("Couldn't start WinGet.");
                        proc.WaitForExit();
                        log(app[1]+" returned "+proc.ExitCode);
                        if(proc.ExitCode!=0)failed++;
                    }
                }
                if(failed!=0)throw new IOException(failed+" downloads failed. Check the folder and your WinGet version.");
            },()=>Confirm("Include these in setup media?","Use this download folder as the offline installers folder. Nothing will run automatically.","Use folder",()=>{
                mediaExtras=folder;mediaTab=true;Draw("Setup media");
            })));
        }
    }
    void InstallSelected(){
        var queue=packages.Where(c=>installs.Contains(c[2])).ToArray();
        if(busy||queue.Length==0)return;
        string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\winget.exe");
        if(!File.Exists(exe)){
            Confirm("WinGet is missing","Install or update App Installer in Microsoft Store, then try again.","Open Store",()=>Open("ms-windows-store://pdp/?ProductId=9NBLGGH4NNS1"));
            return;
        }
        Confirm("Install "+queue.Length+" apps?",String.Join(", ",queue.Select(c=>c[1]))+". Each installer may ask you to confirm its terms.","Install",()=>TaskRun("App installation",log=>{
            int failed=0;
            foreach(var app in queue){
                log("Installing "+app[1]);
                using(var proc=Process.Start(new ProcessStartInfo(exe,WingetArgs(app[2])){UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory})){
                    if(proc==null)throw new IOException("Couldn't start WinGet.");
                    proc.WaitForExit();log(app[1]+" returned "+proc.ExitCode);
                    if(proc.ExitCode!=0)failed++;
                    else Dispatcher.Invoke(new Action(()=>installs.Remove(app[2])));
                }
            }
            if(failed!=0)throw new IOException(failed+" installs need attention. Check the app list before retrying.");
        }));
    }

    void ReadComponents(){
        if(busy)return;
        if(!AdminReady){RequestAdmin();if(!AdminReady)return;}
        var next=new Dictionary<string,string>();
        TaskRun("Windows component scan",log=>{
            int status=AskWorker(10,line=>{
                var parts=line.Split('|');
                if(parts.Length==3 && parts[0]=="ITEM" && components.Any(x=>x[2]==parts[1]))next[parts[1]]=parts[2];
                else if(line.StartsWith("ERROR|"))log(line.Substring(6));
            });
            if(status!=0 || next.Count==0)throw new IOException("Couldn't read Windows features. Check administrator access.");
            log(next.Count+" supported components found.");
        },()=>{
            changes.Clear();componentState.Clear();
            foreach(var item in next)componentState.Add(item.Key,item.Value);
            Draw("Components");
        });
    }
    void Components(StackPanel p){
        var head=new WrapPanel();
        head.Children.Add(Btn(componentState.Count==0?"Check this PC":"Refresh",ReadComponents,"\uE72C",true));
        head.Children.Add(Btn("All features",()=>Open(Path.Combine(Environment.SystemDirectory,"OptionalFeatures.exe"))));
        head.Children.Add(Btn("All capabilities",()=>Open("ms-settings:optionalfeatures")));
        p.Children.Add(Gap(head,0,14));
        Note(p,"Check this PC to see what’s installed. Refresh clears your choices. Some components need a restart or a Windows download.");
        if(componentState.Count==0)return;
        var go=Btn("Review changes",ApplyComponents,"",true);
        Action update=()=>{go.IsEnabled=changes.Count>0;go.Width=200;go.Content=Text("Review changes ("+changes.Count+")",14,onPrimary,true);};
        update();go.HorizontalAlignment=HorizontalAlignment.Left;p.Children.Add(Gap(go,0,14));
        Browser(p,"Search Windows components",new[]{"All","Feature","Capability"},componentGroup,x=>componentGroup=x,(list,g,q)=>{
            for(int i=0;i<components.Length;i++){
                int slot=i;
                var item=components[i];string state;
                if((g!="All" && g!=item[0])||!Matches(String.Join(" ",item),q)||!componentState.TryGetValue(item[2],out state))continue;
                bool add=state.StartsWith("Disabled")||state=="NotPresent";
                FrameworkElement button=add||state=="Installed"||state=="Enabled"?Switch(item[1],changes.ContainsKey(i),on=>{
                    if(on)changes[slot]=add;else changes.Remove(slot);update();return true;
                },add?"Install":"Remove","Keep"):null;
                list.Children.Add(Row(item[1],item[0]+"  /  "+state,button));
            }
            if(list.Children.Count==0)Note(list,"No supported components match this search.");
        });
    }
    void ApplyComponents(){
        if(busy||changes.Count==0)return;
        var queue=changes.OrderBy(x=>x.Key).ToArray();
        Func<KeyValuePair<int,bool>,string> label=x=>(x.Value?"Install ":"Remove ")+components[x.Key][1];
        Confirm("Change Windows features?",String.Join(", ",queue.Select(label))+". Removing a feature can stop apps that depend on it. Check your backups first.","Apply",()=>{
            if(!AdminReady){RequestAdmin();if(!AdminReady)return;}
            changes.Clear();componentState.Clear();
            TaskRun("Windows components",log=>{
                foreach(var x in queue){
                    log(label(x));
                    int code=AskWorker(20+2*x.Key+(x.Value?0:1),line=>log(line));
                    if(code!=0)throw new IOException("Couldn't finish "+label(x)+". Refresh before trying again.");
                    log("Done");
                }
            });
        });
    }
}
