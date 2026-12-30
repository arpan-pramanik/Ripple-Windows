using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using Microsoft.Win32;

partial class RippleWindows {
    string setupArch="amd64", setupLanguage="en-US", setupLocale=CultureInfo.CurrentCulture.Name;
    string setupKeyboard="", setupEdition="", setupName="", setupZone=TimeZoneInfo.Local.Id;
    string mediaSource="",mediaDrivers="",mediaExtras="",mediaOutput="";
    bool skipRegistration,disableExpress,makeIso,mediaTab,addProfile,localDrivers;
    string setupSystemLocale="";
    static string Locale(string name){
        var culture=CultureInfo.GetCultureInfo(name.Trim());
        if(culture.IsNeutralCulture||culture.Name.Length==0)throw new ArgumentException("Enter a region code like en-IN.");
        return culture.Name;
    }
    XDocument Answer(){
        string lang=Locale(setupLanguage),region=Locale(setupLocale);
        string systemRegion=String.IsNullOrWhiteSpace(setupSystemLocale)?region:Locale(setupSystemLocale);
        string keyboard=String.IsNullOrWhiteSpace(setupKeyboard)?region:Locale(setupKeyboard);
        string host=setupName.Trim(),edition=setupEdition.Trim();
        if(host!=""&&!Regex.IsMatch(host,@"\A(?![0-9-]+\z)[a-zA-Z0-9][a-zA-Z0-9-]{0,14}\z"))
            throw new ArgumentException("Use up to 15 letters, numbers and hyphens with at least one letter.");
        if(!new[]{"amd64","arm64","x86"}.Contains(setupArch))throw new ArgumentException("Check the architecture.");
        if(setupZone!="")TimeZoneInfo.FindSystemTimeZoneById(setupZone);
        XNamespace u="urn:schemas-microsoft-com:unattend", w="http://schemas.microsoft.com/WMIConfig/2002/State";
        Func<string,XElement> component=name=>new XElement(u+"component",new XAttribute("name","Microsoft-Windows-"+name),
            new XAttribute("processorArchitecture",setupArch),new XAttribute("publicKeyToken","31bf3856ad364e35"),
            new XAttribute("language","neutral"),new XAttribute("versionScope","nonSxS"));
        Func<string,XElement> pass=name=>new XElement(u+"settings",new XAttribute("pass",name));
        var root=new XElement(u+"unattend",new XAttribute(XNamespace.Xmlns+"wcm",w.NamespaceName));
        var pe=pass("windowsPE");root.Add(pe);
        var entry=component("International-Core-WinPE");
        entry.Add(new XElement(u+"SetupUILanguage",new XElement(u+"UILanguage",lang)));
        var local=component("International-Core");
        foreach(var c in new[]{entry,local})c.Add(new XElement(u+"InputLocale",keyboard),new XElement(u+"SystemLocale",systemRegion),
            new XElement(u+"UILanguage",lang),new XElement(u+"UserLocale",region));
        pe.Add(entry);
        if(edition!=""){
            var setup=component("Setup");
            var match=new XElement(u+"MetaData",new XAttribute(w+"action","add"),new XElement(u+"Key","/IMAGE/NAME"),new XElement(u+"Value",edition));
            setup.Add(new XElement(u+"ImageInstall",new XElement(u+"OSImage",new XElement(u+"InstallFrom",match))));
            pe.Add(setup);
        }
        if(host!=""||setupZone!=""){
            var settings=pass("specialize");var shell=component("Shell-Setup");
            if(host!="")shell.Add(new XElement(u+"ComputerName",host));
            if(setupZone!="")shell.Add(new XElement(u+"TimeZone",setupZone));
            settings.Add(shell);root.Add(settings);
        }
        var welcome=pass("oobeSystem");welcome.Add(local);
        if(skipRegistration||disableExpress){
            var shell=component("Shell-Setup");
            var oobe=new XElement(u+"OOBE");
            if(skipRegistration)oobe.Add(new XElement(u+"HideOEMRegistrationScreen",true));
            if(disableExpress)oobe.Add(new XElement(u+"ProtectYourPC",3));
            shell.Add(oobe);welcome.Add(shell);
        }
        root.Add(welcome);
        return new XDocument(root);
    }
    void ShowAnswer(bool save){
        try{
            var doc=Answer();
            if(save){
                var d=new SaveFileDialog{Filter="Windows answer file|*.xml",FileName="Autounattend.xml"};
                if(d.ShowDialog(this)==true)doc.Save(d.FileName);
            }else{
                new Window{Title="Autounattend.xml",Owner=this,Width=730,Height=560,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                    Content=new TextBox{IsReadOnly=true,Text=doc.ToString(),Background=B(surface),Foreground=B(ink),Padding=new Thickness(18),
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto}}.ShowDialog();
            }
        }catch(Exception e){MessageBox.Show(this,e.Message,"Check setup choices");}
    }
    void FolderRow(StackPanel p,string title,string desc,string value,Action<string> change){
        p.Children.Add(Row(title,value==""?desc:value,Btn(value==""?"Browse":"Clear",()=>{
            if(value!="")change("");
            else using(var d=new System.Windows.Forms.FolderBrowserDialog{Description=title}){
                if(d.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                change(d.SelectedPath);
            }
            Draw("Setup media");
        },"",false,true)));
    }
    void SetupPage(StackPanel p){
        var tabs=Stack(true);
        tabs.Children.Add(Btn("Answer file",()=>{mediaTab=false;Draw("Setup media");},"",!mediaTab,mediaTab));
        tabs.Children.Add(Gap(Btn("Installation media",()=>{mediaTab=true;Draw("Setup media");},"",mediaTab,!mediaTab),0,0,8));
        p.Children.Add(Gap(tabs,0,16));
        if(mediaTab){
            Note(p,"Mount a Windows ISO first. Ripple copies it into a new folder with your answer file. Allow room for two copies if you want an ISO.");
            FolderRow(p,"Windows source","Mounted drive or extracted setup folder",mediaSource,v=>mediaSource=v);
            FolderRow(p,"Destination","Choose a separate local folder",mediaOutput,v=>mediaOutput=v);
            FolderRow(p,"Drivers","Optional. Windows Setup can load drivers here. Use only trusted driver packages.",mediaDrivers,v=>mediaDrivers=v);
            Toggle(p,"Include drivers from this PC","Copy installed third-party drivers. Only use with matching hardware.",localDrivers,v=>localDrivers=v);
            FolderRow(p,"Offline installers","Optional. Copies the entire folder into Extras for manual installation.",mediaExtras,v=>mediaExtras=v);
            Toggle(p,"Include Ripple and my profile","Open the portable app after setup and load My settings.ripple to review settings and apps.",addProfile,v=>addProfile=v);
            Toggle(p,"Build a bootable ISO","For x64 Windows media. Requires the Windows ADK deployment tools.",makeIso,v=>makeIso=v);
            p.Children.Add(Gap(Btn("Build media",BuildMedia,"\uE896",true),16));
            return;
        }
        Note(p,"Choose defaults for a fresh Windows install. You still choose the disk, create your account and review the license yourself.");
        var chips=Stack(true);
        foreach(string arch in new[]{"amd64","arm64","x86"}){
            string a=arch;
            chips.Children.Add(Gap(Btn(a=="amd64"?"x64":a,()=>{setupArch=a;Draw("Setup media");},"",a==setupArch,a!=setupArch),0,10,0,6));
        }
        p.Children.Add(chips);
        Action<string,string,string,Action<string>> field=(name,hint,text,edit)=>{
            var input=Field(name,text,edit);input.Width=185;input.Background=B(bg);
            p.Children.Add(Row(name,hint,Box(bg,10,input,3,1)));
        };
        field("Setup language","Match the installation image, e.g. en-US.",setupLanguage,v=>setupLanguage=v);
        field("Region","Date and number formats, e.g. en-IN.",setupLocale,v=>setupLocale=v);
        field("System locale","For older apps. Leave blank to use the region.",setupSystemLocale,v=>setupSystemLocale=v);
        field("Keyboard locale","Leave blank to use the region.",setupKeyboard,v=>setupKeyboard=v);
        field("Edition","Optional. Exact image name, e.g. Windows 11 Pro.",setupEdition,v=>setupEdition=v);
        field("Computer name","Optional. Up to 15 characters.",setupName,v=>setupName=v);
        field("Time zone","Windows time zone ID. Leave blank to skip.",setupZone,v=>setupZone=v);
        Toggle(p,"Turn off Express settings","Skip the Windows Express defaults during first setup.",disableExpress,v=>disableExpress=v);
        Toggle(p,"Skip manufacturer registration","Hide the optional device registration page during setup.",skipRegistration,v=>skipRegistration=v);
        var actions=Stack(true);actions.Children.Add(Btn("Save XML",()=>ShowAnswer(true),"\uE74E",true));
        actions.Children.Add(Btn("Preview",()=>ShowAnswer(false)));p.Children.Add(Gap(actions,16));
    }
    static void CheckFolder(string input,string output){
        if(!IsSafeDirectory(input)||!IsSafeDirectory(output)||input.StartsWith(@"\\")||output.StartsWith(@"\\")||
            (output.TrimEnd('\\')+"\\").StartsWith(input.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose local folders without links. Keep the destination outside all source folders.");
    }
    static void CopyTree(string from,string to){
        if(!IsSafeDirectory(from)||Directory.Exists(to))throw new IOException("Use a fresh folder without links.");
        Directory.CreateDirectory(to);
        if(!IsSafeDirectory(to))throw new IOException("Check the destination.");
        foreach(var item in new DirectoryInfo(from).EnumerateFileSystemInfos()){
            if((item.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Links cannot be included in installation media.");
            string path=Path.Combine(to,item.Name);
            if(item is DirectoryInfo)CopyTree(item.FullName,path);
            else File.Copy(item.FullName,path,false);
        }
    }
    // The worker reads the inventory. File copies use the signed-in account.
    static string DriverFolder(string inf,string store){
        if(!inf.EndsWith(".inf",StringComparison.OrdinalIgnoreCase)||
            !String.Equals(Path.GetFullPath(inf),inf,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unexpected driver path.");
        var folder=new FileInfo(inf).Directory;
        if(folder==null||folder.Parent==null||!String.Equals(folder.Parent.FullName,store,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Driver is outside the Windows driver store.");
        return folder.FullName;
    }
    static void CopyDrivers(string media,Action<string> say){
        string store=Path.Combine(Environment.SystemDirectory,@"DriverStore\FileRepository");
        var sources=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var paths=new System.Collections.Generic.List<string>();
        say("Reading installed drivers");
        int result=AskWorker(11,line=>{if(line.StartsWith("DRIVER|"))paths.Add(line.Substring(7));});
        if(result!=0||paths.Count==0)throw new IOException("Couldn't find third-party driver packages. Try a driver folder instead.");
        foreach(string path in paths)sources.Add(DriverFolder(path,store));
        string output=Path.Combine(media,"$WinPEDriver$");
        if(Directory.Exists(output))throw new IOException("This media already has a driver folder.");
        Directory.CreateDirectory(output);
        foreach(string dir in sources){
            say("Adding "+Path.GetFileName(dir));
            CopyTree(dir,Path.Combine(output,Path.GetFileName(dir)));
        }
    }
    static string Oscdimg(){
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            @"Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\amd64\Oscdimg\oscdimg.exe");
    }
    static string StageMedia(string source,string output,string drivers,string extras,string profile,XDocument answer,bool iso,bool exportDrivers,Action<string> say){
        string root=Path.Combine(output,"Ripple-"+Guid.NewGuid().ToString("N"));
        string media=Path.Combine(root,"Media");
        say("Copying Windows files to "+media);
        CopyTree(source,media);
        using(var file=new FileStream(Path.Combine(media,"Autounattend.xml"),FileMode.CreateNew))answer.Save(file);
        if(exportDrivers)CopyDrivers(media,say);
        if(drivers!=""){say("Adding drivers");CopyTree(drivers,Path.Combine(media,"$WinPEDriver$"));}
        if(extras!=""){say("Adding installers");CopyTree(extras,Path.Combine(media,"Extras"));}
        if(profile!=""){
            string portable=Path.Combine(media,"Ripple");
            if(Directory.Exists(portable))throw new IOException("A Ripple folder already exists on this media.");
            Directory.CreateDirectory(portable);
            string program=System.Reflection.Assembly.GetExecutingAssembly().Location;
            File.Copy(program,Path.Combine(portable,"RippleWindows.exe"));
            foreach(string name in new[]{"Roboto-Regular.ttf","Roboto-Medium.ttf","Roboto-LICENSE.txt"})
                File.Copy(Path.Combine(Path.GetDirectoryName(program),name),Path.Combine(portable,name));
            using(var s=new StreamWriter(new FileStream(Path.Combine(portable,"My settings.ripple"),FileMode.CreateNew)))s.Write(profile);
            say("Saved Ripple and your profile.");
        }
        if(!iso)return media;
        say("Building Ripple.iso");
        var info=new ProcessStartInfo(Oscdimg(),@"-m -o -u2 -udfver102 -bootdata:2#p0,e,bMedia\boot\etfsboot.com#pEF,e,bMedia\efi\microsoft\boot\efisys.bin Media Ripple.iso"){
            UseShellExecute=false,WorkingDirectory=root,CreateNoWindow=true};
        using(var job=Process.Start(info)){
            job.WaitForExit();
            if(job.ExitCode!=0||!File.Exists(Path.Combine(root,"Ripple.iso")))throw new IOException("ISO creation failed. Your copied files are still available.");
        }
        return media;
    }
    void BuildMedia(){
        try{
            var answer=Answer();
            string source=mediaSource,output=mediaOutput,drivers=mediaDrivers,extras=mediaExtras,profile=addProfile?ExportPlan(false):"";
            bool iso=makeIso,exportDrivers=localDrivers;
            if(exportDrivers&&drivers!="")throw new IOException("Choose a driver folder or include drivers from this PC, one at a time.");
            if(exportDrivers&&!AdminReady){RequestAdmin();if(!AdminReady)return;}
            CheckFolder(source,output);
            if(!File.Exists(Path.Combine(source,"setup.exe"))||!File.Exists(Path.Combine(source,@"sources\boot.wim"))||
                File.Exists(Path.Combine(source,"Autounattend.xml")))throw new IOException("Choose Windows installation media without an existing answer file.");
            foreach(string folder in new[]{drivers,extras}.Where(x=>x!=""))CheckFolder(folder,output);
            if(iso&&(setupArch!="amd64"||!File.Exists(Oscdimg())||!File.Exists(Path.Combine(source,@"boot\etfsboot.com"))||
                !File.Exists(Path.Combine(source,@"efi\microsoft\boot\efisys.bin"))))throw new IOException("ISO creation needs x64 boot files and the ADK deployment tools. Turn it off to build a folder.");
            Confirm("Copy setup files?","The new folder will include your setup choices and the entire contents of each selected folder. Keep Ripple open while it works.","Build",()=>TaskRun("Build media",say=>{
                StageMedia(source,output,drivers,extras,profile,answer,iso,exportDrivers,say);
            }));
        }catch(Exception e){MessageBox.Show(this,e.Message,"Setup media");}
    }
}
