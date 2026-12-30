#!/usr/bin/env bash
# Windows 10/11. Run as the user to tune, from Git Bash or WSL with Windows interop.
# Save open work, close apps and installers, and plug in the computer before running.
# No remote scripts, global app deprovisioning, service changes or scheduled jobs.
# Windows can ignore legacy settings on newer builds. Leave Recall policies
# alone because turning off snapshot storage can delete the user's snapshots.
set -euo pipefail
options=''
keep_prefetch=true
gold='' cyan='' muted='' reset=''
if [[ -t 1 && -z ${NO_COLOR:-} && ${TERM:-} != dumb ]]; then
  gold=$'\e[1;93m' cyan=$'\e[1;96m' muted=$'\e[90m' reset=$'\e[0m'
  options+=' -Color'
fi
dashboard=false
if [[ -t 0 && -t 1 ]]; then
  options+=' -Interactive'
  if [[ ${TERM:-} != dumb ]] && read -r rows cols < <(stty size 2>/dev/null) &&
      [[ $rows =~ ^[0-9]{2,4}$ && $cols =~ ^[0-9]{2,4}$ ]] &&
      (( rows >= 22 && cols >= 76 )); then
    dashboard=true
  fi
fi
banner() {
printf '\n%s' "$cyan"
cat <<'LOGO'
      ██╗    ██╗██╗███████╗ ██████╗ ██████╗
      ██║    ██║██║██╔════╝██╔═══██╗██╔══██╗
      ██║ █╗ ██║██║███████╗██║   ██║██████╔╝
      ██║███╗██║██║╚════██║██║   ██║██╔══██╗
      ╚███╔███╔╝██║███████║╚██████╔╝██║  ██║
       ╚══╝╚══╝ ╚═╝╚══════╝ ╚═════╝ ╚═╝  ╚═╝
LOGO
printf '%s       ︽ %sby Arpan  ·  arpanpramanik.in%s\n\n' "$gold" "$muted" "$reset"
}
for arg in "$@"; do
  case "$arg" in
    --preview) options+=' -Preview' ;;
    --keep-prefetch) keep_prefetch=true ;;
    --clear-prefetch) keep_prefetch=false ;;
    --keep-apps) options+=' -KeepApps' ;;
    --undo-settings) options+=' -Undo' ;;
    --plain) dashboard=false; options+=' -Transcript' ;;
    -h|--help)
      banner
      cat <<'HELP'
bash ripple.sh [--preview] [--keep-apps] [--clear-prefetch] [--plain]
bash ripple.sh --undo-settings [--preview]

Enter a number to switch a visual feature between KEEP and OFF.
Press Enter on a blank line to continue. KEEP leaves the setting as is.
--preview lets you try the choices without changing Windows.
--plain prints a scrolling transcript instead of the live dashboard.

The default run changes current-user settings, uninstalls eligible unused
Store apps and cleans selected caches and stale temp files. Use the desktop
app for a separate Windows repair. Apps with signs of use require individual approval. Enter keeps
the app. Uninstalling can erase local app data. Approve the Windows
administrator prompt for the system stage.
Clearing Prefetch can slow the next few launches. No automatic restart.
Undo restores saved preferences only. It cannot restore apps or caches.
Exit 0 = completed, 1 = stopped, 2 = review warnings, 64 = invalid option.
HELP
      exit 0 ;;
    *) printf 'Unknown option: %s. Try --help.\n' "$arg" >&2; exit 64 ;;
  esac
done
if $keep_prefetch; then options+=' -KeepPrefetch'; fi
if $dashboard; then options+=" -Dashboard -Rows $rows -Cols $cols"; else banner; fi

# Use Windows PowerShell 5.1 for the inbox Appx and DeliveryOptimization modules.
if ! ps_exe=$(type -P powershell.exe); then
  echo 'Run from Git Bash on Windows, or WSL with Windows interop enabled.' >&2
  exit 1
fi
# Load the embedded script from this file so the terminal remains available
# for questions. Quote the path as a PowerShell string, including apostrophes.
if type -P cygpath >/dev/null; then
  source_path=$(cygpath -aw -- "${BASH_SOURCE[0]}")
else
  source_path=$(wslpath -aw "${BASH_SOURCE[0]}")
fi
source_path=${source_path//\'/\'\'}
MSYS2_ARG_CONV_EXCL='*' "$ps_exe" -NoLogo -NoProfile -NonInteractive -Command \
  "\$ErrorActionPreference='Stop'; \$src=[IO.File]::ReadAllText('$source_path');" \
  "\$start=\$src.IndexOf('param([switch]'+'\$Preview'); \$end=\$src.LastIndexOf('POWERSHELL');" \
  "& ([scriptblock]::Create(\$src.Substring(\$start,\$end-\$start))) $options"
exit 0
: <<'POWERSHELL'
param([switch]$Preview, [switch]$KeepPrefetch, [switch]$KeepApps, [switch]$Undo,
      [switch]$Interactive, [switch]$Color, [switch]$Dashboard, [switch]$Transcript,
      [int]$Rows=24, [int]$Cols=80)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$win = [Environment]::GetFolderPath('Windows')
$local = [Environment]::GetFolderPath('LocalApplicationData')
$build = [Environment]::OSVersion.Version.Build
$runId = [guid]::NewGuid().ToString('N')
$script:issues = 0
$script:log = $null
$script:changes = 0
$script:removed = 0
$script:asked = [Collections.Generic.List[string]]::new()
$script:planned = [Collections.Generic.List[string]]::new()
$script:cacheFiles = $script:cacheBytes = 0L
$script:off = @{}
$script:step = 0
$script:title = 'Starting Ripple Windows'
$script:detail = 'Checking Windows'
$script:percent = $null
$script:screen = @()
$script:recent = [Collections.Generic.Queue[string]]::new()
$script:history = [Collections.Generic.List[string]]::new()
$script:clock = [Diagnostics.Stopwatch]::StartNew()
$script:lastPaint = -1000
$script:height = [Math]::Min(7, $Rows - 19)
$script:width = [Math]::Min(94, $Cols - 4)
$esc = [char]27
$accent = $yellow = $dim = $reset = $strong = ''
if ($Color) {
    $accent = "$esc[1;96m"
    $yellow = "$esc[1;93m"
    $dim = "$esc[90m"
    $strong = "$esc[1m"
    $reset = "$esc[0m"
}

# One terminal frame, written in a single pass. Keep the cursor on the input
# line. No alternate screen, hidden cursor, extra programs or polling thread.
function Fit-Line([string]$text, [int]$length) {
    $text = $text -replace '[\x00-\x1f\x7f-\x9f]', ' '
    if ($text.Length -le $length) { return $text }
    return $text.Substring(0,$length-3) + '...'
}
function Show-Panel([string]$prompt='', [switch]$Force) {
    if (!$Dashboard) { return }
    $ms = $script:clock.ElapsedMilliseconds
    if (!$Force -and !$prompt -and $ms - $script:lastPaint -lt 125) { return }
    $script:lastPaint = $ms
    $w = $script:width
    $rule = [string][char]0x2500
    $mode = if ($Preview) { 'PREVIEW' } elseif ($Undo) { 'RESTORE' } else { 'LIVE' }
    $elapsed = $script:clock.Elapsed.ToString('hh\:mm\:ss')
    $brand = "$yellow$([char]0x25CE)$reset $strong" + 'RIPPLE WINDOWS' + "$reset  $dim" + 'by Arpan' + "$reset"
    $right = "arpanpramanik.in  /  $mode"
    $tabs = @('Appearance','Settings','Apps','Cache','System')
    if ($Undo) { $tabs = @('Restore') }
    $trail = for ($i = 0; $i -lt $tabs.Count; $i++) {
        $n = $i + 1
        if ($n -eq $script:step) { "$accent[$n $($tabs[$i])]$reset" }
        elseif ($n -lt $script:step) { "$dim+ $($tabs[$i])$reset" }
        else { "$dim$n $($tabs[$i])$reset" }
    }
    $lines = @(
        $brand + (' ' * ($w - 19 - $right.Length)) + "$dim$right$reset"
        "$dim$($rule * $w)$reset"
        ($trail -join '    ')
        ''
        "$strong$script:title$reset"
    )
    if ($script:screen.Count) { $lines += $script:screen }
    else {
        $lines += ''
        $lines += Fit-Line $script:detail $w
        $lines += ''
        if ($null -ne $script:percent) {
            $filled = [Math]::Floor($script:percent * 0.4)
            $lines += "$accent$(([string][char]0x2501) * $filled)$dim$($rule * (40-$filled))$reset  $script:percent%"
        }
        $lines += ''
        $lines += "  $accent$script:changes$reset settings    $accent$script:removed$reset apps removed    $yellow$script:issues$reset warnings"
    }
    while ($lines.Count -lt 14) { $lines += '' }
    $lines += "$dim$($rule * 2) $reset" + 'Terminal' + " $dim$($rule * ($w - 22))  $elapsed$reset"
    foreach ($line in $script:recent) { $lines += "$dim$([char]0x2502)$reset " + (Fit-Line $line ($w-2)) }
    while ($lines.Count -lt (15 + $script:height)) { $lines += '' }
    $lines += "$dim$($rule * $w)$reset"
    if (!$prompt) { $prompt = if ($Preview) { 'Preview only. No changes will be made.' } else { 'Working...' } }
    $lines += "$accent> $reset$prompt"
    $frame = "$esc[H$esc[2K  " + ($lines -join ("`r`n$esc[2K  ")) + "$esc[J"
    Write-Host $frame -NoNewline
}
function Read-Choice($prompt) {
    if ($Dashboard) { Show-Panel $prompt -Force }
    else { Write-Host "  $accent> $reset$prompt" -NoNewline }
    return [Console]::ReadLine()
}
function Report($message, $style = '', [switch]$LogOnly) {
    if ($Dashboard) {
        $limit = $script:width - 2
        foreach ($entry in ([string]$message -split '\r?\n')) {
            $rest = $entry -replace '[\x00-\x1f\x7f-\x9f]', ' '
            do {
                $length = [Math]::Min($rest.Length,$limit)
                if ($rest.Length -gt $limit) {
                    $space = $rest.LastIndexOf(' ',$limit)
                    if ($space -gt $limit/2) { $length = $space }
                }
                $piece = $rest.Substring(0,$length)
                $script:recent.Enqueue($piece)
                if ($script:recent.Count -gt $script:height) { [void]$script:recent.Dequeue() }
                $script:history.Add($piece)
                $rest = $rest.Substring($length).TrimStart()
            } while ($rest.Length)
        }
        Show-Panel
    } elseif (!$LogOnly -or $Transcript) { Write-Host "  $style$message$reset" }
    if ($script:log) { [IO.File]::AppendAllText($script:log, "$message" + [Environment]::NewLine) }
}
function Section($number, $name) {
    $script:step = [int]($number.Split('/')[0])
    $script:title = $name
    $script:screen = @()
    $script:detail = if ($Undo) { 'Restoring your previous preferences.' } else {
        @('','Keep your current settings or choose what to turn off.',
          'Checking preferences and background activity.',
          'Looking for optional apps installed on your account.',
          'Checking for old temporary files and unlocked caches.',
          'Preparing system cleanup.')[$script:step]
    }
    if (!$Dashboard) { Write-Host '' }
    Report ("{0}   {1}" -f $number,$name) $accent
    Show-Panel -Force
}
function Warn($message) {
    $script:issues++
    Report "WARNING - $message" $yellow
}

# Shared by the two stages. Refuse junctions, symlinks, UNC paths and inaccessible
# ancestors. Only explicitly identified cache files can reach File.Delete.
function Test-PlainDirectory {
    param([string]$path)
    if ($path -notmatch '^[a-z]:\\' -or [IO.Path]::GetFullPath($path) -ne $path) { return $false }
    $dir = [IO.DirectoryInfo]::new($path)
    while ($dir) {
        $attr = [IO.File]::GetAttributes($dir.FullName)
        if (($attr -band 1040) -ne 16) { return $false } # Directory, no ReparsePoint
        $dir = $dir.Parent
    }
    return $true
}
function Clear-CacheFiles {
    param($path, $pattern, $label, [int]$days = 0, [switch]$Nested)
    $count = $skipped = $bytes = 0L
    $cutoff = [DateTime]::UtcNow.AddDays(-$days)
    $pending = [Collections.Generic.Stack[string]]::new()
    $pending.Push($path)
    while ($pending.Count) {
        $here = $pending.Pop()
        try {
            if (!(Test-PlainDirectory $here)) { $skipped++; continue }
            $entries = [IO.DirectoryInfo]::new($here).GetFileSystemInfos()
        } catch [IO.DirectoryNotFoundException], [IO.FileNotFoundException] { continue }
          catch { $skipped++; continue }
        foreach ($item in $entries) {
            if ($script:stopSignal -and $script:stopSignal.WaitOne(0)) { return }
            try {
                if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { $skipped++; continue }
                if ($item -is [IO.DirectoryInfo]) {
                    if ($Nested -and $item.FullName.Length -lt 245) { $pending.Push($item.FullName) }
                    continue
                }
                if ($item.Name -notmatch $pattern) { continue }
                $item.Refresh()
                if (!$item.Exists -or ($item.Attributes -band 1029)) { $skipped++; continue } # link, system, read-only
                if ($days -and ($item.LastWriteTimeUtc -ge $cutoff -or $item.CreationTimeUtc -ge $cutoff -or
                    $item.FullName -match '(recover|autosave|backup|unsaved|pending|rollback)')) { continue }
                if ($item.Extension -eq '.dxcache' -and
                    ([IO.File]::Exists($item.FullName + '-shm') -or [IO.File]::Exists($item.FullName + '-wal'))) {
                    $skipped++
                    continue
                }
                $size = $item.Length
                if (!$Preview) {
                    if (!(Test-PlainDirectory $here)) { $skipped++; continue }
                    [IO.File]::Delete($item.FullName)
                }
                $count++
                $bytes += $size
            } catch { $skipped++ }
        }
    }
    $script:cacheFiles += $count
    $script:cacheBytes += $bytes
    Report ("{0} - {1} files, {2:N1} MiB, {3} locked or skipped" -f $label,$count,($bytes/1MB),$skipped)
}

function Clear-UserCaches {
    $temp = "$local\Temp"
    if ([IO.Path]::GetTempPath().TrimEnd('\') -eq $temp) {
        # User temp subfolders may contain recovery files. Only match stale temp extensions.
        Clear-CacheFiles $temp '\.(tmp|temp|cache)$' 'User Temp (7+ days)' 7 -Nested
    } else { Report 'Keeping custom or redirected user Temp.' }
    Clear-CacheFiles "$local\Microsoft\Windows\Explorer" '^thumbcache_[a-z0-9_]+\.db$' 'Thumbnail cache'
    Clear-CacheFiles "$local\D3DSCache" '\.(cache|bin|dxcache)$' 'Direct3D cache' -Nested
    foreach ($browser in @('msedge','chrome')) {
        $vendor = if ($browser -eq 'chrome') { 'Google\Chrome' } else { 'Microsoft\Edge' }
        $base = "$local\$vendor\User Data"
        if (![IO.Directory]::Exists($base)) { continue }
        if (Get-Process -Name $browser -ErrorAction SilentlyContinue) {
            Report "Keeping $browser cache while the browser is running."
            continue
        }
        if (!(Test-PlainDirectory $base)) { continue }
        foreach ($profile in [IO.Directory]::GetDirectories($base)) {
            if ([IO.Path]::GetFileName($profile) -notmatch '^(Default|Profile [0-9]+)$') { continue }
            # Chromium disk cache entries only. Never traverse the rest of a profile.
            Clear-CacheFiles "$profile\Cache\Cache_Data" '^([a-f0-9]{16}_[01s]|f_[a-f0-9]{6}|data_[0-3]|index)$' "$browser HTTP cache"
        }
    }
}

# Exact Microsoft Store package families, never provisioned packages or other users.
# Preserve Xbox sign-in, Gaming Services, Windows Search, Office, family controls
# and system AI components. The Office Hub entry is the Microsoft 365 front end.
$appNames = @{
    'Microsoft.XboxApp' = 'Xbox Console Companion'
    'Microsoft.GamingApp' = 'Xbox'
    'Microsoft.XboxGameOverlay' = 'Xbox Game Bar Plugin'
    'Microsoft.XboxGamingOverlay' = 'Xbox Game Bar'
    'Microsoft.XboxSpeechToTextOverlay' = 'Xbox Speech to Text Overlay'
    'Microsoft.WindowsFeedbackHub' = 'Feedback Hub'
    'Microsoft.Copilot' = 'Microsoft Copilot'
    'Microsoft.MicrosoftOfficeHub' = 'Microsoft 365 Copilot (Office Hub)'
    'Microsoft.549981C3F5F10' = 'Cortana'
    'Microsoft.BingSearch' = 'Bing Search'
    'Microsoft.BingNews' = 'Microsoft News'
    'Microsoft.BingWeather' = 'MSN Weather'
    'Microsoft.WindowsMaps' = 'Windows Maps'
    'Microsoft.MixedReality.Portal' = 'Mixed Reality Portal'
    'Microsoft.SkypeApp' = 'Skype'
    'Microsoft.People' = 'People'
    'Microsoft.Getstarted' = 'Tips'
    'MicrosoftCorporationII.MicrosoftFamily' = 'Microsoft Family Safety'
}

function Test-EmptySettings($family, $root) {
    # Unused packages can already have an empty settings.dat hive. Check both
    # stores through WinRT, including named child containers. Fail closed.
    $manager = [Windows.Management.Core.ApplicationDataManager,Windows.Management.Core,ContentType=WindowsRuntime]
    $data = $manager::CreateForPackageFamily($family)
    if ($data.LocalFolder.Path -ne "$root\LocalState" -or $data.Version -ne 0) { return $false }
    $type = [Windows.Storage.ApplicationDataContainer,Windows.Storage,ContentType=WindowsRuntime]
    $collection = $type.GetProperty('Containers').PropertyType.GetInterfaces() |
        Where-Object { $_.GetProperty('Count') } | Select-Object -First 1
    foreach ($store in @($data.LocalSettings, $data.RoamingSettings)) {
        if ($store.Values.Count -ne 0 -or $collection.GetProperty('Count').GetValue($store.Containers) -ne 0) {
            return $false
        }
    }
    return $true
}

function Get-AppAction($pkg) {
    if (!$appNames.ContainsKey($pkg.Name) -or $pkg.PackageFamilyName -ne ($pkg.Name + '_8wekyb3d8bbwe') -or
        $pkg.SignatureKind -ne 'Store' -or $pkg.NonRemovable -ne $false -or
        $pkg.IsFramework -or $pkg.IsDevelopmentMode -or $pkg.Status -ne 'Ok' -or
        !$pkg.InstallLocation -or [IO.Path]::GetPathRoot($pkg.InstallLocation) -ne [IO.Path]::GetPathRoot($win)) { return 'Keep' }
    foreach ($process in $runningPaths) {
        if ($process.StartsWith($pkg.InstallLocation + '\', [StringComparison]::OrdinalIgnoreCase)) { return 'Running' }
    }
    $family = $pkg.PackageFamilyName
    $root = "$local\Packages\$family"
    if (!(Test-PlainDirectory "$local\Packages")) { return 'Keep' }
    try { if (!(Test-PlainDirectory $root)) { return 'Keep' } }
    catch [IO.DirectoryNotFoundException], [IO.FileNotFoundException] { return 'Remove' }
    $hasHive = $false
    $used = $false
    foreach ($dir in [IO.DirectoryInfo]::new($root).GetFileSystemInfos()) {
        if ($dir.Attributes -band 1024) { return 'Keep' }
        if ($dir -isnot [IO.DirectoryInfo]) { $used = $true; continue }
        foreach ($file in $dir.GetFileSystemInfos()) {
            if ($file.Attributes -band 1024) { return 'Keep' }
            if ($dir.Name -eq 'AC' -and $file -is [IO.DirectoryInfo] -and
                $file.Name -in @('INetCache','INetCookies','INetHistory','Temp') -and
                !$file.GetFileSystemInfos().Length) { continue }
            if ($dir.Name -ne 'Settings' -or $file -isnot [IO.FileInfo] -or
                $file.Name -notmatch '^(roaming\.lock|settings\.dat(\.LOG[12])?)$') {
                $used = $true
                break
            }
            $hasHive = $true
        }
    }
    if ($used -or ($hasHive -and !(Test-EmptySettings $family $root))) { return 'Ask' }
    return 'Remove'
}

function Confirm-AppRemoval($name, $running) {
    if (!$Interactive -or $Preview) { return $false }
    $reason = if ($running) { 'This app is open. Save your work and close it before choosing Yes.' }
              else { 'This app has local data. You may have used it before.' }
    $script:screen = @(
        ''
        "$accent$name$reset"
        $reason
        ''
        'Removing it may free space and reduce background activity.'
        "$yellow" + 'Windows can erase settings, offline files and unsynced data.' + "$reset"
        ''
        'Press Enter to keep the app.'
    )
    if (!$Dashboard) { foreach ($line in $script:screen) { Write-Host "  $line" } }
    try {
        while ($true) {
            $answer = Read-Choice "Remove $name from this account? [y/N] "
            if ($null -eq $answer -or $answer.Trim() -match '^(n|no)?$') { return $false }
            if ($answer.Trim() -match '^y(es)?$') { return $true }
            Report 'Type Y to remove or press Enter to keep it.'
        }
    } finally { $script:screen = @() }
}

function Get-RunningPaths {
    Get-Process | ForEach-Object { if ($_.Path) { $_.Path } }
}

function Invoke-AppCleanup {
    $packages = @(Get-AppxPackage -PackageTypeFilter Main | Where-Object { $appNames.ContainsKey($_.Name) } |
        Sort-Object { $appNames[$_.Name] })
    if (!$packages.Count) { Report 'No matching apps installed.'; return }
    $index = 0
    foreach ($pkg in $packages) {
        $name = $appNames[$pkg.Name]
        $index++
        $script:detail = "Checking $index of $($packages.Count)    $name"
        Show-Panel -Force
        try {
            $runningPaths = @(Get-RunningPaths)
            $action = Get-AppAction $pkg
            if ($action -notin @('Ask','Running','Remove')) {
                Report "Keep     $name (protected or unverified)"
                continue
            }
            if ($action -ne 'Remove') {
                if ($Preview) {
                    $reason = if ($action -eq 'Running') { 'open now' } else { 'local data' }
                    $script:asked.Add($name)
                    Report "Ask      $name ($reason)" $yellow
                    continue
                }
                if (!(Confirm-AppRemoval $name ($action -eq 'Running'))) {
                    Report "Kept     $name"
                    continue
                }
                # Never force a running app to close. Recheck after the user responds.
                $runningPaths = @(Get-RunningPaths)
                $action = Get-AppAction $pkg
                if ($action -notin @('Ask','Remove')) {
                    Report "Kept     $name (still open or unavailable)" $yellow
                    continue
                }
            }
            if ($Preview) { $script:planned.Add($name); Report "Remove   $name (no usage detected)"; continue }
            Remove-AppxPackage -Package $pkg.PackageFullName -Confirm:$false -ErrorAction Stop
            $script:removed++
            Report "Removed  $name" $accent
        } catch { Warn "Keeping $name - $($_.Exception.Message)" }
    }
}

# Only these current-user DWORD preferences are writable. Back up the original
# state once per setting and never use backup contents as registry paths.
function Set-Preference($path, $name, [int]$value) {
    if ($script:stopSignal -and $script:stopSignal.WaitOne(0)) { return }
    $key = $backup = $null
    $id = "$path|$name"
    $label = $name
    if ($path -like '*\BackgroundAccessApplications\*') { $label = "$($path.Split('\')[-1]) $name" }
    try {
        $key = $hive.OpenSubKey($path, !$Preview)
        $old = $null
        if ($key -and ($key.GetValueNames() -contains $name)) {
            if ($key.GetValueKind($name) -ne 'DWord') { Report "Keeping non-DWORD $label"; return }
            $old = $key.GetValue($name)
        }
        $backup = $hive.OpenSubKey($backupPath, !$Preview)
        $saved = if ($backup) { $backup.GetValue($id, $null, 'DoNotExpandEnvironmentNames') }
        if ($Undo) {
            if ($null -eq $saved) { return }
            if ($old -ne $value) { Report "Keeping later change to $label"; return }
            if ($saved -notmatch '^(absent|-?[0-9]{1,10})$') { throw 'Invalid backup' }
            Report "Restore $label to $saved" -LogOnly
            if ($Preview) { $script:changes++; return }
            if ($saved -eq 'absent') { $key.DeleteValue($name) }
            else { $key.SetValue($name, [int]$saved, 'DWord') }
            $backup.DeleteValue($id)
            $after=if($saved -ne 'absent'){[int]$saved}
            $savedAfter=$null
        } else {
            if ($old -eq $value) { return }
            Report "Set $label to $value" -LogOnly
            if ($Preview) { $script:changes++; return }
            if (!$backup) { $backup = $hive.CreateSubKey($backupPath) }
            if ($null -eq $saved) {
                $original = if ($null -eq $old) { 'absent' } else { [string]$old }
                $backup.SetValue($id, $original, 'String')
                $backup.Flush()
            }
            if (!$key) { $key = $hive.CreateSubKey($path) }
            $key.SetValue($name, $value, 'DWord')
            $after=$value
            $savedAfter=if($null -eq $saved){$original}else{$saved}
        }
        if ($null -ne $script:journal) {
            $script:journal.Push([pscustomobject]@{
                hive=$hive; path=$path; name=$name; store=$backupPath; id=$id
                before=$old; after=$after; savedBefore=$saved; savedAfter=$savedAfter
            })
        }
        $script:changes++
    } catch { Warn "$label - $($_.Exception.Message)" }
    finally {
        if ($key) { $key.Dispose() }
        if ($backup) { $backup.Dispose() }
    }
}
function Select-Appearance {
    $feed = if ($build -ge 22000) { 'Widgets' } else { 'News and weather' }
    $choices = @(
        @('Transparency', 'Make menus and the taskbar solid.'),
        @($feed, 'Hide news and weather on the taskbar.'),
        @('Built-in Copilot', 'Turn off old Copilot and hide its button.'),
        @('Search artwork', 'Hide pictures in the search box.'),
        @('Web suggestions', 'Reduce Bing results and search hints.'),
        @('Windows tips', 'Hide suggested apps and tips in Windows.'),
        @('Game Bar tips', 'Hide the welcome panel when a game starts.'),
        @('Feedback requests', 'Stop Windows asking you to rate features.')
    )
    $script:off = @{}
    if (!$Interactive) { Report 'Appearance unchanged. Run in a terminal to choose what to turn off.'; return $true }
    $hint = 'Type 1 3 and press Enter to switch those two choices together.'
    while ($true) {
        $script:screen = @(for ($i=0; $i -lt $choices.Count; $i++) {
            $n = $i+1
            $status = if ($script:off[$n]) { "$yellow OFF$reset" } else { "$dim" + 'KEEP' + "$reset" }
            "{0}{1}{2}  {3}  {4,-18} {5}" -f $accent,$n,$reset,$status,$choices[$i][0],$choices[$i][1]
        })
        $script:screen += "$dim$hint$reset"
        if (!$Dashboard) { foreach ($line in $script:screen) { Write-Host "  $line" } }
        $answer = Read-Choice 'Numbers to switch  /  Enter to continue  /  Q to quit   '
        if ($null -eq $answer -or $answer.Trim() -eq 'q') { return $false }
        if (!$answer.Trim()) { break }
        if ($answer.Trim() -notmatch '^[1-8]([, ]+[1-8])*$') {
            $hint = 'Choose numbers 1 to 8 separated by spaces, or press Enter.'
            continue
        }
        foreach ($id in ($answer.Trim() -split '[, ]+' | Select-Object -Unique)) {
            $n = [int]$id
            $script:off[$n] = !$script:off[$n]
        }
        $hint = 'KEEP leaves the current setting alone. OFF turns the feature off.'
    }
    $script:screen = @()
    foreach ($n in 1..8) {
        if ($script:off[$n]) { Report "Selected OFF - $($choices[$n-1][0])" }
    }
    return $true
}
function Update-Preferences {
    $hive = [Microsoft.Win32.Registry]::CurrentUser
    # Keep the original backup location so Ripple Windows can undo earlier runs.
    $backupPath = 'Software\WindowsTune\SavedPreferencesV1'
    $cv = 'Software\Microsoft\Windows\CurrentVersion'
    $policies = 'Software\Policies\Microsoft\Windows'
    if (!$SkipTune -or $Undo) {
        Set-Preference 'System\GameConfigStore' 'GameDVR_Enabled' 0
        Set-Preference "$cv\GameDVR" 'AppCaptureEnabled' 0
        Set-Preference "$cv\Privacy" 'TailoredExperiencesWithDiagnosticDataEnabled' 0
        Set-Preference "$cv\ContentDeliveryManager" 'SilentInstalledAppsEnabled' 0
    }
    if ($Undo -or $script:off[7]) { Set-Preference 'Software\Microsoft\GameBar' 'ShowStartupPanel' 0 }
    if ($Undo -or $script:off[8]) { Set-Preference 'Software\Microsoft\Siuf\Rules' 'NumberOfSIUFInPeriod' 0 }
    if ($Undo -or $script:off[1]) { Set-Preference "$cv\Themes\Personalize" 'EnableTransparency' 0 }
    if ($Undo -or $script:off[4]) { Set-Preference "$cv\SearchSettings" 'IsDynamicSearchBoxEnabled' 0 }
    if ($Undo -or $script:off[5]) {
        Set-Preference "$cv\Search" 'BingSearchEnabled' 0
        Set-Preference "$policies\Explorer" 'DisableSearchBoxSuggestions' 1
    }
    if ($Undo -or $script:off[3]) {
        Set-Preference "$policies\WindowsCopilot" 'TurnOffWindowsCopilot' 1
        if ($build -ge 22000 -or $Undo) { Set-Preference "$cv\Explorer\Advanced" 'ShowCopilotButton' 0 }
    }
    if ($Undo -or $script:off[6]) {
        foreach ($name in @('SoftLandingEnabled','SystemPaneSuggestionsEnabled',
                            'SubscribedContent-310093Enabled','SubscribedContent-338389Enabled',
                            'SubscribedContent-338393Enabled','SubscribedContent-353694Enabled','SubscribedContent-353696Enabled')) {
            Set-Preference "$cv\ContentDeliveryManager" $name 0
        }
    }
    if ($Undo -or $script:off[2]) {
        if ($build -ge 22000 -or $Undo) { Set-Preference "$cv\Explorer\Advanced" 'TaskbarDa' 0 }
        if ($build -lt 22000 -or $Undo) { Set-Preference "$cv\Feeds" 'ShellFeedsTaskbarViewMode' 2 }
    }
    if ($SkipTune -and !$Undo) { return }
    # Limit background execution for specific optional UWP apps on supported builds.
    # Leave messaging, contacts, location, family monitoring and account services alone.
    foreach ($app in @('Microsoft.WindowsFeedbackHub','Microsoft.BingNews','Microsoft.BingWeather',
                       'Microsoft.Getstarted','Microsoft.Copilot','Microsoft.549981C3F5F10',
                       'Microsoft.XboxApp','Microsoft.XboxGamingOverlay','Microsoft.GamingApp')) {
        $path = "$cv\BackgroundAccessApplications\" + $app + '_8wekyb3d8bbwe'
        if (!$Undo -and ![IO.Directory]::Exists("$local\Packages\" + $app + '_8wekyb3d8bbwe')) { continue }
        Set-Preference $path 'Disabled' 1
        Set-Preference $path 'DisabledByUser' 1
    }
}

# The elevated process receives only these fixed functions, a GUID and a Boolean.
# It does not read code, user paths or arguments from a writable staging file.
$systemStage = {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    $win = [Environment]::GetFolderPath('Windows')
    $Preview = $false
    $script:failed = $false
    function Report($message) {
        $writer.WriteLine($message)
        $writer.Flush()
    }
    function Run-Repair($tool, $arguments) {
        Report "Starting $tool $arguments"
        $proc = [Diagnostics.Process]::new()
        try {
            $proc.StartInfo.FileName = "$win\System32\$tool"
            $proc.StartInfo.Arguments = $arguments
            $proc.StartInfo.UseShellExecute = $false
            $proc.StartInfo.CreateNoWindow = $true
            $proc.StartInfo.RedirectStandardOutput = $true
            $proc.StartInfo.RedirectStandardError = $true
            if ($tool -eq 'sfc.exe') { $proc.StartInfo.StandardOutputEncoding = [Text.Encoding]::Unicode }
            [void]$proc.Start()
            $errors = $proc.StandardError.ReadToEndAsync()
            while ($null -ne ($line = $proc.StandardOutput.ReadLine())) {
                $line = $line.Replace([string][char]0,'').Trim()
                if ($line) { Report $line }
            }
            $proc.WaitForExit()
            if ($errors.Result.Trim()) { Report $errors.Result.Trim() }
            Report "$tool exit code $($proc.ExitCode)"
            if ($proc.ExitCode -eq 3010) { Report 'Windows requires a restart.' }
            if ($proc.ExitCode -ne 0) { $script:failed = $true }
        } catch { $script:failed = $true; Report "Failed to run $tool - $($_.Exception.Message)" }
        finally { $proc.Dispose() }
    }
    if (!(Test-PlainDirectory "$win\Logs")) { exit 1 }
    $stream = [IO.File]::Open("$win\Logs\Ripple Windows-$runId.log",'CreateNew','Write','Read')
    $writer = [IO.StreamWriter]::new($stream, [Text.Encoding]::UTF8)
    try {
        # Never descend into user-writable subfolders as administrator.
        if (!$SkipSystemCache) { Clear-CacheFiles "$win\Temp" '\.(tmp|temp|cache)$' 'Windows Temp (7+ days)' 7 }
        if (!$KeepPrefetch) {
            Clear-CacheFiles "$win\Prefetch" '^.+-[0-9a-f]{8}\.pf$' 'Prefetch traces'
        }
        try {
            $module = "$win\System32\WindowsPowerShell\v1.0\Modules\DeliveryOptimization\DeliveryOptimization.psd1"
            if ($SkipSystemCache) { Report 'Keeping Windows download cache.' }
            elseif ([IO.File]::Exists($module)) {
                Import-Module -Name $module -ErrorAction Stop
                DeliveryOptimization\Delete-DeliveryOptimizationCache -Force -ErrorAction Stop
                Report 'Cleared unpinned Delivery Optimization cache.'
            } else { Report 'Delivery Optimization module unavailable. Skipping.' }
        } catch { $script:failed = $true; Report "Delivery Optimization - $($_.Exception.Message)" }
        if (!$SkipRepair) {
            Run-Repair 'DISM.exe' '/Online /Cleanup-Image /RestoreHealth /NoRestart'
            Run-Repair 'sfc.exe' '/scannow'
        }
        if (!$SkipRepair) { Report 'Review the repair summaries above.' }
    } finally { $writer.Dispose() }
    if ($script:failed) { exit 2 }
    exit 0
}

function Get-SystemCommand {
    $code = "function Test-PlainDirectory { ${function:Test-PlainDirectory} }" + [Environment]::NewLine +
            "function Clear-CacheFiles { ${function:Clear-CacheFiles} }" + [Environment]::NewLine +
            '$runId = ' + "'$runId'" + [Environment]::NewLine +
            '$SkipSystemCache = ' + [int][bool]$SkipSystemCache + [Environment]::NewLine +
            '$SkipRepair = ' + [int][bool]$SkipRepair + [Environment]::NewLine +
            '$KeepPrefetch = ' + [int][bool]$KeepPrefetch + [Environment]::NewLine + $systemStage.ToString()
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($code))
    if ($encoded.Length -gt 30000) { throw 'System command exceeds Windows command length.' }
    return $encoded
}
function Invoke-SystemStage {
    $encoded = Get-SystemCommand
    if ($Preview) {
        Report 'Would clean stale Windows Temp files and unpinned Delivery Optimization cache.'
        if (!$KeepPrefetch) { Report 'Would clear Windows Prefetch .pf traces.' }
        if (!$SkipRepair) { Report 'Would run DISM followed by SFC.' }
        return
    }
    $systemLog = "$win\Logs\Ripple Windows-$runId.log"
    $script:detail = 'Approve the Windows administrator prompt to start system cleanup.'
    Report $script:detail
    Report "System log - $systemLog"
    Show-Panel -Force
    $exe = "$win\System32\WindowsPowerShell\v1.0\powershell.exe"
    try {
        $child = Start-Process -FilePath $exe -WorkingDirectory "$win\System32" -Verb RunAs -WindowStyle Hidden -PassThru -ArgumentList "-NoLogo -NoProfile -NonInteractive -EncodedCommand $encoded"
    } catch {
        Warn "System cleanup did not start. Earlier account changes still apply. $($_.Exception.Message)"
        return
    }
    $seen = 0
    $script:detail = 'Clearing Windows caches.'
    do {
        $done = $child.WaitForExit(850)
        if ([IO.File]::Exists($systemLog)) {
            # Allow the elevated writer to keep the file open between progress updates.
            $stream = [IO.File]::Open($systemLog,'Open','Read','ReadWrite')
            $reader = [IO.StreamReader]::new($stream,[Text.Encoding]::UTF8)
            try { $lines = $reader.ReadToEnd() -split '\r?\n' }
            finally { $reader.Dispose() }
            while ($seen -lt ($lines.Length - 1)) {
                $line = $lines[$seen++]
                if ($line -like 'Starting DISM.exe*') { $script:detail = 'DISM   Repairing the Windows files used for recovery.'; $script:percent = $null }
                if ($line -like 'Starting sfc.exe*') { $script:detail = 'SFC    Checking and repairing protected Windows files.'; $script:percent = $null }
                if ($line -match '\b(\d{1,3})(?:[.,]\d+)?\s*%' -and [int]$Matches[1] -le 100) {
                    $script:percent = [int]$Matches[1]
                }
                Report $line
            }
        }
        Show-Panel -Force
    } until ($done)
    $exitCode = $child.ExitCode
    $child.Dispose()
    if ($exitCode -ne 0 -or !$seen) { Warn "System stage needs attention (exit $exitCode). See the system log." }
}

function Finish-Panel {
    $script:step = 6
    $script:title = if ($Preview) { 'Preview complete' } elseif ($script:issues) { 'Finished with warnings' } else { 'Finished' }
    $script:screen = @('')
    if ($Preview) {
        $script:screen += "$script:changes preference changes planned"
        if (!$Undo) {
            $script:screen += Fit-Line "Remove ($($script:planned.Count))   $($script:planned -join ', ')" $script:width
            $script:screen += Fit-Line "Ask    ($($script:asked.Count))   $($script:asked -join ', ')" $script:width
        }
        $script:screen += 'No changes made. Preview choices are not saved.'
    } else {
        $script:screen += "$script:changes preferences changed    $script:removed apps removed"
        $script:screen += 'Restart when convenient. Ripple Windows will not restart Windows.'
        $script:screen += 'Full log saved in %LOCALAPPDATA%\Ripple Windows'
    }
    if (!$Undo) {
        $label = if ($Preview) { 'eligible' } else { 'cleared' }
        $script:screen += ("User cache and temp files   {0} {1}   {2:N1} MiB" -f $script:cacheFiles,$label,($script:cacheBytes/1MB))
    }
    if ($script:issues) { $script:screen += "$yellow$script:issues warnings. Check the output below.$reset" }
    $total = $script:history.Count
    $last = $total
    do {
        $first = [Math]::Max(0,$last - $script:height)
        $script:recent.Clear()
        for ($j=$first; $j -lt $last; $j++) { $script:recent.Enqueue($script:history[$j]) }
        $key = Read-Choice "P earlier   N later   Enter finish    [$($first+1)-$last of $total]  "
        if ($key -eq 'p') { $last = [Math]::Max([Math]::Min($total,$script:height),$first) }
        elseif ($key -eq 'n') { $last = [Math]::Min($total,$last+$script:height) }
    } while ($key -in @('p','n'))
    Write-Host "$esc[2K$([char]13)  $accent" -NoNewline
    Write-Host "RIPPLE WINDOWS   $script:title$reset"
    if ($script:log) { Write-Host "  Log   $script:log" }
}

# Main
try {
    if ($build -lt 10240 -or ([Environment]::Is64BitOperatingSystem -and ![Environment]::Is64BitProcess) -or $PSVersionTable.PSVersion -lt [version]'5.1') {
        throw 'Requires Windows 10 or 11 with native Windows PowerShell 5.1.'
    }
    if (!(Test-PlainDirectory $local) -or $local -ne ([Environment]::GetFolderPath('UserProfile') + '\AppData\Local')) {
        throw 'Local AppData is redirected or unavailable. Stopping for safety.'
    }
    if ($Dashboard) {
        if ([Console]::IsOutputRedirected) { [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false) }
        Write-Host "$esc[2J$esc[H" -NoNewline
    }
    if ($Preview) { Report "PREVIEW   Windows build $build   /   No changes will be made" $yellow }
    if (!$Undo) {
        Section '01 / 05' 'Appearance                  What happens if you choose OFF'
        Report 'KEEP leaves the current setting alone. Apps are reviewed separately.'
        if (!(Select-Appearance)) { Write-Host 'Cancelled. No changes made.'; exit 0 }
    }
    if (!$Preview) {
        $folder = "$local\Ripple Windows"
        [void][IO.Directory]::CreateDirectory($folder)
        if (!(Test-PlainDirectory $folder)) { throw 'Unexpected log directory.' }
        $script:log = "$folder\run-$runId.log"
        [IO.File]::Open($script:log,'CreateNew','Write','Read').Dispose()
        Report "Windows build $build   /   Current account" $dim
    }
    if ($Undo) { Section '01 / 01' 'Restore preferences' }
    else { Section '02 / 05' 'Windows preferences' }
    Update-Preferences
    if ($Undo) {
        if ($Preview) { Report "Preferences to restore   $script:changes" }
        else { Report "Preferences restored   $script:changes" }
        Report 'Apps and caches are unchanged.' $dim
    } else {
        $verb = if ($Preview) { 'planned' } else { 'applied' }
        Report "$script:changes changes $verb"
        Report 'Game recording, background apps and your appearance choices.' $dim
        Section '03 / 05' 'Optional apps'
        if (!$KeepApps) {
            try { Invoke-AppCleanup } catch { Warn "App cleanup - $($_.Exception.Message)" }
        } else { Report 'All apps kept by request.' }
        Section '04 / 05' 'Temporary files and caches'
        if ($Preview) { Report 'Estimated sizes before checking file locks' $dim }
        try { Clear-UserCaches } catch { Warn "User caches - $($_.Exception.Message)" }
        $SkipRepair = $true
        Section '05 / 05' 'System cleanup'
        if (!$KeepPrefetch) { Report 'Clearing Prefetch can slow the next few launches.' $yellow }
        Invoke-SystemStage
    }
    if ($Dashboard) { Finish-Panel }
    elseif ($Preview) { Report 'Preview complete. No changes made.' $accent }
    else {
        Report "$script:changes preferences changed   /   $script:removed apps removed   /   $script:issues warnings" $accent
        Report "Log   $script:log" $dim
        Report 'Restart when convenient. Ripple Windows will not restart Windows.'
    }
    if ($script:issues) {
        if (!$Dashboard) { Report 'Review the warnings above.' $yellow }
        exit 2
    }
    exit 0
} catch {
    Write-Host "Stopped - $($_.Exception.Message)"
    exit 1
}
POWERSHELL
