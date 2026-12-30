using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

partial class RippleWindows {
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint pid);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint pid);

    static NamedPipeServerStream maintenance;
    static Process worker;
    static bool AdminReady {
        get {return maintenance!=null && maintenance.IsConnected && worker!=null && !worker.HasExited;}
    }
    static void EndSession(){
        if(maintenance!=null){maintenance.Dispose();maintenance=null;}
        if(worker!=null){
            try{worker.WaitForExit(2000);}catch(InvalidOperationException){}
            worker.Dispose();
            worker=null;
        }
    }
    static NamedPipeServerStream CreateChannel(string name){
        var rules=new PipeSecurity();
        rules.SetAccessRuleProtection(true,false);
        rules.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
        using(var id=WindowsIdentity.GetCurrent())
            rules.AddAccessRule(new PipeAccessRule(id.User,PipeAccessRights.FullControl,AccessControlType.Allow));
        rules.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),PipeAccessRights.ReadWrite|PipeAccessRights.Synchronize,AccessControlType.Allow));
        return new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,rules);
    }
    static bool OpenSession(){
        if(AdminReady)return true;
        EndSession();
        string name="Ripple-"+Guid.NewGuid().ToString("N");
        try {
            maintenance=CreateChannel(name);
            var connect=maintenance.BeginWaitForConnection(null,null);
            worker=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                "--maintenance "+name+" "+Process.GetCurrentProcess().Id){
#if TEST
                    UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory
#else
                    UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory
#endif
                });
            if(worker==null || !connect.AsyncWaitHandle.WaitOne(10000))throw new IOException();
            maintenance.EndWaitForConnection(connect);
            uint pid;
            if(!GetNamedPipeClientProcessId(maintenance.SafePipeHandle,out pid) || pid!=worker.Id)
                throw new IOException();
            var ready=new byte[1];
            var read=maintenance.ReadAsync(ready,0,1);
            if(!read.Wait(10000) || read.Result!=1 || ready[0]!=1)throw new IOException();
            return true;
        } catch(Exception ex){
            Debug.WriteLine(ex.Message);
            EndSession();
            return false;
        }
    }

    // The elevated process accepts one byte. It never takes paths or scripts from the UI.
    static string FixedJob(int op){
        switch(op){
            case 1:return "New-VerifiedPoint";
            case 2:return "$SkipSystemCache=$false;$KeepPrefetch=$true;$SkipRepair=$true;Invoke-SystemStageDirect";
            case 3:return "$SkipSystemCache=$true;$KeepPrefetch=$false;$SkipRepair=$true;Invoke-SystemStageDirect";
            case 4:return "$SkipSystemCache=$false;$KeepPrefetch=$false;$SkipRepair=$true;Invoke-SystemStageDirect";
            case 5:return "Invoke-RepairOnly";
            default:throw new InvalidDataException();
        }
    }
    static int RunWorker(string[] args){
        uint expected;
#if !TEST
        if(!IsAdmin)return 1;
#endif
        if(args.Length!=3 || !System.Text.RegularExpressions.Regex.IsMatch(args[1],@"\ARipple-[0-9a-f]{32}\z") ||
            !UInt32.TryParse(args[2],out expected))return 1;
        using(var pipe=new NamedPipeClientStream(".",args[1],PipeDirection.InOut,PipeOptions.None,TokenImpersonationLevel.Anonymous)){
            pipe.Connect(8000);
            uint pid;
            if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pid) || pid!=expected)return 1;
            using(var owner=Process.GetProcessById((int)pid)){
                if(owner.SessionId!=Process.GetCurrentProcess().SessionId ||
                    !String.Equals(owner.MainModule.FileName,Assembly.GetExecutingAssembly().Location,StringComparison.OrdinalIgnoreCase))return 1;
                pipe.WriteByte(1);
                var writer=new BinaryWriter(pipe,Encoding.UTF8,true);
#if !TEST
                string engine=Resource("engine");
                string functions=engine.Substring(0,engine.IndexOf("$script:outcome = 'Incomplete'",StringComparison.Ordinal));
#endif
                while(!owner.HasExited){
                    int op=pipe.ReadByte();
                    if(op<0 || owner.HasExited)break;
#if TEST
                    FixedJob(op);
                    writer.Write((byte)1);writer.Write("LOG|Simulated task "+op);
                    int result=0;
#else
                    string script=functions+"\r\nif(!(Test-IsAdmin)){exit 1}\r\n"+FixedJob(op)+"\r\nif($script:issues){exit 2}\r\nexit 0";
                    int result=RunPowerShell(script,delegate(string line){
                        writer.Write((byte)1);writer.Write(line);writer.Flush();
                    },true);
#endif
                    writer.Write((byte)0);writer.Write(result);writer.Flush();
                }
            }
        }
        return 0;
    }

    static int AskWorker(int op,Action<string> output){
        if(!AdminReady)return 1;
        try {
            FixedJob(op);
            maintenance.WriteByte((byte)op);
            var reader=new BinaryReader(maintenance,Encoding.UTF8,true);
            while(reader.ReadByte()==1)output(reader.ReadString());
            return reader.ReadInt32();
        } catch(IOException){
            EndSession();
            return 1;
        }
    }
}
