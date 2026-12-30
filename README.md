<div align="center">

<img src="assets/ripple.png" width="88" height="88" alt="Ripple Windows logo">

# Ripple Windows

**Choose what stays on your Windows PC.**

Remove apps you never open, clear caches and tune Windows 10 or 11.<br>
See what will change before you apply it.

**[Download for Windows](https://github.com/arpan-pramanik/Ripple-Windows/releases/latest)** &nbsp; · &nbsp; [How to install](#how-to-install) &nbsp; · &nbsp; [Technical stuff](#technical-stuff) &nbsp; · &nbsp; [Why this was made](#why-this-was-made)

[Support Ripple Windows](https://buymeacoffee.com/arpanpramaz)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/alternatives-dark.png">
  <img src="assets/alternatives.png" width="960" alt="Ripple’s Alternatives page with a website icon beside each Install button, including VLC for Media Player">
</picture>

</div>

### What can I do with Ripple?

- **Clean up a PC.** Scan for temporary files and unused apps. Keep the apps you want, skip individual caches and review the list before anything goes.
- **Find a replacement.** Search 80 open source options by the app you use today. Try VLC for Media Player or LibreOffice for Office. Installing a replacement leaves the original in place.
- **Keep the parts of Windows you like.** Turn off transparency, keep animations, or leave both alone. Save your picks in a profile for the next PC.
- **Repair Windows.** Run the built-in repair tools separately from cleanup. You decide what to remove after restarting.

## How to install

Open the [latest release](https://github.com/arpan-pramanik/Ripple-Windows/releases/latest) and pick one file under **Assets**.

| Download | What to do |
| --- | --- |
| **Installer** · `.msi` | Run the installer, then open **Ripple Windows** from Start. |
| **Portable** · `-portable.zip` | Extract the whole folder and open `RippleWindows.exe`. Keep the fonts beside it. |

Ripple handles `update.txt` itself. If you’re using a version older than **1.0.0**, download your preferred build manually once. From **1.0.0** onward, use **Update now** in the app.

### If Windows blocks the download

Because personal GitHub builds are unsigned, Windows or your browser can pause the file the first time you run it. Confirm the file came from [Releases](https://github.com/arpan-pramanik/Ripple-Windows/releases) before allowing it.

1. **Microsoft Defender SmartScreen (`Windows protected your PC`):** Click **More info**, then click **Run anyway**.
2. **Downloaded `.zip` or `.msi` marked blocked:** Right-click the `.zip` (before extracting) or `.msi` → **Properties** → tick **Unblock** under **Security** → click **Apply** → **OK**. Or unblock in Windows PowerShell:

```powershell
Unblock-File -Path .\RippleWindows-*.zip
```

3. **Browser download warning:** Open your browser downloads list and choose **Keep** → **Show more** → **Keep anyway**.
4. **Windows 11 Smart App Control (`An app was blocked` with no `Run anyway` button):** Open **Windows Security → App & browser control → Smart App Control settings**. If it is set to **On**, unsigned binaries are blocked. Either [build Ripple locally from source](#technical-stuff) with `.\build.ps1 -NoMsi`, or switch Smart App Control to **Off** only if you are comfortable doing so (Windows 11 requires resetting Windows to turn Smart App Control back on once switched Off).
5. **Controlled folder access:** If Defender blocks folder writes, allow `RippleWindows.exe` under **Windows Security → Virus & threat protection → Manage ransomware protection → Allow an app through Controlled folder access**. Logs also fall back to `%LOCALAPPDATA%\Ripple Windows\Logs` automatically.

### Your first run

1. Read and accept the terms. For a local session, open **Settings → Continue offline**. Google sign-in needs a Google desktop client configured on the PC.
2. If a component is missing, a banner offers setup. Review the download or repair before confirming. You can skip WinGet if you only want to clean up Windows. Setup and update notices appear one at a time.
3. Windows asks for admin access for system cleanup, repairs and restore points. You can decline and still run a scan. Choose **Allow admin access** later if you need it.
4. Check the selected apps under **Apps**. Ripple can miss signs that you’ve used one. Choose the caches to clear under **Cleanup**. I’d leave **Prefetch** alone, especially on a hard drive.
5. Open **Review changes**, read through the list and save your work before applying it.

> [!IMPORTANT]
> Uninstalling an app can erase data it stores locally. Back up anything you want to keep. Use **Restore → Create point** to confirm you have a restore point. Ripple can continue even if Windows can’t create one.

## Technical stuff

Ripple is a C# desktop app built with WPF and Windows PowerShell. It targets Windows 10 and 11 with Windows PowerShell 5.1 and .NET Framework 4.8. On Windows 11 ARM64, use .NET Framework 4.8.1.

I’ve tested 32-bit and 64-bit processes on x64 Windows. Native 32-bit Windows and ARM64 hardware still need testing.

<details>
<summary><strong>What happens if something is missing?</strong></summary>

Ripple checks for .NET Framework and Windows PowerShell before starting a scan. It can download the Microsoft .NET Framework installer. Windows PowerShell 5.1 comes with Windows 10 version 1607 and later. If it’s missing, Ripple offers a separate repair using DISM and System File Checker. Older builds need Windows Update.

WinGet is optional for cleanup. On Windows 10 version 1809 or later, Ripple can download Microsoft App Installer and its dependencies for your PC. Try the app install or download again once setup finishes.

You can cancel a download before it reaches Windows setup. After that, follow the installer prompts. If Windows asks for a restart, save your work and restart when ready. If the Windows runtime is too damaged for Ripple to open, use Windows Update or Windows recovery first.

</details>

<details>
<summary><strong>Updates and downloads</strong></summary>

Ripple checks GitHub at launch and every six hours. It compares the three numbers in each stable version, so 1.10.0 comes after 1.9.0. Drafts and prereleases are skipped.

Finish your current task and choose **Update now**. Ripple verifies the matching installer or portable download, applies the update and reopens. Run Ripple under your regular Windows account to update.

</details>

<details>
<summary><strong>Cancel a run, restore settings or find the logs</strong></summary>

Choose **Cancel** and leave Ripple open until the current step reaches a safe stopping point. Ripple tries to undo preferences changed during that run. Cancelling a repair also stops the automatic restart.

**Restore → Undo settings** covers saved preferences applied through Review and leaves later edits alone. Undo them before uninstalling Ripple. Change power plans and Windows components back on their own pages.

Deleted files, removed app data, completed repairs and third-party installs can stay changed. Check **Activity** for the result of each step. Logs usually live in `C:\Ripple Windows\Logs`, with `%LOCALAPPDATA%\Ripple Windows\Logs` as a fallback. Check for personal paths before sharing a log.

</details>

<details>
<summary><strong>What Repair Windows runs</strong></summary>

Save your work and plug in your PC. Choose **Repair Windows** on Overview. Ripple runs DISM first, then System File Checker. Once both succeed, a 60-second restart countdown begins. Choose **Restart later** if you need more time.

After the restart, reopen Ripple to start cleanup.

</details>

<details>
<summary><strong>Profiles and Windows installation media</strong></summary>

Save your choices under **Profiles** and load them on another PC. The file leaves out accounts, app removals and cache cleanup. Review the options and use **Get apps** to install software.

**Setup media** lets you preview and save `Autounattend.xml`. Match the language and edition to your Windows image. Leave the edition blank if you’re unsure.

For installation media, mount a Windows ISO and choose a separate destination. Ripple copies selected driver and installer folders in full, so check their contents first. Building a bootable x64 ISO requires the Windows ADK deployment tools. Test it in a virtual machine before using it on a PC.

</details>

<details>
<summary><strong>Build from source and run the tests</strong></summary>

Open Windows PowerShell 5.1 in the project folder.

```powershell
.\build.ps1 -NoMsi
```

Open `dist\Mint\RippleWindows.exe`. To build the installer too, run `.\build.ps1` without the flag.

```powershell
.\build.ps1 -Test
.\build.ps1 -Test -TestX86
.\tests\Engine.tests.ps1
.\tests\ripple.tests.ps1
```

The desktop tests run a read-only scan. Cleanup and recovery tests use fixtures. [Windows builds](https://github.com/arpan-pramanik/Ripple-Windows/actions/workflows/windows.yml) run on pushes to main and pull requests.

</details>

Ripple Windows is open source under the [Apache License 2.0](LICENSE). The bundled [Roboto fonts](src/Roboto-LICENSE.txt) include their own license.

## Why this was made

I started Ripple on an i3 PC with 8 GB of RAM and a hard drive. I wanted to clear some space and get rid of the Windows apps I never opened. I also liked how my desktop looked, and I wanted to keep it that way.
