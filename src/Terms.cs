using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media;

partial class RippleWindows {
    internal const string TermsRevision="1.0.0-1";
    bool accepted;
    bool started;
    CheckBox termsChoice;
    bool HasConsent(){
        return account.HasDecided && account.terms==TermsRevision && (account.mode=="offline"||account.IsSignedIn);
    }

    // Don't start networking, elevation or the first scan until the user agrees.
    void EnterApp(){
        if(!HasConsent()){Draw("Welcome");return;}
        if(!started){
            started=true;
            StartReleaseChecks();
            if(ResumeRepair())return;
        }
        waitingForEngine=!RequirementsReady(false,true);
        Draw("Overview");
        if(waitingForEngine)return;
        if(!AdminReady)OpenSession();
        if(!scanned&&!busy)Run("scan");
    }
    void ConsentRow(StackPanel p,Button google,Button offline){
        var box=new CheckBox{Content="I accept the terms and conditions",IsChecked=accepted,
            Foreground=B(ink),VerticalContentAlignment=VerticalAlignment.Center,FontSize=13,
            Padding=new Thickness(6,0,0,0),Cursor=System.Windows.Input.Cursors.Hand};
        termsChoice=box;
        AutomationProperties.SetName(box,"I accept the terms and conditions");
        Action sync=()=>{
            accepted=box.IsChecked==true;
            google.IsEnabled=offline.IsEnabled=accepted;
        };
        box.Checked+=delegate{sync();};box.Unchecked+=delegate{sync();};sync();
        var read=LinkBtn("Read terms and conditions",ShowTerms,13,primary);
        read.HorizontalAlignment=HorizontalAlignment.Left;
        p.Children.Add(Gap(read,0,8));
        p.Children.Add(Gap(box,0,18));
    }
    void ShowLicense(Window owner){
        var dialog=new Window{Owner=owner,Title="Ripple Windows  /  Apache License 2.0",
            Width=owner.Width,Height=owner.Height,Background=B(bg),FontFamily=FontFamily,
            WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var panel=new DockPanel{Margin=new Thickness(24)};
        var close=Btn("Close",()=>dialog.Close(),"",true);
        close.IsCancel=true;close.HorizontalAlignment=HorizontalAlignment.Right;
        Bottom(panel,Gap(close,14,0));
        panel.Children.Add(new TextBox{Text=Resource("project-license"),IsReadOnly=true,
            TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            Background=B(bg),Foreground=B(ink),BorderThickness=new Thickness(0),FontSize=15});
        dialog.Content=panel;
        dialog.SourceInitialized+=delegate{TintCaption(dialog);};
        dialog.ShowDialog();
    }
    void ShowTerms(){
        var dialog=new Window{Owner=this,Title="Ripple Windows  /  Terms and conditions",
            Width=Math.Min(720,SystemParameters.WorkArea.Width),Height=Math.Min(720,SystemParameters.WorkArea.Height),
            Background=B(bg),FontFamily=FontFamily,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var panel=new DockPanel{Margin=new Thickness(26,22,24,18)};
        DockTop(panel,Gap(Text("Terms and conditions",25,ink,true),0,12));
        var close=Btn("Close",()=>dialog.Close(),"",true);
        close.IsCancel=true;close.HorizontalAlignment=HorizontalAlignment.Right;
        var actions=new DockPanel();
        Right(actions,close);
        var license=LinkBtn("Apache License 2.0",()=>ShowLicense(dialog),14,primary);
        license.HorizontalAlignment=HorizontalAlignment.Left;
        actions.Children.Add(license);
        Bottom(panel,Gap(actions,14,0));
        var content=Stack();
        content.Children.Add(Gap(Text("Ripple Windows   /   Revision "+TermsRevision,13,sub),0,10));
        content.Children.Add(Box(tone,ShapeL,Text("You choose what to change. Save your work and verify your backups first. Removed apps, local data and cleared caches may be lost permanently.",15,onTone,true),18,14));
        foreach(string line in Terms.Split('\n')){
            string part=line.Trim();
            if(part=="")continue;
            bool heading=part.StartsWith("# ");
            content.Children.Add(Gap(Text(heading?part.Substring(2):part,heading?18:15,ink,heading),heading?16:6,7,2,15));
        }
        var scroll=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        panel.Children.Add(scroll);dialog.Content=panel;
        dialog.SourceInitialized+=delegate{TintCaption(dialog);};
        dialog.Loaded+=delegate{scroll.Focus();};
        dialog.ShowDialog();
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    static int ColorRef(Brush brush){
        Color c=((SolidColorBrush)brush).Color;
        return c.R|(c.G<<8)|(c.B<<16);
    }
    bool TintCaption(Window window){
        var hwnd=new WindowInteropHelper(window).Handle;
        if(hwnd==IntPtr.Zero)return false;
        int useDark=dark&&!SystemParameters.HighContrast?1:0;
        int caption=SystemParameters.HighContrast?-1:ColorRef(B(bg));
        int title=SystemParameters.HighContrast?-1:ColorRef(B(ink));
        // Older Windows builds support dark captions but not custom colors.
        if(DwmSetWindowAttribute(hwnd,20,ref useDark,4)!=0)DwmSetWindowAttribute(hwnd,19,ref useDark,4);
        int result=DwmSetWindowAttribute(hwnd,35,ref caption,4);
        return DwmSetWindowAttribute(hwnd,36,ref title,4)==0&&result==0;
    }

    const string Terms=@"# 1. Agreement and scope
These terms cover your use of Ripple Windows, including the desktop application, its maintenance tools, installers, update service, configuration files and installation media tools. The developer is Arpan Pramanik. In these terms, you means the individual using the software or the organization that individual is authorized to represent.
By checking the acceptance box and continuing, you agree to these terms. The same terms apply in offline mode. If you do not agree, close the application. A choice to sign in with Google is separate from your agreement to these terms. You may continue offline without a Google account.
# 2. Authority and informed decisions
Only use Ripple on devices and accounts you own or have express authority to administer. Get permission from anyone whose apps, files, access, settings or working environment may be affected. If you administer a workplace, school, shared or managed device, follow its policies and obtain any approvals required before proceeding.
You are responsible for reading the proposed changes, checking which account and computer they affect, and deciding whether they suit your needs. Inspect the source code, release notes and configuration when available. Ask a qualified administrator for help with any option you do not understand. A suggested selection does not establish that an app is unused, a file is unnecessary or a change is appropriate for you.
# 3. Software and system requirements
Ripple is under active development. Features can change, fail or produce different results across Windows editions, language packs, device firmware, drivers, policies and updates. A successful scan, compatibility check or previous run cannot predict how a later change will affect your system.
No increase in speed, disk space, battery life, stability, privacy or security is promised. Disabling features can make some tasks slower, change accessibility behavior or prevent software and peripherals from working. Check the requirements of the software and devices you rely on.
# 4. Backups and preparation
Before running maintenance, save open work and close applications and installers. Make a separate, current backup of important files and application data. Verify that the backup can be read and restored. Make sure you can access the recovery environment, recovery keys, credentials, license information, installation files and drivers needed to recover the device.
A Windows restore point can be unavailable, incomplete, overwritten or unusable. It cannot replace a backup of personal files or app data. Some actions can proceed even if a restore point cannot be created. Check the activity log and stop if the available recovery options do not meet your needs.
# 5. Specific risks you accept
Removing apps may erase settings, local saves, unsynced content, offline files and licenses stored by those apps. Reinstalling an app may be impossible or may require internet access, payment or another sign-in. Cache cleanup can remove files still needed by another program. Temporary storage can include recovery data.
Changes to preferences, optional features, system components, power plans and background behavior can affect search, connectivity, updates, printing, input, notifications, games, graphics, security, performance and other users. System maintenance can lead to conflicts, device failure, an unbootable system, lost access, downtime or a need to reinstall Windows.
Repairs may use the network and require a restart. Save work in every session before authorizing a restart. Keep the computer on reliable power. Avoid turning it off while Windows is servicing components or installing updates. A restart can close other programs and discard unsaved work.
# 6. Physical safety and unsuitable environments
Do not use this software to manage equipment where failure, interruption or unexpected behavior could cause injury, death, property damage or environmental harm. This includes medical devices, emergency services, vehicles, industrial controls and safety systems. Do not rely on Ripple to manage hardware safety, temperature, power protection or emergency recovery.
Follow the manufacturer's operating instructions and observe electrical, thermal and battery safety requirements. Stop using a device that shows signs of physical damage or unsafe operation and seek qualified help. You are responsible for choosing a safe environment and for the precautions within your control.
# 7. Cancellation and recovery
A cancellation request takes effect at a safe stopping point. A Windows operation, download or external installer already in progress may finish or require your input. Cancellation cannot guarantee restoration of the state before a run. Review the log for completed steps, skipped changes and errors.
Ripple can attempt to reverse certain preference changes. It cannot guarantee recovery of deleted files, removed apps, third-party installation changes, completed repairs, device state or settings subsequently edited by another program. If a change has unexpected effects, stop further work, preserve the log and use the appropriate recovery procedure.
# 8. Installation media and profiles
Review profiles and answer files before using them, including any selections obtained from someone else. Use trusted Windows installation sources, installers and compatible drivers. The folders you select may be copied in full. Check for personal information, credentials, private keys and files you lack permission to share before making or distributing media.
Verify the edition, architecture, target computer and destination disk. Test installation media in an isolated environment first. Installing Windows, selecting an incorrect disk or replacing a partition can permanently erase data. You are responsible for activation, licenses and distribution permissions.
# 9. Accounts, logs and network requests
Google sign-in is optional. If chosen, your browser communicates with Google. Ripple uses basic profile information for the local account display. It stores the local profile using Windows account protection. Signing out removes the saved Ripple profile where possible. Manage permissions granted to Google separately through your Google account.
Ripple records operation times, outcomes and diagnostic details locally. Logs can include paths, package names and device information. Restrict access and review logs before sharing them. Removing Ripple may leave logs, profiles, exports and recovery settings on the PC.
Offline mode skips Google sign-in. It does not disable every network request. Update checks, Windows servicing, app downloads, links and store actions can contact GitHub, Microsoft, software vendors and other services. Their operators may receive connection details and request information under their own terms.
# 10. Third-party software and updates
Review software sources, publisher details, permissions and license terms before installing or updating anything. External installers may show their own prompts and make independent changes. Ripple does not control third-party software, websites, service availability or vendor decisions. Verify downloads and avoid modified builds from untrusted sources.
Updates may change features, data formats and supported systems. Read the release notes and make backups before updating. The developer does not promise continuous support, particular fixes, continued compatibility or availability of downloads.
# 11. Source code and licenses
Availability of source code allows independent inspection. Rights to copy, modify, redistribute or use individual components are determined by the licenses supplied with them and applicable law. These terms do not withdraw freedoms granted by an applicable open-source license, replace third-party notices or grant rights in Windows, third-party apps, names or trademarks.
If you change the code, compile your own build or combine it with other tools, review and test your changes before use. Identify your own modifications when sharing a build and comply with applicable attribution, source disclosure and redistribution requirements.
# 12. Disclaimer of warranties
To the fullest extent allowed by law, the software is provided as is and as available, with all faults. The developer and contributors disclaim express, implied and statutory warranties to the extent permitted, including warranties of merchantability, satisfactory quality, fitness for a particular purpose, accuracy, availability and non-infringement. There is no guarantee of uninterrupted, timely, secure or error-free operation.
# 13. Responsibility and limits of liability
To the extent permitted by applicable law, you assume the risks of your decisions to select, authorize and run operations. You are responsible for losses resulting from your unauthorized use, failure to make suitable backups, disregard of warnings, unsuitable configuration or use of incompatible hardware or software, to the extent caused by your actions or omissions.
To the maximum extent permitted by law, the developer and contributors exclude liability for losses arising from the use of, inability to use or reliance on the software, including loss of data or access, corruption, recovery expenses, repair or replacement costs, physical damage to equipment or property, interruption of business, loss of revenue, profits or goodwill, and indirect, incidental, special or consequential damages, regardless of the legal basis of the claim, even if advised of the possibility of such loss.
Nothing in these terms excludes or limits liability for fraud, death or personal injury caused by negligence, or any other liability that cannot lawfully be excluded or limited. Mandatory consumer rights, statutory remedies and other non-waivable protections remain in force. Where a limitation is unenforceable, it applies only to the extent the law permits.
# 14. Revisions and questions
If a provision is invalid, the remaining provisions continue to apply to the extent permitted by law. A revised agreement will be identified by its revision number and presented for renewed acceptance. You can stop using the software at any time. For questions about Ripple or these terms, visit arpanpramanik.in.";
}
