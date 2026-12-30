using System;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

partial class RippleWindows {
    const string RepairKey=@"Software\Arpan\RippleWindows";
    bool repairing,restartPending,afterRepair;
    string repairBoot,restartMessage;
    DispatcherTimer restartTimer;
    TextBlock restartLabel;
    int restartSeconds;

    static string BootId(){
        using(var search=new ManagementObjectSearcher("SELECT LastBootUpTime FROM Win32_OperatingSystem"))
        using(var rows=search.Get()){
            foreach(ManagementObject row in rows)using(row){
                string stamp=Convert.ToString(row["LastBootUpTime"]);
                if(stamp.Length>=14)return stamp.Substring(0,14);
            }
        }
        throw new InvalidOperationException("Could not check the last Windows restart.");
    }

    static bool HasRestarted(string saved,string current){
        return !String.IsNullOrEmpty(current) && current!=saved;
    }

    bool ResumeRepair(){
        using(var key=Registry.CurrentUser.OpenSubKey(RepairKey,true)){
            if(key==null)return false;
            string previous=key.GetValue("RestartAfterRepair") as string;
            if(String.IsNullOrEmpty(previous))return false;
            try {
                if(HasRestarted(previous,BootId())){
                    key.DeleteValue("RestartAfterRepair",false);
                    afterRepair=true;
                    return false;
                }
            } catch(Exception) { restartMessage="Couldn't check the last restart. Restart Windows, then reopen Ripple."; }
        }
        restartPending=true;
        Draw("Repair");
        return true;
    }

    void RepairChoice(StackPanel panel){
        var button=Btn("Repair Windows",OpenRepair,"\uE90F",false,true);
        button.IsEnabled=!busy && !updating;
        panel.Children.Add(Gap(Row("Windows acting up?","Repair it first. Come back after the restart to clean up.",button),16));
    }
    void OpenRepair(){
        if(busy || updating || restartPending)return;
        error="";
        Draw("Repair");
    }
    void StartRepair(){
        if(page!="Repair" || busy || restartPending || updating)return;
        if(!AdminReady){RequestAdmin();if(!AdminReady)return;}
        try { repairBoot=BootId(); }
        catch(Exception){error="Ripple couldn't check when Windows started. Check Windows Management Instrumentation and try again.";Draw("Repair");return;}
        Run("repair");
    }
    static bool RepairSucceeded(int code,bool done,string failure,int warnings){
        return code==0 && done && String.IsNullOrEmpty(failure) && warnings==0;
    }
    void FinishRepair(int code){
        bool ok=RepairSucceeded(code,gotDone,error,issues);
        busy=changing=repairing=gotDone=scanned=false;
        needsScan=true;
        percent=-1;
        if(!ok){
            if(String.IsNullOrEmpty(error))error="Repair didn't finish cleanly. Check the log before trying again.";
            stage="Repair stopped";
            Draw("Repair");
            return;
        }
        restartPending=true;
        stage="Repair finished";
#if !TEST
        try {
            using(var key=Registry.CurrentUser.CreateSubKey(RepairKey))key.SetValue("RestartAfterRepair",repairBoot);
        } catch(Exception){transcript.AppendLine("Couldn't save the restart reminder.");}
#endif
        restartSeconds=60;
        restartTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        restartTimer.Tick+=delegate{TickRestart();};
        restartTimer.Start();
        Draw("Repair");
    }
    void TickRestart(){
        if(restartTimer==null || !restartTimer.IsEnabled || !restartPending)return;
        if(--restartSeconds<=0){RequestRestart();return;}
        if(restartLabel!=null)restartLabel.Text=RestartText();
    }
    string RestartText(){
        return restartTimer!=null && restartTimer.IsEnabled
            ? "Restarting in "+restartSeconds+" seconds"
            : "Restart required";
    }
    void PauseRestart(){
        if(restartTimer!=null)restartTimer.Stop();
        Draw("Repair");
    }
    void RequestRestart(){
        if(!restartPending || busy)return;
        if(restartTimer!=null)restartTimer.Stop();
        restartMessage="Windows will ask you to save any open work. If the restart is cancelled, restart from Start when you're ready.";
        Draw("Repair");
#if !TEST
        try {
            // The countdown runs here so Windows never has to force apps closed.
            using(var process=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"shutdown.exe"),"/r /t 0"){
                UseShellExecute=false,CreateNoWindow=true
            })){
                process.WaitForExit();
                if(process.ExitCode!=0)throw new InvalidOperationException();
            }
        } catch(Exception){
            restartMessage="Windows couldn't restart automatically. Use Start > Power > Restart.";
            Draw("Repair");
        }
#endif
    }
    void RepairPage(){
        var panel=Stack();
        panel.MaxWidth=740;
        panel.Margin=new Thickness(28,34,28,32);
        panel.Children.Add(Text("Ripple Windows   /   Repair",14,primary,true));
        var intro=Stack();
        restartLabel=Text(restartPending?RestartText():repairing?"Repairing Windows":error!=""?"Repair stopped":"Repair Windows first",30,ink,true);
        intro.Children.Add(restartLabel);
        string detail=restartPending?"Open Ripple again after Windows restarts to review apps and clean up your PC.":
            repairing?"Keep your PC plugged in and online. No apps or caches will be removed.":
            error!=""?error+" Your PC will not restart automatically.":
            "This runs on its own. Save your work and close other apps. When both checks finish successfully, your PC will restart after a 60-second countdown.";
        intro.Children.Add(Gap(Text(detail,16,ink),10,0));
        panel.Children.Add(Gap(Box(tone,26,intro,24,22),14,18));
        if(restartPending){
            if(restartMessage!=null)Note(panel,restartMessage);
            var buttons=Stack(true);
            buttons.Children.Add(Btn("Restart now",RequestRestart,"\uE777",true));
            if(restartTimer!=null && restartTimer.IsEnabled)buttons.Children.Add(Gap(Btn("Restart later",PauseRestart),0,0,12));
            panel.Children.Add(buttons);
        } else if(repairing){
            Activity(panel);
        } else {
            panel.Children.Add(Row("1. Repair the Windows image","DISM checks the files Windows uses for repairs.",null,"\uE90F",0));
            panel.Children.Add(Row("2. Check system files","System File Checker looks for damaged files and replaces them where possible.",null,"\uE73E",1));
            Note(panel,"Come back after the restart to debloat. Your cleanup selections won’t run automatically.");
            var controls=Stack(true);
            controls.Children.Add(Btn("Back",()=>{error="";Draw("Overview");}));
            controls.Children.Add(Btn("Repair and restart",()=>Confirm("Ready to restart after repair?","Save your work first. After DISM and SFC finish, Ripple will count down for 60 seconds and restart this PC. You can pause the countdown.","Start repair",StartRepair),"\uE777",true));
            panel.Children.Add(Gap(controls,18));
        }
        if(!repairing && !String.IsNullOrEmpty(logPath) && (restartPending || error!=""))
            panel.Children.Add(Gap(Btn("Open log",()=>Open(logPath)),12));
        ShowBody(new ScrollViewer{Background=B(bg),Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    }
}
