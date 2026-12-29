# Ripple Windows

A Windows debloater toolkit by [Arpan](https://arpanpramanik.in)

## Getting started

Pick the MSI or extract the portable ZIP from [Releases](https://github.com/arpan-pramanik/Ripple-Windows/releases).

Choose **Continue offline** to skip sign-in. Start with a scan. Check the selected apps, choose what to clean and open **Review changes** before applying anything.

> Removing an app can also erase its local data. Back up what you need first. **Restore** can undo preferences, but it cannot recover removed files.

## Build it yourself

From Windows PowerShell 5.1, run the following in the project folder.

```powershell
.\build.ps1 -Test
.\build.ps1
```
