using System;
using System.Linq;
using System.Windows.Controls;

partial class RippleWindows {
    // Group, familiar apps, replacement, WinGet ID, use case, project site, license.
    static class OpenCatalog {
        public static readonly string[][] Items=@"Media|Windows Media Player, Movies & TV|VLC|VideoLAN.VLC|Play local video, music, DVDs and network streams.|videolan.org/vlc/|GPL-2.0
Media|Media Player, PowerDVD|MPC-HC|clsid2.mpc-hc|Lightweight playback with subtitle support.|github.com/clsid2/mpc-hc|GPL-3.0
Media|iTunes, Windows Media Player|MusicBrainz Picard|MusicBrainz.Picard|Identify albums and fix tags in your own music files.|picard.musicbrainz.org/|GPL-2.0
Media|Adobe Audition, Sound Recorder|Audacity|Audacity.Audacity|Record, trim and mix audio tracks.|audacityteam.org|GPL-3.0-or-later
Media|FL Studio, GarageBand|LMMS|LMMS.LMMS|Write beats and arrange songs with virtual instruments.|lmms.io|GPL-2.0-or-later
Media|Adobe Premiere Pro, Clipchamp|Kdenlive|KDE.Kdenlive|Edit multiple video and audio tracks with effects.|kdenlive.org|GPL-3.0
Media|Filmora, Windows Movie Maker|Shotcut|Meltytech.Shotcut|Cut footage, add transitions and export video.|shotcut.org|GPL-3.0
Media|Camtasia, Bandicam|OBS Studio|OBSProject.OBSStudio|Record your screen or stream a live mix of sources.|obsproject.com|GPL-2.0
Media|Adobe Media Encoder, Movavi|HandBrake|HandBrake.HandBrake|Convert and compress existing videos.|handbrake.fr|GPL-2.0
Media|Snagit, Snipping Tool|ShareX|ShareX.ShareX|Capture and annotate screenshots. Check upload settings before sharing.|getsharex.com|GPL-3.0
Media|GifCam, Screen GIF|ScreenToGif|NickeManarin.ScreenToGif|Record part of your screen and edit animated GIFs.|screentogif.com|MS-PL
Office|Microsoft Office, Word, Excel, PowerPoint|LibreOffice|TheDocumentFoundation.LibreOffice|Write documents, build spreadsheets and present slides. Complex macros may differ.|libreoffice.org|MPL-2.0
Office|Microsoft 365, WPS Office|ONLYOFFICE Desktop Editors|ONLYOFFICE.DesktopEditors|Edit Word, Excel and PowerPoint files locally in tabs.|onlyoffice.com/desktop.aspx|AGPL-3.0
Office|Outlook, Windows Mail|Thunderbird|Mozilla.Thunderbird|Read email and manage calendars. Check workplace account support.|thunderbird.net|MPL-2.0
Office|Adobe Acrobat Reader, Edge PDF|SumatraPDF|SumatraPDF.SumatraPDF|Read PDF and e-book files in a small desktop viewer.|sumatrapdfreader.org|GPL-3.0
Office|OneNote, Evernote|Joplin|Joplin.Joplin|Organize notebooks with Markdown and optional sync.|joplinapp.org|AGPL-3.0-or-later
Office|Microsoft Journal, OneNote|Xournal++|Xournal++.Xournal++|Handwrite notes and draw on PDF pages with a pen.|xournalpp.github.io|GPL-2.0
Office|Visio, Lucidchart|diagrams.net Desktop|JGraph.Draw|Create flowcharts and network diagrams offline.|github.com/jgraph/drawio-desktop|GPL-3.0
Office|Kindle, Adobe Digital Editions|calibre|calibre.calibre|Manage and convert DRM-free e-books.|calibre-ebook.com|GPL-3.0
Office|EndNote, Mendeley|Zotero|DigitalScholar.Zotero|Collect references and generate citations.|zotero.org|AGPL-3.0
Office|Quicken, Microsoft Money|GnuCash|GnuCash.GnuCash|Track accounts, budgets and transactions locally.|gnucash.org|GPL-2.0-or-later
Creative|Adobe Photoshop, Paint.NET|GIMP|GIMP.GIMP.3|Retouch photos and edit layered images.|gimp.org|GPL-3.0
Creative|Clip Studio Paint, Corel Painter|Krita|KDE.Krita|Paint with a tablet, brushes and layers.|krita.org|GPL-3.0
Creative|Adobe Illustrator, CorelDRAW|Inkscape|Inkscape.Inkscape|Draw vector graphics and edit SVG files.|inkscape.org|GPL-2.0
Creative|Adobe Lightroom, Capture One|darktable|darktable.darktable|Develop RAW photos without overwriting the originals.|darktable.org|GPL-3.0
Creative|Windows Photos, ACDSee|digiKam|KDE.digiKam|Organize, tag and search photo collections.|digikam.org|GPL-2.0-or-later
Creative|Adobe InDesign, Publisher|Scribus|Scribus.Scribus|Lay out brochures and print-ready documents.|scribus.net|GPL-2.0-or-later
Creative|Maya, Cinema 4D, 3ds Max|Blender|BlenderFoundation.Blender|Model, animate and render 3D scenes.|blender.org|GPL-3.0-or-later
Creative|Fusion 360, SolidWorks|FreeCAD|FreeCAD.FreeCAD|Build parametric 3D parts and drawings.|freecad.org|LGPL-2.0-or-later
Creative|AutoCAD LT, DraftSight|LibreCAD|LibreCAD.LibreCAD|Draw precise 2D plans and diagrams.|librecad.org|GPLv2
Creative|Altium Designer, Eagle|KiCad|KiCad.KiCad|Design circuit schematics and printed circuit boards.|kicad.org|GPL-3.0
Creative|Unity, GameMaker|Godot|GodotEngine.GodotEngine|Build 2D and 3D games with a scene editor.|godotengine.org|MIT
Internet|Google Chrome, Microsoft Edge|Firefox|Mozilla.Firefox|Browse the web with extensions and tracking protection.|firefox.com|MPL-2.0
Internet|Google Chrome, Opera|Brave|Brave.Brave|Use Chromium extensions with built-in blocking controls.|brave.com|MPL-2.0
Internet|WhatsApp, Messenger|Signal|OpenWhisperSystems.Signal|Send encrypted messages. Requires a linked phone and Signal contacts.|signal.org|AGPL-3.0
Internet|Slack, Microsoft Teams|Element|Element.Element|Chat in Matrix rooms with a compatible account and server.|element.io|AGPL-3.0-only or GPL-3.0-only
Internet|uTorrent, BitTorrent Classic|qBittorrent|qBittorrent.qBittorrent|Manage peer-to-peer transfers and bandwidth limits.|qbittorrent.org|GPL-3.0
Internet|Dropbox, OneDrive|Syncthing|Syncthing.Syncthing|Sync folders directly between your devices. Sync is not a backup.|syncthing.net|MPL-2.0
Internet|Google Drive, OneDrive|Nextcloud Desktop|Nextcloud.NextcloudDesktop|Sync files with an existing Nextcloud server.|nextcloud.com|GPL-2.0
Files|WinRAR, WinZip|7-Zip|7zip.7zip|Create archives and extract common formats.|7-zip.org|LGPL-2.1
Files|WinRAR, WinZip|PeaZip|Giorgiotani.Peazip|Browse and compress files with a graphical archive manager.|peazip.github.io|LGPL-3.0
Files|TreeSize, WizTree|WinDirStat|WinDirStat.WinDirStat|See large files and folders on a disk map.|windirstat.net|GPL-3.0
Files|Beyond Compare, Araxis Merge|WinMerge|WinMerge.WinMerge|Compare files and merge text changes.|winmerge.org|GPL-2.0
Files|Acronis file backup, File History|KopiaUI|Kopia.KopiaUI|Save encrypted file snapshots and browse earlier versions.|kopia.io|Apache-2.0
Files|LastPass, 1Password|KeePassXC|KeePassXCTeam.KeePassXC|Store passwords in a local vault you control.|keepassxc.org|GPL-2.0-or-later
Utilities|Windows USB/DVD Download Tool|Rufus|Rufus.Rufus|Write bootable USB drives. This erases the selected drive.|rufus.ie|GPL-3.0-or-later
Utilities|HD Tune, Hard Disk Sentinel|CrystalDiskInfo|CrystalDewWorld.CrystalDiskInfo|Read supported drive health indicators.|crystalmark.info|MIT
Utilities|HWMonitor, AIDA64|Libre Hardware Monitor|LibreHardwareMonitor.LibreHardwareMonitor|Check hardware temperatures and fan speeds on supported devices.|github.com/LibreHardwareMonitor/LibreHardwareMonitor|MPL-2.0
Utilities|DisplayFusion, AquaSnap|PowerToys|Microsoft.PowerToys|Arrange windows with FancyZones, remap keys and rename files.|github.com/microsoft/PowerToys|MIT
Utilities|ClipboardFusion, ClipClip|Ditto|Ditto.Ditto|Search clipboard history. Keep sensitive items out of the clipboard.|ditto-cp.sourceforge.io|GPL-3.0
Utilities|Power Automate Desktop, Macro Express|AutoHotkey|AutoHotkey.AutoHotkey|Create custom hotkeys. Run only scripts you trust.|autohotkey.com|GPL-2.0
Utilities|Windows Search, Everything|Flow Launcher|Flow-Launcher.Flow-Launcher|Find apps and files from a keyboard launcher.|flowlauncher.com|MIT
Development|Visual Studio Code, Sublime Text|VSCodium|VSCodium.VSCodium|Edit code using community builds of the VS Code source.|vscodium.com|MIT
Development|Notepad, UltraEdit|Notepad++|Notepad++.Notepad++|Edit plain text with tabs and syntax highlighting.|notepad-plus-plus.org|GPL-3.0-or-later
Development|Sourcetree, GitKraken|GitHub Desktop|GitHub.GitHubDesktop|Review changes and manage Git branches visually.|desktop.github.com|MIT
Development|Postman, Paw|Bruno|Bruno.Bruno|Store API request collections as local files.|usebruno.com|MIT
Development|SecureCRT, MobaXterm|PuTTY|PuTTY.PuTTY|Open SSH and serial terminal sessions.|chiark.greenend.org.uk/~sgtatham/putty/|MIT
Development|ConEmu, SecureCRT|WezTerm|wez.wezterm|Customize terminal panes and shortcuts with Lua.|wezterm.org|MIT
Development|SmartFTP, CuteFTP|WinSCP|WinSCP.WinSCP|Transfer files over SFTP and SCP.|winscp.net|GPL-3.0-or-later
Games|GOG Galaxy, LaunchBox|Playnite|Playnite.Playnite|Organize games from different stores in one library.|playnite.link|MIT
Games|Epic Games Launcher, Amazon Games|Heroic Games Launcher|HeroicGamesLauncher.HeroicGamesLauncher|Manage supported store libraries and game installs.|heroicgameslauncher.com|GPL-3.0
Media|Adobe After Effects, Nuke|Natron|Natron.Natron|Composite video layers with a node editor.|natrongithub.github.io|GPL-2.0
Media|Sony Vegas, Clipchamp|OpenShot|OpenShot.OpenShot|Trim clips and edit on a timeline.|openshot.org|GPL-3.0
Media|VirtualDJ, Serato|Mixxx|Mixxx.Mixxx|Mix music with decks, loops and controller support.|mixxx.org|GPL-2.0-or-later
Creative|After Effects, Adobe Animate|Synfig Studio|Synfig.SynfigStudio|Animate vector artwork on a timeline.|synfig.org|GPL-3.0
Creative|SketchUp, Fusion 360|OpenSCAD|OpenSCAD.OpenSCAD|Design precise 3D objects with scripts.|openscad.org|GPL-2.0-or-later
Creative|Adobe Photoshop Express, Lightroom|RawTherapee|RawTherapee.RawTherapee|Develop RAW images with detailed exposure controls.|rawtherapee.com|GPL-3.0
Office|Microsoft Word, Scrivener|ghostwriter|KDE.ghostwriter|Write Markdown and preview formatted text.|ghostwriter.kde.org|GPL-3.0
Office|MathType, Overleaf|TeXstudio|TeXstudio.TeXstudio|Write LaTeX documents with a local TeX installation.|texstudio.org|GPL-3.0
Office|Microsoft Project|GanttProject|GanttProject.GanttProject|Plan tasks and dependencies on a timeline.|ganttproject.biz|GPL-3.0
Files|Total Commander, Directory Opus|Double Commander|alexx2000.DoubleCommander|Manage two directories side by side.|doublecmd.sourceforge.io|GPL-2.0
Files|Dropbox Transfer, AirDrop|LocalSend|LocalSend.LocalSend|Send files directly to other devices on the same network.|localsend.org|Apache-2.0
Files|Google Drive, OneDrive|Rclone|Rclone.Rclone|Copy files between cloud services from a terminal.|rclone.org|MIT
Files|WinZip, PowerISO|NanaZip|M2Team.NanaZip|Manage archives from the Windows context menu.|github.com/M2Team/NanaZip|MIT
Development|DataGrip, SQL Server Management Studio|DBeaver Community|DBeaver.DBeaver.Community|Browse databases and run SQL queries.|dbeaver.io|Apache-2.0
Development|Sublime Text, Notepad|Kate|KDE.Kate|Edit text and code across multiple split panes.|kate-editor.org|LGPL-2.1-or-later
Development|Docker Desktop|Podman Desktop|RedHat.Podman-Desktop|Manage containers and local development environments.|podman-desktop.io|Apache-2.0
Utilities|Snagit, Snipping Tool|Greenshot|Greenshot.Greenshot|Take screenshots and mark up an image.|getgreenshot.org|GPL-3.0
Utilities|PowerISO, UltraISO|Ventoy|Ventoy.Ventoy|Boot multiple ISO images from a USB drive. Initial setup erases the drive.|ventoy.net|GPL-3.0
Games|MAME frontends, LaunchBox|RetroArch|Libretro.RetroArch|Manage compatible emulator cores for games you own.|retroarch.com|GPL-3.0-only".Replace("\r","").Split('\n').Select(x=>x.Split('|')).ToArray();
    }
    string alternativeGroup="All";
    void Alternatives(StackPanel p){
        var items=OpenCatalog.Items;
        Note(p,"Search by the app you use or the job you need done. Installing a replacement keeps the original app and its files.");
        Browser(p,"Try Office, Media Player or Photoshop",new[]{"All"}.Concat(items.Select(x=>x[0])),alternativeGroup,x=>alternativeGroup=x,(list,group,query)=>{
            var found=items.Where(c=>(group=="All"||group==c[0])&&Matches(String.Join(" ",c),query)).ToArray();
            if(found.Length==0){Note(list,"Try a different category or a shorter name.");return;}
            list.Children.Add(Gap(Text(Summary(found.Length,"open-source option","open-source options"),12,primary,true),2,8));
            var rows=Stack();list.Children.Add(rows);
            Action<int> more=null;
            more=offset=>{
                if(list.Children.Count>2)list.Children.RemoveAt(2);
                foreach(var entry in found.Skip(offset).Take(20)){
                    var item=entry;
                    var actions=Stack(true);
                    var site=Tool("Open "+item[2]+" website","ExternalLink",()=>Open("https://"+item[5]));
                    site.ToolTip="Open "+item[2]+" website\n"+item[5];
                    actions.Children.Add(Gap(site,0,0,0,6));
                    var install=Btn("Install",()=>InstallQueue(packages.Where(x=>x[2]==item[3]).ToArray()),"",false,true);
                    install.ToolTip="Install "+item[2]+" with WinGet";
                    actions.Children.Add(install);
                    rows.Children.Add(Row(item[2],"For "+item[1]+"\n"+item[4]+"  /  "+item[6],actions));
                }
                ApplyGroup(rows);
                if(offset+20<found.Length)list.Children.Add(Gap(Btn("Show more",()=>more(offset+20)),12));
            };
            more(0);
        });
    }
}
