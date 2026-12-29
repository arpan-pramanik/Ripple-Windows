using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;

partial class RippleWindows {
    Timer releaseTimer;
    string lastPrompt;

    static string NewerRelease(string tags) {
        Version current = typeof(RippleWindows).Assembly.GetName().Version;
        Version best = new Version(current.Major,current.Minor,current.Build);
        string result = null;
        foreach(string line in tags.Split('\n')) {
            string tag = line.Trim();
            var match = Regex.Match(tag,@"^v?(\d{1,8}\.\d{1,8}\.\d{1,8})(?:-[a-zA-Z0-9.-]+)?$");
            Version candidate;
            if(match.Success && Version.TryParse(match.Groups[1].Value,out candidate) && candidate > best) {
                best = candidate;
                result = tag;
            }
        }
        return result;
    }

    void StartReleaseChecks() {
        releaseTimer = new Timer(delegate(object state) {
            try {
                // Let GitHub CLI handle private access. No token lives in this app.
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GitHub CLI");
                string exe = Path.Combine(folder,"gh.exe");
                if(!File.Exists(exe)) return;
                var info = new ProcessStartInfo(exe,"release list --repo github.com/arpan-pramanik/Ripple-Windows --exclude-drafts --json tagName --jq .[].tagName") {
                    WorkingDirectory=folder, UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true
                };
                info.EnvironmentVariables["GH_PROMPT_DISABLED"]="1";
                info.EnvironmentVariables["GH_NO_UPDATE_NOTIFIER"]="1";
                using(var process = Process.Start(info)) {
                    var output = process.StandardOutput.ReadToEndAsync();
                    if(!process.WaitForExit(20000) || process.ExitCode!=0 || !output.Wait(1000)) return;
                    string tag = NewerRelease(output.Result);
                    if(tag==null) return;
                    Dispatcher.BeginInvoke(new Action(delegate {
                        if(!IsVisible || changing || authBusy || lastPrompt==tag) return;
                        lastPrompt=tag;
                        if(MessageBox.Show(this,"Ripple Windows "+tag+" is available. Open GitHub to download the update?",
                            "Update available",MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes)
                            Open("https://github.com/arpan-pramanik/Ripple-Windows/releases/tag/"+tag);
                    }));
                }
            } catch(Exception ex) { Debug.WriteLine(ex.Message); }
        },null,2000,6*60*60*1000);
        Closed += delegate { releaseTimer.Dispose(); };
    }
}
