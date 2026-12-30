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
                var preview=new Window{Title="Autounattend.xml",Owner=this,Width=730,Height=560,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                    Content=new TextBox{IsReadOnly=true,Text=doc.ToString(),Background=B(surface),Foreground=B(ink),Padding=new Thickness(18),
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto}};
                preview.SourceInitialized+=delegate{TintCaption(preview);};preview.ShowDialog();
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
            Draw("Setup media",DrawReason.LocalControl);
        },"",false,true)));
    }
    void SetupPage(StackPanel p){
        var tabs=Segmented(new[]{"Answer file","Installation media"},mediaTab?1:0,idx=>{
            mediaTab=idx==1;
            Draw("Setup media",DrawReason.LocalControl);
        });
        p.Children.Add(Gap(tabs,0,14));
        if(mediaTab){
            Note(p,"Mount a Windows ISO first. Ripple copies it into a new folder with your answer file. Allow room for two copies if you want an ISO.");
            var group=Stack();
            FolderRow(group,"Windows source","Mounted drive or extracted setup folder",mediaSource,v=>mediaSource=v);
            FolderRow(group,"Destination","Choose a separate local folder",mediaOutput,v=>mediaOutput=v);
            FolderRow(group,"Drivers","Optional. Windows Setup can load drivers here. Use only trusted driver packages.",mediaDrivers,v=>mediaDrivers=v);
            Toggle(group,"Include drivers from this PC","Copy installed third-party drivers. Only use with matching hardware.",localDrivers,v=>localDrivers=v);
            FolderRow(group,"Offline installers","Optional. Copies the entire folder into Extras for manual installation.",mediaExtras,v=>mediaExtras=v);
            Toggle(group,"Include Ripple and my profile","Open the portable app after setup and load My settings.ripple to review settings and apps.",addProfile,v=>addProfile=v);
            Toggle(group,"Build a bootable ISO","For x64 Windows media. Requires the Windows ADK deployment tools.",makeIso,v=>makeIso=v);
            ApplyGroup(group);
            p.Children.Add(group);
            var build=Btn("Build media",BuildMedia,"\uE896",true);
            build.HorizontalAlignment=HorizontalAlignment.Left;
            p.Children.Add(Gap(build,10));
            return;
        }
        Note(p,"Choose defaults for a fresh Windows install. You still choose the disk, create your account and review the license yourself.");
        string[] arches={"amd64","arm64","x86"};
        int activeArch=Array.IndexOf(arches,setupArch);
        if(activeArch<0) activeArch=0;
        var archGroup=Segmented(new[]{"x64","arm64","x86"},activeArch,idx=>{
            setupArch=arches[idx];
            Draw("Setup media",DrawReason.LocalControl);
        });
        p.Children.Add(Gap(archGroup,0,12));
        var split=new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.6,GridUnitType.Star)});
        split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(14)});
        split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var fields=Stack();
        var details=Text("",13,sub);
        Action refresh=()=>details.Text="Language   "+setupLanguage+"\nRegion   "+setupLocale+"\nEdition   "+(setupEdition.Trim()==""?"Choose later":setupEdition)+"\nPC name   "+(setupName.Trim()==""?"Choose later":setupName);
        Action<string,string,string,Action<string>> field=(name,hint,text,edit)=>{
            fields.Children.Add(Row(name,hint,OutlinedField(name,text,v=>{edit(v);refresh();},172)));
        };
        field("Setup language","e.g. en-US",setupLanguage,v=>setupLanguage=v);
        field("Region","e.g. en-IN",setupLocale,v=>setupLocale=v);
        field("System locale","Blank uses region",setupSystemLocale,v=>setupSystemLocale=v);
        field("Keyboard locale","Blank uses region",setupKeyboard,v=>setupKeyboard=v);
        field("Edition","e.g. Windows 11 Pro",setupEdition,v=>setupEdition=v);
        field("Computer name","Up to 15 chars",setupName,v=>setupName=v);
        field("Time zone","Blank to skip",setupZone,v=>setupZone=v);
        Toggle(fields,"Turn off Express settings","Skip Windows Express defaults during first setup.",disableExpress,v=>disableExpress=v);
        Toggle(fields,"Skip manufacturer registration","Hide the optional device registration page.",skipRegistration,v=>skipRegistration=v);
        ApplyGroup(fields);
        Grid.SetColumn(fields,0);
        split.Children.Add(fields);
        // Right summary & action card.
        var summary=Stack();
        summary.Children.Add(Text("Answer file summary",14,primary,true));
        summary.Children.Add(Gap(Text("Architecture: "+(setupArch=="amd64"?"x64":setupArch),13,ink),10,4));
        refresh();summary.Children.Add(details);
        summary.Children.Add(Gap(Text("Disk layout and account creation stay manual in Windows Setup.",12,sub),12,16));
        var saveBtn=Btn("Save XML",()=>ShowAnswer(true),"\uE74E",true);
        saveBtn.HorizontalContentAlignment=HorizontalAlignment.Center;
        summary.Children.Add(saveBtn);
        var prevBtn=Btn("Preview",()=>ShowAnswer(false),"",false,true);
        prevBtn.HorizontalContentAlignment=HorizontalAlignment.Center;
        summary.Children.Add(Gap(prevBtn,8,0));
        var summaryCard=Box(surface,ShapeXXL,summary,20,18);
        summaryCard.VerticalAlignment=VerticalAlignment.Top;
        Grid.SetColumn(summaryCard,2);
        split.Children.Add(summaryCard);
        p.Children.Add(split);
    }
    static void CheckFolder(string input,string output){
        if(!IsSafeDirectory(input)||!IsSafeDirectory(output)||input.StartsWith(@"\\")||output.StartsWith(@"\\")||
            (output.TrimEnd('\\')+"\\").StartsWith(input.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose local folders without links. Keep the destination outside all source folders.");
    }
    sealed class MediaCopy {
        readonly System.Collections.Generic.Stack<Action> undo=new System.Collections.Generic.Stack<Action>();
        readonly byte[] buffer=new byte[1024*1024];
        public void Folder(string path){
            CheckStop();
            if(Directory.Exists(path)||!IsSafeDirectory(Path.GetDirectoryName(path)))throw new IOException("Choose a fresh local folder.");
            Directory.CreateDirectory(path);
            if(!IsSafeDirectory(path))throw new IOException("Check the destination.");
            undo.Push(()=>{if(IsSafeDirectory(path))Directory.Delete(path,false);});
        }
        public void Write(string path,Action<Stream> write){
            CheckStop();
            if(!IsSafeDirectory(Path.GetDirectoryName(path)))throw new IOException("Check the destination.");
            using(var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                try {write(target);}
                finally {
                    target.Flush();
                    long size=target.Length;
                    target.Close();
                    DateTime stamp=File.GetLastWriteTimeUtc(path);
                    undo.Push(()=>{
                        var info=new FileInfo(path);
                        if(IsSafeDirectory(info.DirectoryName)&&info.Exists&&(info.Attributes&FileAttributes.ReparsePoint)==0
                            &&info.Length==size&&info.LastWriteTimeUtc==stamp)File.Delete(path);
                    });
                }
            }
        }
        public void Copy(string source,string target){
            using(var file=File.OpenRead(source)){
                Write(target,dest=>{
                    int count;
                    while((count=file.Read(buffer,0,buffer.Length))!=0){
                        CheckStop();dest.Write(buffer,0,count);
                    }
                });
            }
        }
        public void Tree(string from,string to){
            if(!IsSafeDirectory(from))throw new IOException("Use a folder without links.");
            Folder(to);
            foreach(var item in new DirectoryInfo(from).EnumerateFileSystemInfos()){
                CheckStop();
                if((item.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Links cannot be included in installation media.");
                string path=Path.Combine(to,item.Name);
                if(item is DirectoryInfo)Tree(item.FullName,path);
                else Copy(item.FullName,path);
            }
        }
        public void Rollback(Action<string> say){
            // Only remove files created during this operation. Never recurse through the destination.
            foreach(Action step in undo){
                try {step();}
                catch(IOException){say("Kept a changed or busy item.");}
                catch(UnauthorizedAccessException){say("Kept a protected item.");}
            }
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
    static void CopyDrivers(string media,Action<string> say,MediaCopy files){
        string store=Path.Combine(Environment.SystemDirectory,@"DriverStore\FileRepository");
        var sources=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var paths=new System.Collections.Generic.List<string>();
        say("Reading installed drivers");
        int result=AskWorker(11,line=>{if(line.StartsWith("DRIVER|"))paths.Add(line.Substring(7));});
        if(result!=0||paths.Count==0)throw new IOException("Couldn't find third-party driver packages. Try a driver folder instead.");
        foreach(string path in paths)sources.Add(DriverFolder(path,store));
        string output=Path.Combine(media,"$WinPEDriver$");
        if(Directory.Exists(output))throw new IOException("This media already has a driver folder.");
        files.Folder(output);
        foreach(string dir in sources){
            say("Adding "+Path.GetFileName(dir));
            files.Tree(dir,Path.Combine(output,Path.GetFileName(dir)));
        }
    }
    static string Oscdimg(){
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            @"Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\amd64\Oscdimg\oscdimg.exe");
    }
    static string StageMedia(string source,string output,string drivers,string extras,string profile,XDocument answer,bool iso,bool exportDrivers,Action<string> say){
        string root=Path.Combine(output,"Ripple-"+Guid.NewGuid().ToString("N"));
        string media=Path.Combine(root,"Media");
        var files=new MediaCopy();
        try{
            files.Folder(root);
            say("Copying Windows files to "+media);
            files.Tree(source,media);
            files.Write(Path.Combine(media,"Autounattend.xml"),file=>answer.Save(file));
            if(exportDrivers)CopyDrivers(media,say,files);
            if(drivers!=""){say("Adding drivers");files.Tree(drivers,Path.Combine(media,"$WinPEDriver$"));}
            if(extras!=""){say("Adding installers");files.Tree(extras,Path.Combine(media,"Extras"));}
            if(profile!=""){
                string portable=Path.Combine(media,"Ripple");
                if(Directory.Exists(portable))throw new IOException("A Ripple folder already exists on this media.");
                files.Folder(portable);
                string program=System.Reflection.Assembly.GetExecutingAssembly().Location;
                files.Copy(program,Path.Combine(portable,"RippleWindows.exe"));
                foreach(string name in new[]{"Roboto-Regular.ttf","Roboto-Medium.ttf","Roboto-LICENSE.txt"})
                    files.Copy(Path.Combine(Path.GetDirectoryName(program),name),Path.Combine(portable,name));
                files.Write(Path.Combine(portable,"My settings.ripple"),stream=>{var writer=new StreamWriter(stream);writer.Write(profile);writer.Flush();});
                say("Saved Ripple and your profile.");
            }
            CheckStop();
            if(!iso)return media;
            say("Building Ripple.iso");
            var info=new ProcessStartInfo(Oscdimg(),@"-m -o -u2 -udfver102 -bootdata:2#p0,e,bMedia\boot\etfsboot.com#pEF,e,bMedia\efi\microsoft\boot\efisys.bin Media Ripple.iso"){
                UseShellExecute=false,WorkingDirectory=root,CreateNoWindow=true};
            using(var job=Process.Start(info)){
                job.WaitForExit();
                if(job.ExitCode!=0||!File.Exists(Path.Combine(root,"Ripple.iso")))throw new IOException("ISO creation failed. Your copied files are still available.");
            }
            return media;
        }catch(OperationCanceledException){
            say("Removing files staged by this run.");
            files.Rollback(say);
            throw;
        }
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
