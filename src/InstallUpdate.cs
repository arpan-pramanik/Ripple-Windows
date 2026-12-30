using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using Microsoft.Win32;

partial class RippleWindows {
    const string UpdatePublicKey="<RSAKeyValue><Modulus>7DZMmwPaxJe3YGr2PqHLAMO+QH7JiWOBK9cfVP6HZb/hBvYj0ipfiBknkRaHLMr6Lj2wbw9WcVReNhomKR0A8gluukJutkc3FL8L8Hujs/yv9P20Ye6/qgHwCi+pjGO3rJKuQPtm1TJ6M8+Kv5Smo3jl6TOb9NhIzLXnqrCoKsyFrVo3Ji8WZuxTsKiepUx2GHkNePe87aLtTpFmm4XWbdPXWLjPpjta8MReZtdvmttfWYUIpS+TmVDUO+c4vlxff0XQGQEMpyges7apsIL4TjhC+kOD4fzcAqSOgQPKBPpUlwd9Ju9zWsNY9Bfz4rISUQCas20se0mM2kvYT1N61IUBJnCXJzT49nwwQVOhQGyow0Ao9OGmqQbX+D0grYOKq8x8E63Sz2/mw8vOMu+t74clYxlWUJXR3hfa1i730pL0gPTxwOcTzsN26tohjclFa8AlkNC0o5L9JYBADFSaCWPzRVkZouu2Nh2hYHMuXbK7VHk457YSSog/cc2J4lSZ</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
    static string UpdateRoot(){
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RippleWindows","Updates");
    }
    static bool Installed(string path){
        var folder=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Arpan\Ripple Windows","InstallFolder",null) as string;
        return !String.IsNullOrWhiteSpace(folder) && String.Equals(Path.Combine(folder,"RippleWindows.exe"),path,StringComparison.OrdinalIgnoreCase);
    }
    static string AssetName(string tag,bool installed){
        Version version=ReleaseNumber(tag);
        if(version==null)throw new InvalidDataException("Invalid release version.");
        return "RippleWindows-"+version.ToString(3)+(installed?".msi":"-portable.zip");
    }
    static string Digest(string path){
        using(var file=File.OpenRead(path))
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","");
    }
    static void VerifyFile(string path,string expected){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 || Digest(path)!=expected)throw new InvalidDataException();
    }
    // The signature binds the tag, MSI, portable ZIP and final executable together.
    static string[] ReadRecord(string dir,string tag){
        string file=Path.Combine(dir,"update.txt");
        if(NewerRelease(tag)!=tag || new FileInfo(file).Length>4096)throw new InvalidDataException();
        var lines=File.ReadAllLines(file);
        if(lines.Length!=5 || lines[0]!=tag || lines.Skip(1).Take(3).Any(x=>!Regex.IsMatch(x,"^[A-F0-9]{64}$")))
            throw new InvalidDataException();
        byte[] data=Encoding.ASCII.GetBytes(String.Join("\n",lines.Take(4)));
        using(var rsa=new RSACryptoServiceProvider(new CspParameters(24))){
            rsa.PersistKeyInCsp=false;
            rsa.FromXmlString(UpdatePublicKey);
            if(!rsa.VerifyData(data,"SHA256",Convert.FromBase64String(lines[4])))throw new InvalidDataException();
        }
        return lines;
    }

    static void ReplacePortable(Stream package,string target,string expected){
        string[] names={"Roboto-Regular.ttf","Roboto-Medium.ttf","Roboto-LICENSE.txt","RippleWindows.exe"};
        string suffix="."+Guid.NewGuid().ToString("N");
        int applied=0;
        bool[] existed=new bool[names.Length];
        var paths=names.Select(n=>Path.Combine(target,n)).ToArray();
        try {
            using(var zip=new ZipArchive(package,ZipArchiveMode.Read,true)){
                if(zip.Entries.Count!=names.Length)throw new InvalidDataException();
                for(int i=0;i<names.Length;i++){
                    string path=paths[i];
                    var entry=zip.GetEntry(names[i]);
                    if(entry==null || entry.Length<1 || entry.Length>32*1024*1024)throw new InvalidDataException();
                    existed[i]=File.Exists(path);
                    if(existed[i] && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
                    using(var input=entry.Open())
                    using(var output=new FileStream(path+suffix,FileMode.CreateNew,FileAccess.Write))
                        input.CopyTo(output);
                }
            }
            VerifyFile(paths.Last()+suffix,expected);
            foreach(string path in paths){
                if(existed[applied])File.Replace(path+suffix,path,path+suffix+".old");
                else File.Move(path+suffix,path);
                applied++;
            }
            VerifyFile(paths.Last(),expected);
        } catch {
            while(applied>0){
                int i=--applied;
                if(existed[i])File.Replace(paths[i]+suffix+".old",paths[i],null);
                else File.Delete(paths[i]);
            }
            throw;
        } finally {
            foreach(string path in paths){
                try{File.Delete(path+suffix);}catch(IOException){}
            }
        }
        foreach(string path in paths)try{File.Delete(path+suffix+".old");}catch(IOException){}
    }

    static int ApplyUpdate(string[] args){
        try {
            if(IsAdmin || args.Length!=4)throw new InvalidOperationException();
            string self=typeof(RippleWindows).Assembly.Location;
            string dir=Path.GetDirectoryName(self);
            string path=Encoding.UTF8.GetString(Convert.FromBase64String(args[3]));
            string folder=Path.GetDirectoryName(path);
            if(!IsSafeDirectory(dir) || !IsSafeDirectory(folder) ||
                !String.Equals(Path.GetDirectoryName(dir),UpdateRoot(),StringComparison.OrdinalIgnoreCase) ||
                !Regex.IsMatch(Path.GetFileName(dir),"^[a-f0-9]{32}$") ||
                !String.Equals(Path.GetFileName(path),"RippleWindows.exe",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException();
            string tag=args[2];
            var record=ReadRecord(dir,tag);
            string previous=Digest(self);
            VerifyFile(path,previous);
            bool installed=Installed(path);
            string package=Path.Combine(dir,AssetName(tag,installed));
            using(var input=File.OpenRead(package)){
                VerifyFile(package,record[installed?1:2]);
                Process parent=null;
                try{parent=Process.GetProcessById(Int32.Parse(args[1]));}catch(ArgumentException){}
                if(parent!=null)using(parent){if(!parent.WaitForExit(30000))throw new IOException();}
                VerifyFile(path,previous);
                if(installed){
                    string command="/i \""+package+"\" /passive /norestart INSTALLDIR=\""+folder+"\"";
                    using(var msi=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),command){
                        UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory
                    })){
                        msi.WaitForExit();
                        if(msi.ExitCode!=0)throw new IOException();
                    }
                } else ReplacePortable(input,folder,record[3]);
            }
            VerifyFile(path,record[3]);
            Process.Start(new ProcessStartInfo(path){UseShellExecute=false,WorkingDirectory=folder});
            try{File.Delete(package);File.Delete(Path.Combine(dir,"update.txt"));}catch(IOException){}
            return 0;
        } catch(Exception ex){
            Debug.WriteLine(ex.Message);
            MessageBox.Show("Ripple could not finish the update. Close any other copies and check the installation folder before trying again.","Ripple Windows",MessageBoxButton.OK,MessageBoxImage.Warning);
            return 1;
        }
    }
}
