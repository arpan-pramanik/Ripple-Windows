using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class RippleWindows {
    class DesktopApp {
        public string id,name,version,publisher,scope,product;
        public bool Same(DesktopApp other){
            return id==other.id&&name==other.name&&publisher==other.publisher&&version==other.version&&product==other.product;
        }
    }
    const string uninstallKey=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    static string RegistryText(RegistryKey key,string name){
        string raw=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
        if(String.IsNullOrWhiteSpace(raw)||raw.Length>240||raw.Any(Char.IsControl))return "";
        return raw.Trim();
    }
    static bool HiddenProgram(RegistryKey key){
        return Equals(key.GetValue("SystemComponent"),1)||Equals(key.GetValue("NoRemove"),1)||
            RegistryText(key,"ParentKeyName")!=""||RegistryText(key,"ReleaseType").IndexOf("Update",StringComparison.OrdinalIgnoreCase)>=0;
    }
    static List<DesktopApp> InstalledPrograms(bool cancellable=false){
        var found=new List<DesktopApp>();
        var views=Environment.Is64BitOperatingSystem?new[]{RegistryView.Registry64,RegistryView.Registry32}:new[]{RegistryView.Registry32};
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        foreach(var view in views){
            if(cancellable)CheckStop();
            try{
                using(var root=RegistryKey.OpenBaseKey(hive,view))
                using(var entries=root.OpenSubKey(uninstallKey,false)){
                    if(entries==null)continue;
                    foreach(string subkey in entries.GetSubKeyNames()){
                        if(cancellable)CheckStop();
                        try{
                            using(var key=entries.OpenSubKey(subkey,false)){
                                if(key==null||HiddenProgram(key))continue;
                                string name=RegistryText(key,"DisplayName");
                                if(name==""||name.StartsWith("Ripple Windows",StringComparison.OrdinalIgnoreCase))continue;
                                Guid guid;
                                string product=Equals(key.GetValue("WindowsInstaller"),1)&&Guid.TryParseExact(subkey,"B",out guid)?
                                    guid.ToString("B").ToUpperInvariant():"";
                                // Never interpret command lines stored in the registry.
                                if(product==""&&!key.GetValueNames().Contains("UninstallString",StringComparer.OrdinalIgnoreCase))continue;
                                found.Add(new DesktopApp{id=hive.ToString()+"/"+subkey,name=name,product=product,
                                    version=RegistryText(key,"DisplayVersion"),publisher=RegistryText(key,"Publisher"),
                                    scope=hive==RegistryHive.CurrentUser?"This account":"All users"});
                            }
                        }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(IOException){}
                    }
                }
            }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(IOException){}
        }
        return found.GroupBy(x=>new{x.id,x.name,x.version,x.publisher,x.product}).Select(g=>g.First()).OrderBy(x=>x.name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    [DllImport("msi.dll",CharSet=CharSet.Unicode)]
    static extern uint MsiGetProductInfo(string product,string property,StringBuilder value,ref uint length);
    static bool IsKnownMsi(DesktopApp app){
        Guid id;
        if(!Guid.TryParseExact(app.product,"B",out id))return false;
        uint size=512;
        var value=new StringBuilder((int)size);
        return MsiGetProductInfo(app.product,"InstalledProductName",value,ref size)==0&&value.ToString()==app.name;
    }
    static bool ExactName(string name){
        return !String.IsNullOrWhiteSpace(name)&&name.Length<=240&&name[0]!='-'&&name[0]!='/'&&
            !name.Contains("\"")&&!name.Contains("\\")&&!name.Any(Char.IsControl);
    }
    static string RemoveArguments(string name){
        if(!ExactName(name))throw new InvalidDataException("Use Windows Settings to remove this app.");
        return "uninstall --name \""+name+"\" --exact --source winget --interactive";
    }
    static string PackageManager(){
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\winget.exe");
    }
    void Uninstall(DesktopApp item){
        Confirm("Uninstall "+item.name+"?",String.Join("  /  ",new[]{item.publisher,item.version,item.scope}.Where(x=>x!=""))+
            "\n\nSave your work and back up local data first. The uninstaller may erase files and settings. Once it opens, use its own Cancel button if available. Ripple can't undo an uninstall.",
            "Uninstall",()=>TaskRun("Uninstall "+item.name,log=>{
                var list=InstalledPrograms(true);
                if(!list.Any(item.Same))throw new IOException("The app changed. Refresh the list before continuing.");
                bool msi=IsKnownMsi(item);
                if(!msi&&(!ExactName(item.name)||list.Count(x=>String.Equals(x.name,item.name,StringComparison.OrdinalIgnoreCase))!=1||!File.Exists(PackageManager())))
                    throw new IOException("Use Installed apps in Windows Settings to choose the correct copy.");
                string exe=msi?Path.Combine(Environment.SystemDirectory,"msiexec.exe"):PackageManager();
                string args=msi?"/x "+item.product+" /norestart":RemoveArguments(item.name);
                log("Opening "+(msi?"Windows Installer":"WinGet")+" for "+item.name);
                CheckStop();
                using(var job=Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory})){
                    if(job==null)throw new IOException("Could not start the uninstaller.");
                    job.WaitForExit();
                    log("Exit code "+job.ExitCode);
                    if(job.ExitCode==1602)throw new OperationCanceledException();
                    if(job.ExitCode==3010){log("Restart Windows to finish.");return;}
                    if(job.ExitCode!=0)throw new IOException("Uninstall did not complete. Try Installed apps in Windows Settings.");
                }
                if(InstalledPrograms(true).Any(item.Same))throw new IOException("Windows still lists this version. Check the uninstaller before trying again.");
                log("Windows no longer lists "+item.name+" "+item.version);
            },()=>{needsScan=true;scanned=false;Draw("Uninstall");}));
    }
    string programGroup="All";
    int listRequest;
    void UninstallPage(StackPanel p){
        var toolbar=new WrapPanel();
        toolbar.Children.Add(Btn("Refresh",()=>Draw("Uninstall",DrawReason.LocalControl),"\uE72C",false,true));
        toolbar.Children.Add(Btn("Windows apps",()=>Draw("Apps")));
        toolbar.Children.Add(Btn("Installed apps in Settings",()=>Open("ms-settings:appsfeatures")));
        p.Children.Add(Gap(toolbar,0,10));
        Note(p,"Desktop apps for this account and this PC. For Store apps or anything missing, open Installed apps in Settings.");
        var results=Stack();p.Children.Add(results);
        Note(results,"Reading installed apps…");
        int request=++listRequest;
        ThreadPool.QueueUserWorkItem(delegate{
            List<DesktopApp> programs=null;
            try{programs=InstalledPrograms();}catch(Exception ex){Debug.WriteLine(ex.Message);}
            Dispatcher.BeginInvoke(new Action(()=>{
                if(page!="Uninstall"||request!=listRequest)return;
                results.Children.Clear();
                if(programs==null){Note(results,"Couldn’t read installed apps. Refresh the list or open Windows Settings.");return;}
                ProgramList(results,programs);
            }));
        });
    }
    void ProgramList(StackPanel results,List<DesktopApp> programs){
        bool winget=File.Exists(PackageManager());
        Browser(results,"Find an app or publisher",new[]{"All","This account","All users"},programGroup,x=>programGroup=x,(list,group,q)=>{
            var shown=programs.Where(x=>(group=="All"||group==x.scope)&&Matches(x.name+" "+x.publisher+" "+x.version,q)).ToList();
            if(shown.Count==0){Note(list,"No matching desktop apps.");return;}
            Label(list,Summary(shown.Count,"desktop app","desktop apps"));
            var rows=Stack();list.Children.Add(rows);
            Action<int> show=null;
            show=offset=>{
                if(list.Children.Count>2)list.Children.RemoveAt(2);
                foreach(var entry in shown.Skip(offset).Take(20)){
                    var item=entry;
                    bool can=item.product!=""||(winget&&ExactName(item.name)&&programs.Count(x=>String.Equals(x.name,item.name,StringComparison.OrdinalIgnoreCase))==1);
                    var button=can?Btn("Uninstall",()=>Uninstall(item),"",false,true):Btn("Settings",()=>Open("ms-settings:appsfeatures"),"",false,true);
                    rows.Children.Add(Row(item.name,String.Join("  /  ",new[]{item.publisher,item.version,item.scope}.Where(x=>x!="")),button));
                }
                ApplyGroup(rows);
                if(offset+20<shown.Count)list.Children.Add(Gap(Btn("Show more",()=>show(offset+20)),12));
            };
            show(0);
        });
    }
}
