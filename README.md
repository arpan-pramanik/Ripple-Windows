<div align="center">

# Ripple Windows

A Windows debloater toolkit by [Arpan](https://arpanpramanik.in)

**[Download Ripple](https://github.com/arpan-pramanik/Ripple-Windows/releases)** &nbsp; · &nbsp; [Build it yourself](#build-it-yourself)

</div>

---

I started Ripple for an old PC with 8 GB of RAM and a hard drive. I wanted to see what was taking up space, remove the Windows apps I never opened, and keep the bits of Windows I actually liked.

Ripple puts those choices on one screen before you apply them. The first scan leaves your settings and apps alone.

## Pick a download

| If you want to... | Grab this |
| --- | --- |
| Keep Ripple in your Start menu | **Installer** · Run the `.msi` file. |
| Try it without installing | **Portable** · Extract the whole `.zip` and open `RippleWindows.exe`. Keep the fonts beside it. |

Both builds are in [Releases](https://github.com/arpan-pramanik/Ripple-Windows/releases). Choose the MSI or portable ZIP without `alpha` or `beta` in its name. The extra filenames let older versions find the same update.

## Repair or clean up?

If Windows is acting up, choose **Repair Windows** on the overview. Save your work and keep the PC plugged in. Ripple runs DISM first, then System File Checker. After both finish successfully, a 60-second countdown starts. Pick **Restart later** if you need more time.

Reopen Ripple after restarting to choose what to remove. Cleanup never starts on its own.

## First run

Read the terms and check the acceptance box. Both Google sign-in and offline mode require your agreement. After you continue, Windows will ask for permission to handle restore points, system cleanup and repairs. If you skip the prompt, you can still review apps, adjust your settings and clear your own caches. Choose **Allow admin access** later without starting over.

1. Choose **Sign in with Google** if you have a Google desktop client set up on this PC. To skip sign-in, open **Settings** and choose **Continue offline**. You can change the theme there too.
2. Open **Apps** and double-check the ticked boxes. Ripple can miss signs that you've used an app.
3. Pick what to clean. I'd leave **Prefetch** alone, especially on a hard drive. Windows uses it to open apps faster.
4. Open **Review changes**. If the list looks right, save your work and apply it.

> **Before you remove an app**
>
> Uninstalling can erase data stored inside that app. Back up anything you care about. Ripple can continue if Windows can't create a restore point, so use **Restore > Create point** first if you want to confirm you have one.

## Stopping a run

Click **Cancel** to stop at the next safe point. Leave Ripple open while the current step finishes. During a repair, cancelling also stops the automatic restart.

Ripple tries to undo preferences changed in that run. It leaves later edits alone. Files already deleted, removed app data, completed Windows repairs and third-party installs can stay changed. Check **Activity** before trying again.

Logs go to `C:\Ripple Windows\Logs` on a typical Windows install. If Windows won't allow that, check `%LOCALAPPDATA%\Ripple Windows\Logs`. Logs can contain local paths, so read them before sharing.

## A few things worth knowing

| Page | What you'll find |
| --- | --- |
| Appearance | Keep or turn off individual effects. Everything starts on **Keep**. |
| Cleanup | Temporary files and caches. Locked files are skipped. |
| Windows | Adjust background activity or start a separate repair. |
| Tune | Search for a setting or browse by category. **Open** takes you into Windows Settings. |
| Get apps | Pick software to install or download with WinGet. Built-in apps open in the Store. |
| Alternatives | Search by app name or task. Try Media Player to find VLC, or Microsoft Office to find LibreOffice. |
| Uninstall | Search installed desktop programs by name or publisher. Check the version and account before confirming. |
| Components | See which optional features and capabilities are available on this PC. |
| Profiles | Save your picks or capture the Tune options already active on your PC. |
| Setup media | Make a Windows answer file or put together an installation folder. |
| Activity | Progress and the result of each step. Check here if Windows skips something. |
| Restore | Undo saved preferences, find removed apps in the Store, or open Windows recovery. |

Installing an alternative keeps the original app. Try opening a few of your files in the replacement before uninstalling anything. Back up local data and close the program first. If more than one copy is installed or the uninstaller needs help, use **Installed apps in Settings**. For Windows apps, use **Apps**.

Changes in **Tune** go through **Review changes**. Power plans, app installs and Windows components have their own confirmation. Some settings take effect the next time you sign in.

**Undo settings** covers the preferences you applied through Review. It leaves later edits alone. Switch power plans and Windows components back on their own pages. It can't bring back deleted files or app data. If you're uninstalling Ripple and want your old preferences back, undo them first.

<details>
<summary><strong>Moving to a new PC?</strong></summary>

1. Select the apps and settings you want. Go to **Profiles** and save your plan.
2. Load the file on the other PC. Review your settings, then go to **Get apps** to install the software. The file leaves out accounts, removals and cache cleanup.
3. For a fresh install, use **Setup media** to preview and save `Autounattend.xml`. Match the language and edition to your Windows image. Leave the edition blank if you're unsure.

You can also mount a Windows ISO and choose it under **Installation media**. Pick a separate destination and check the contents of any driver or installer folders you include. Ripple copies those folders in full. Only use drivers you trust and keep a backup of your files.

To build a bootable x64 ISO, install the Windows ADK deployment tools first. Test the image in a VM before using it on a PC. Windows still asks where to install and how to set up your account.

</details>

<details>
<summary><strong>Will it run on my PC?</strong></summary>

Ripple targets Windows 10 and 11 with Windows PowerShell 5.1 and .NET Framework 4.8. On Windows 11 ARM64, use .NET Framework 4.8.1. There's no specific processor, RAM size or drive type required.

I've tested 32-bit and 64-bit processes on x64 Windows. Native 32-bit Windows and ARM64 hardware still need testing.

</details>

<details>
<summary><strong>How do updates work?</strong></summary>

Ripple checks when you open it and every six hours after that. When the banner appears, finish your current task and click **Update now**. Ripple downloads the matching package, installs it and reopens.

Updates run under your regular Windows account. If you're on 0.0.4 or 0.0.5, grab a newer build from [Releases](https://github.com/arpan-pramanik/Ripple-Windows/releases) first. Private releases require GitHub CLI signed in with access to this repo.

</details>

## Build it yourself

From the project folder in Windows PowerShell 5.1, run

```powershell
.\build.ps1 -NoMsi
```

Open `dist\Mint\RippleWindows.exe`. For the installer too, run `.\build.ps1` without the flag.

<details>
<summary><strong>Run the checks</strong></summary>

```powershell
.\build.ps1 -Test
.\build.ps1 -Test -TestX86
.\tests\Engine.tests.ps1
.\tests\ripple.tests.ps1
```

The desktop tests run a read-only scan. Cleanup and recovery tests use fixtures. [Windows builds](https://github.com/arpan-pramanik/Ripple-Windows/actions/workflows/windows.yml) run on pushes to main and pull requests.

</details>

---

Ripple uses [Roboto](src/Roboto-LICENSE.txt).
