using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Windows.Controls;

partial class RippleWindows {
    // The two processes share a stop signal. No file paths or commands cross it.
    static readonly string sessionName="Ripple-"+Guid.NewGuid().ToString("N");
    static readonly EventWaitHandle stopSignal=NewSignal();
    bool cancelled;
    bool updateHandoff;
    static EventWaitHandle NewSignal(){
        var acl=new EventWaitHandleSecurity();
        using(var id=WindowsIdentity.GetCurrent())
            acl.AddAccessRule(new EventWaitHandleAccessRule(id.User,EventWaitHandleRights.FullControl,AccessControlType.Allow));
        acl.AddAccessRule(new EventWaitHandleAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),
            EventWaitHandleRights.Synchronize,AccessControlType.Allow));
        bool created;
        var signal=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\"+sessionName,out created,acl);
        if(!created)throw new IOException("Could not start a private session.");
        return signal;
    }
    static string StopScript(string id){
        if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"\ARipple-[0-9a-f]{32}\z"))throw new InvalidDataException();
        return "$ErrorActionPreference='Stop'\r\n$script:stopSignal=[Threading.EventWaitHandle]::OpenExisting('Local\\"+id+
            "',[Security.AccessControl.EventWaitHandleRights]::Synchronize)\r\n";
    }
    static void CheckStop(){
        if(stopSignal.WaitOne(0))throw new OperationCanceledException();
    }
    void ResetStop(){
        stopSignal.Reset();cancelled=false;updateHandoff=false;
    }
    void RequestStop(){
        if((!busy&&!updating)||updateHandoff||stopSignal.WaitOne(0))return;
        stopSignal.Set();
        if(updating)RefreshUpdateBar();
        else Draw(repairing?"Repair":"Activity",DrawReason.StateUpdate);
    }
    Button StopButton(){
        bool stopping=stopSignal.WaitOne(0);
        var button=Btn(stopping?"Stopping…":"Cancel",RequestStop,"",false,true);
        button.IsEnabled=!stopping&&!updateHandoff;
        button.ToolTip="Finish the current step safely and skip the remaining work.";
        return button;
    }
    void Stopped(){
        bool wasRepair=repairing;
        if(changing){needsScan=true;scanned=false;}
        busy=changing=repairing=gotDone=checkpoint=blocked=complete=restore=false;
        cancelled=true;percent=-1;stage="Cancelled";
        if(wasRepair)error="Repair cancelled.";
        if(activeProgress!=null)activeProgress.SetState(percent,false);
        Draw(wasRepair?"Repair":"Activity",DrawReason.StateUpdate);
    }
}
