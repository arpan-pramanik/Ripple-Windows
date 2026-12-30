using System;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading;

partial class RippleWindows {
    // Update the download, length and hash together after checking the Microsoft release.
    sealed class SetupFile {
        internal readonly string url,name,hash;
        internal readonly int length;
        internal SetupFile(string origin,string filename,int size,string digest){
            name=filename;url=origin+filename;length=size;hash=digest;
        }
    }
    const string AppInstallerSource="https://github.com/microsoft/winget-cli/releases/download/v1.30.320/";
    static readonly SetupFile Framework48=new SetupFile(
        "https://download.microsoft.com/download/f/3/a/f3a6af84-da23-40a5-8d1c-49cc10c8e76f/",
        "NDP48-x86-x64-AllOS-ENU.exe",121346568,"0A3A390C47E639D0F7FC65B21195FEE6B7F65B066F80F70C60FAB191D14B7E40");
    static readonly SetupFile Framework481=new SetupFile(
        "https://download.microsoft.com/download/4/b/2/cd00d4ed-ebdd-49ee-8a33-eabc3d1030e3/",
        "NDP481-x86-x64-AllOS-ENU.exe",77688504,"C0CA2E0C9CD18A24A0A77369A13FAE2C2C4E8BC83355DD24E5DDC00F9D791FE3");
    static readonly SetupFile AppInstaller=new SetupFile(AppInstallerSource,
        "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle",219133260,"B2E5161A4E767B18965712A709DDB1B9C01E277A315DEB0E125637FA2E627A3C");
    static readonly SetupFile Dependencies=new SetupFile(AppInstallerSource,
        "DesktopAppInstaller_Dependencies.zip",97803581,"30201A7A84D2204EC2F22729794F86F726CDE5C6F33437D1E54A2BC113B500A0");

    static void CopySetupStream(Stream source,Stream output,long expected,Action<int> progress){
        byte[] buffer=new byte[65536];
        long total=0;
        int last=-1,read;
        while((read=source.Read(buffer,0,buffer.Length))>0){
            CheckStop();
            total+=read;
            if(total>expected)throw new InvalidDataException();
            output.Write(buffer,0,read);
            int percent=(int)(total*100/expected);
            if(progress!=null && percent/5!=last){last=percent/5;progress(percent);}
        }
        if(total!=expected)throw new InvalidDataException();
    }
    static string DownloadSetup(string dir,SetupFile file,string label,Action<string,bool> report){
        CheckStop();
        report("Downloading "+label+"…",false);
        ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
        var request=(HttpWebRequest)WebRequest.Create(file.url);
        request.UserAgent="RippleWindows";
        request.Timeout=180000;request.ReadWriteTimeout=60000;
        request.MaximumAutomaticRedirections=5;
        string path=Path.Combine(dir,file.name);
        var abort=ThreadPool.RegisterWaitForSingleObject(stopSignal,(s,t)=>request.Abort(),null,Timeout.Infinite,true);
        try{
            using(var response=(HttpWebResponse)request.GetResponse()){
                if(response.ResponseUri.Scheme!="https" || response.StatusCode!=HttpStatusCode.OK ||
                    (response.ContentLength!=-1 && response.ContentLength!=file.length))throw new InvalidDataException();
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var input=response.GetResponseStream())
                    CopySetupStream(input,output,file.length,p=>report("Downloading "+label+"  "+p+"%",false));
            }
        }catch{CheckStop();throw;}
        finally{abort.Unregister(null);}
        report("Verifying "+label+"…",false);
        VerifyFile(path,file.hash);
        return path;
    }
    static string[] FrameworkFiles(string arch){
        if(arch!="x64" && arch!="x86" && arch!="arm64")throw new InvalidDataException();
        var names=new[]{"Microsoft.VCLibs.140.00_14.0.33519.0","Microsoft.VCLibs.140.00.UWPDesktop_14.0.33728.0","Microsoft.WindowsAppRuntime.1.8_8000.616.304.0"};
        return names.Select(name=>name+"_"+arch+".appx").ToArray();
    }
    static void ExtractFrameworks(Stream input,string arch,string dir){
        using(var zip=new ZipArchive(input,ZipArchiveMode.Read,true)){
            foreach(string filename in FrameworkFiles(arch)){
                var entry=zip.GetEntry(arch+"/"+filename);
                if(entry==null || entry.Length<=0 || entry.Length>128*1024*1024)throw new InvalidDataException();
                using(var stream=entry.Open())
                using(var output=new FileStream(Path.Combine(dir,filename),FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    CopySetupStream(stream,output,entry.Length,null);
            }
        }
    }
    static int RunSetup(string path,string args,string dir,bool elevate){
        CheckStop();
        var info=new ProcessStartInfo(path,args){WorkingDirectory=dir,UseShellExecute=elevate,CreateNoWindow=!elevate};
        if(elevate)info.Verb="runas";
        using(var process=Process.Start(info)){
            if(process==null)throw new IOException();
            process.WaitForExit();
            return process.ExitCode;
        }
    }
    // Use the inbox deployment cmdlet. User paths never become PowerShell source.
    static string DeployBundle(string arch){
        return @"$ErrorActionPreference='Stop'
$dir=[Environment]::CurrentDirectory
$names=@('"+String.Join("','",FrameworkFiles(arch))+@"')
$dependencies=@($names | ForEach-Object {
    $part=[IO.Path]::GetFileNameWithoutExtension($_).Split('_')
    $current=Get-AppxPackage -Name $part[0] | Where-Object { $_.Architecture -eq $part[2] -and [version]$_.Version -ge [version]$part[1] }
    if(!$current){[IO.Path]::Combine($dir,$_)}
})
$params=@{Path=[IO.Path]::Combine($dir,'Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle')}
if($dependencies.Count){$params.DependencyPath=$dependencies}
Add-AppxPackage @params";
    }
    // A true result means the installer requested a restart.
    static bool InstallRequirement(Notice n,Action<string,bool> report){
        if(n==Notice.Shell){
            report("Windows is checking the component store…",true);
            int result=RunSetup(Path.Combine(NativeSystem,"dism.exe"),"/Online /Cleanup-Image /RestoreHealth /NoRestart",Environment.SystemDirectory,true);
            if(result==3010)return true;
            if(result!=0)throw new IOException();
            report("Checking Windows system files…",true);
            if(RunSetup(Path.Combine(NativeSystem,"sfc.exe"),"/scannow",Environment.SystemDirectory,true)!=0)throw new IOException();
            return false;
        }
        if(n!=Notice.Framework && n!=Notice.FrameworkArm && n!=Notice.WinGet)throw new InvalidDataException();
        string arch=NativeArch();
        string dir=Path.Combine(UpdateRoot(),"setup-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        if(!IsSafeDirectory(dir))throw new IOException();
        try{
            if(n==Notice.WinGet){
                string bundle=DownloadSetup(dir,AppInstaller,"App Installer",report);
                string deps=DownloadSetup(dir,Dependencies,"support files",report);
                using(var zip=File.OpenRead(deps)){
                    VerifyFile(deps,Dependencies.hash);
                    ExtractFrameworks(zip,arch,dir);
                }
                using(var held=File.OpenRead(bundle)){
                    VerifyFile(bundle,AppInstaller.hash);
                    report("Windows is installing App Installer…",true);
                    string cmd="-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(DeployBundle(arch)));
                    if(RunSetup(ShellPath,cmd,dir,false)!=0)throw new IOException();
                }
            }else{
                SetupFile file=n==Notice.FrameworkArm?Framework481:Framework48;
                string path=DownloadSetup(dir,file,RequirementName(n),report);
                using(var held=File.OpenRead(path)){
                    VerifyFile(path,file.hash);
                    report("Finish setup in the Microsoft installer.",true);
                    int exit=RunSetup(path,"/norestart",Environment.SystemDirectory,true);
                    if(exit==1602)throw new OperationCanceledException();
                    if(exit==3010)return true;
                    if(exit!=0)throw new IOException();
                }
            }
            return false;
        }finally{
            try{
                if(IsSafeDirectory(dir)){
                    foreach(string name in FrameworkFiles(arch).Concat(new[]{AppInstaller.name,Dependencies.name,Framework48.name,Framework481.name}))
                        File.Delete(Path.Combine(dir,name));
                    Directory.Delete(dir,false);
                }
            }catch(Exception e){Debug.WriteLine(e.Message);}
        }
    }
}
