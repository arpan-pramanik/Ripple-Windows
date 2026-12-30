# The build embeds the shared functions from ripple.sh above this entry point.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$win = [Environment]::GetFolderPath('Windows')
$local = [Environment]::GetFolderPath('LocalApplicationData')
$build = [Environment]::OSVersion.Version.Build
$runId = [guid]::NewGuid().ToString('N')
# Extra apps are opt-in, even when Windows reports no usage.
$optionalApps = @{
    'Microsoft.WindowsCalculator'='Calculator'
    'Microsoft.WindowsAlarms'='Clock'
    'Microsoft.Windows.Photos'='Microsoft Photos'
    'Microsoft.Paint'='Paint'
    'Microsoft.WindowsNotepad'='Notepad'
    'Microsoft.ScreenSketch'='Snipping Tool'
    'Microsoft.WindowsCamera'='Windows Camera'
    'Microsoft.YourPhone'='Phone Link'
    'Microsoft.Todos'='Microsoft To Do'
    'Microsoft.MicrosoftStickyNotes'='Microsoft Sticky Notes'
    'Microsoft.WindowsSoundRecorder'='Windows Sound Recorder'
    'Microsoft.MicrosoftSolitaireCollection'='Microsoft Solitaire Collection'
    'Microsoft.ZuneMusic'='Media Player'
    'Microsoft.ZuneVideo'='Movies & TV'
    'Microsoft.GetHelp'='Get Help'
    'Microsoft.Microsoft3DViewer'='3D Viewer'
}
$appNames += $optionalApps
$script:off = @{}
$script:changes = $script:issues = $script:cacheFiles = $script:cacheBytes = 0L
$script:log = $null
$script:logDir = $null
$script:logFallbackNote = $null
$script:startedAt = [DateTimeOffset]::Now
$script:removedApps = [Collections.Generic.List[string]]::new()
function Format-LogLine($level, $message) {
    $ts = [DateTimeOffset]::Now.ToString('yyyy-MM-dd HH:mm:ss.fff', [Globalization.CultureInfo]::InvariantCulture)
    return "[$ts] [$level] $message"
}
function Write-LogFile($line) {
    if ($script:log) {
        try { [IO.File]::AppendAllText($script:log, $line + [Environment]::NewLine, [Text.Encoding]::UTF8) } catch {}
    }
}
function Resolve-LogDirectory {
    $candidates = @(
        @{ Path = (Join-Path ([IO.Path]::GetPathRoot($win)) 'Ripple Windows\Logs'); IsFallback = $false },
        @{ Path = "$local\Ripple Windows\Logs"; IsFallback = $true }
    )
    foreach ($candidate in $candidates) {
        $dir = $candidate.Path
        try {
            [void][IO.Directory]::CreateDirectory($dir)
            if (!(Test-PlainDirectory $dir)) { continue }
            $probe = "$dir\.ripple-windows-write-test-$runId"
            [IO.File]::Open($probe,'CreateNew','Write','None').Dispose()
            [IO.File]::Delete($probe)
            $script:logDir = $dir
            if ($candidate.IsFallback) {
                $script:logFallbackNote = 'The primary log folder could not be written; using fallback log folder.'
            }
            return $dir
        } catch {}
    }
    return $null
}
function Initialize-RunLog($mode, $plan) {
    $dir = Resolve-LogDirectory
    if (!$dir) { return $null }
    $stamp = $script:startedAt.ToString('yyyy-MM-dd_HH-mm-ss', [Globalization.CultureInfo]::InvariantCulture)
    $shortId = $runId.Substring(0,8)
    $path = "$dir\ripple-windows-$stamp-$mode-$shortId.log"
    try {
        [IO.File]::Open($path,'CreateNew','Write','Read').Dispose()
        $script:log = $path
        $accountLabel = if ($plan.account -eq "Google") { "Google" } else { "Offline mode" }
        $header = @(
            '============================================================',
            'Ripple Windows (Beta) v0.1.0 - Run Log',
            "Started      : $($script:startedAt.ToString('yyyy-MM-dd HH:mm:ss zzz', [Globalization.CultureInfo]::InvariantCulture))",
            "Run ID       : $runId",
            "Mode         : $mode",
            "Account      : $accountLabel",
            "Windows Build: $build",
            "Log File     : $path"
        )
        if ($mode -eq 'apply') {
            $visualList = if ($plan.visuals -and $plan.visuals.Count) { ($plan.visuals -join ',') } else { 'none' }
            $header += "Options      : protect=$($plan.protect), user=$($plan.user), system=$($plan.system), prefetch=$($plan.prefetch), tune=$($plan.tune), repair=$($plan.repair), visuals=[$visualList], apps=$($plan.apps.Count)"
        }
        $header += '============================================================'
        foreach ($h in $header) { Write-LogFile $h }
        if ($script:logFallbackNote) { Write-LogFile (Format-LogLine 'WARN' $script:logFallbackNote) }
        return $path
    } catch {
        $script:log = $null
        return $null
    }
}
function Close-RunLog($outcome, $exitCode) {
    if (!$script:log) { return }
    $finished = [DateTimeOffset]::Now
    $duration = [Math]::Round(($finished - $script:startedAt).TotalSeconds, 2)
    $removedSummary = if ($script:removedApps.Count) { $script:removedApps -join ', ' } else { 'none' }
    $footer = @(
        '------------------------------------------------------------',
        "Finished     : $($finished.ToString('yyyy-MM-dd HH:mm:ss zzz', [Globalization.CultureInfo]::InvariantCulture))",
        "Duration     : ${duration}s",
        "Outcome      : $outcome",
        "Exit Code    : $exitCode",
        "Warnings     : $script:issues",
        "Preferences  : $script:changes",
        "Cache Found  : $script:cacheFiles files, $script:cacheBytes bytes",
        "Removed Apps : $removedSummary",
        '============================================================'
    )
    foreach ($f in $footer) { Write-LogFile $f }
}
function Report($message, $style='', [switch]$LogOnly) {
    $level = if ($message.StartsWith('Warning -')) { 'WARN' } else { 'INFO' }
    $line = Format-LogLine $level $message
    Write-LogFile $line
    if (!$LogOnly) { [Console]::WriteLine('LOG|' + $line) }
}
function Warn($message) { $script:issues++; Report "Warning - $message" }
function Show-Panel([switch]$Force) {}
function Get-RunningPaths { Get-Process | ForEach-Object { if ($_.Path) { $_.Path } } }
function Stage($text) {
    [Console]::WriteLine('STAGE|' + $text)
    Write-LogFile (Format-LogLine 'STAGE' $text)
    [Console]::WriteLine('LOG|' + (Format-LogLine 'STAGE' $text))
}
function Test-IsAdmin {
    try {
        $id = [Security.Principal.WindowsIdentity]::GetCurrent()
        return ([Security.Principal.WindowsPrincipal]::new($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    } catch { throw 'Could not verify Windows access.' }
}
function Invoke-RippleMaintenance([int]$task) {
    if ($task -lt 1 -or $task -gt 5) { throw 'Unknown Windows task.' }
    [Console]::WriteLine("ADMIN|$task")
    while ($null -ne ($reply = [Console]::ReadLine())) {
        if ($reply -eq 'EXIT|0') { return }
        if (!$reply.StartsWith('LINE|')) { break }
        $message=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($reply.Substring(5)))
        if ($message.StartsWith('STAGE|')) { Stage $message.Substring(6) }
        elseif ($message.StartsWith('LOG|')) {
            Write-LogFile $message.Substring(4)
            [Console]::WriteLine($message)
        } else { Report $message }
    }
    throw 'Windows maintenance did not finish. Check administrator access and the activity log.'
}
function New-VerifiedPoint {
    # Only a fixed command and locally generated ID cross the privilege boundary.
    $description = "Ripple Windows - before changes $runId"
    if (Test-IsAdmin) {
        Checkpoint-Computer -Description $description -RestorePointType MODIFY_SETTINGS -WarningAction SilentlyContinue -ErrorAction Stop
        $match = Get-ComputerRestorePoint -ErrorAction SilentlyContinue | Where-Object { $_.Description -eq $description }
        if (!$match) { throw 'Windows did not confirm a new restore point (System Protection may be off or a point was already created in the last 24 hours).' }
        Report "Windows verified the restore point $description"
        return
    }
    Invoke-RippleMaintenance 1
}
function Confirm-Protection([switch]$AllowContinue) {
    Stage 'Creating a Windows restore point'
    try { New-VerifiedPoint; return $true }
    catch {
        $reason = $_.Exception.Message
        if ($AllowContinue) {
            Warn "Restore point skipped - $reason Continuing with your selected changes."
            return $true
        }
        Warn $reason
        [Console]::WriteLine("BLOCKED|No new restore point was created ($reason). Check System Protection or request administrator access in Ripple.")
        return $false
    }
}
function Run-AdminRepair($tool, $arguments, [Action[string]]$emit) {
    & $emit "Starting $tool $arguments"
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
            if ($line) { & $emit $line }
        }
        $proc.WaitForExit()
        if ($errors.Result.Trim()) { & $emit $errors.Result.Trim() }
        & $emit "$tool exit code $($proc.ExitCode)"
        if ($proc.ExitCode -eq 3010) { & $emit 'Windows requires a restart.' }
        if ($proc.ExitCode -ne 0) { return $false }
        return $true
    } catch {
        & $emit "Warning - $tool did not finish: $($_.Exception.Message)"
        return $false
    } finally { $proc.Dispose() }
}
function Test-Stop {
    return $script:stopSignal -and $script:stopSignal.WaitOne(0)
}
function Check-Stop {
    if(Test-Stop){ throw [OperationCanceledException]::new('Cancelled by user') }
}
# Keep only writes from this run. Never overwrite a later edit.
function Undo-RunPreferences {
    foreach($entry in $script:journal){
        $key=$backup=$null
        try {
            $key=$entry.hive.OpenSubKey($entry.path,$true)
            $backup=$entry.hive.OpenSubKey($entry.store,$true)
            if(!$key -or !$backup){throw 'Setting location is unavailable'}
            $current=$key.GetValue($entry.name,$null,'DoNotExpandEnvironmentNames')
            $saved=$backup.GetValue($entry.id,$null,'DoNotExpandEnvironmentNames')
            if(![object]::Equals($current,$entry.after) -or ![object]::Equals($saved,$entry.savedAfter)){
                Warn "Kept a later edit to $($entry.name)"
                continue
            }
            if($null -eq $entry.before){$key.DeleteValue($entry.name,$false)}
            else{$key.SetValue($entry.name,[int]$entry.before,'DWord')}
            if($null -eq $entry.savedBefore){$backup.DeleteValue($entry.id,$false)}
            else{$backup.SetValue($entry.id,$entry.savedBefore,'String')}
            Report "Reverted $($entry.name)"
        } catch {Warn "Could not revert $($entry.name) - $($_.Exception.Message)"}
        finally { if($key){$key.Dispose()}; if($backup){$backup.Dispose()} }
    }
}
function Invoke-SystemStageDirect {
    if(Test-Stop){return}
    Stage 'Running Windows maintenance as administrator'
    if (!$SkipSystemCache) {
        try { Clear-CacheFiles "$win\Temp" '\.(tmp|temp|cache)$' 'Windows Temp (7+ days)' 7 }
        catch { Warn "Windows Temp - $($_.Exception.Message)" }
    }
    if(Test-Stop){return}
    if (!$KeepPrefetch) {
        try { Clear-CacheFiles "$win\Prefetch" '^.+-[0-9a-f]{8}\.pf$' 'Prefetch traces' }
        catch { Warn "Prefetch traces - $($_.Exception.Message)" }
    }
    if(Test-Stop){return}
    try {
        $module = "$win\System32\WindowsPowerShell\v1.0\Modules\DeliveryOptimization\DeliveryOptimization.psd1"
        if ($SkipSystemCache) { Report 'Keeping Windows download cache.' }
        elseif ([IO.File]::Exists($module)) {
            Import-Module -Name $module -ErrorAction Stop
            DeliveryOptimization\Delete-DeliveryOptimizationCache -Force -ErrorAction Stop
            Report 'Cleared unpinned Delivery Optimization cache.'
        } else { Report 'Delivery Optimization module unavailable. Skipping.' }
    } catch { Warn "Delivery Optimization - $($_.Exception.Message)" }
    if (!$SkipRepair) {
        $emit = { param($m) Report $m }
        Stage 'Repairing the Windows image'
        if (!(Run-AdminRepair 'DISM.exe' '/Online /Cleanup-Image /RestoreHealth /NoRestart' $emit)) {
            $script:issues++
        }
        if(Test-Stop){return}
        Stage 'Checking protected system files'
        if (!(Run-AdminRepair 'sfc.exe' '/scannow' $emit)) {
            $script:issues++
        }
    }
    if (!$SkipRepair) { Report 'Check the repair summaries above.' }
}
function Invoke-SystemStage {
    if ($Preview) {
        Report 'Would clean stale Windows Temp files and unpinned Delivery Optimization cache.'
        if (!$KeepPrefetch) { Report 'Would clear Windows Prefetch .pf traces.' }
        if (!$SkipRepair) { Report 'Would run DISM followed by SFC.' }
        return
    }
    if (Test-IsAdmin) {
        Invoke-SystemStageDirect
        return
    }
    $task = if (!$SkipRepair) {5} elseif (!$SkipSystemCache -and !$KeepPrefetch) {4} elseif (!$KeepPrefetch) {3} elseif (!$SkipSystemCache) {2} else {return}
    try { Invoke-RippleMaintenance $task } catch { Warn $_.Exception.Message }
}
function Process-Apps {
    $packages = @(Get-AppxPackage -PackageTypeFilter Main | Where-Object { $appNames.ContainsKey($_.Name) } |
        Sort-Object { $appNames[$_.Name] })
    $runningPaths = @(Get-RunningPaths)
    $seen = @()
    foreach ($pkg in $packages) {
        if(Test-Stop){return}
        $name = $appNames[$pkg.Name]
        $id = $pkg.PackageFullName
        if (!$Preview -and $id -notin $plan.apps) { continue }
        $seen += $id
        try {
            if (!$Preview) { $runningPaths = @(Get-RunningPaths) }
            $action = Get-AppAction $pkg
            if ($Preview) {
                if ($action -eq 'Remove' -and $optionalApps.ContainsKey($pkg.Name)) { $action='Optional' }
                [Console]::WriteLine("APP|$id|$name|$action")
            } elseif (Test-Stop) {return}
            elseif ($action -eq 'Remove' -or ($action -eq 'Ask' -and $id -in $plan.consented)) {
                Remove-AppxPackage -Package $id -Confirm:$false -ErrorAction Stop
                $script:removedApps.Add($name)
                Report "Removed $name"
            } else { Warn "Kept $name. It is open, protected or needs a fresh review." }
        } catch { Warn "Kept $name. $($_.Exception.Message)" }
    }
    if (!$Preview) {
        foreach ($id in $plan.apps) { if ($id -notin $seen) { Warn 'An app changed since the scan. Run another scan to review it.' } }
    }
}
function Assert-RunPlan($plan) {
    if ($plan.mode -notin @('scan','apply','restore','checkpoint','repair')) { throw 'Invalid operation.' }
    if ($plan.mode -eq 'repair') {
        if ($plan.repair -isnot [bool] -or !$plan.repair -or
            @($plan.PSObject.Properties.Name | Where-Object {$_ -notin 'mode','repair','account'}).Count) {
            throw 'Repair Windows must run alone.'
        }
    } elseif ($plan.repair) { throw 'Choose the separate Windows repair screen.' }
}
function Invoke-RepairOnly {
    $SkipTune=$true
    $SkipSystemCache=$true
    $KeepPrefetch=$true
    $SkipRepair=$false
    Stage 'Preparing Windows repair'
    Invoke-SystemStage
}
$script:journal=[Collections.Generic.Stack[object]]::new()
$script:outcome = 'Incomplete'
$script:exitCode = 1
try {
    $plan = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($request)) | ConvertFrom-Json
    Assert-RunPlan $plan
    if ((Test-IsAdmin) -and !($isolatedTestScan -and $plan.mode -eq 'scan')) {throw 'Account tasks require a standard Windows process.'}
    $Preview = $plan.mode -eq 'scan'
    $Undo = $plan.mode -eq 'restore'
    if ($build -lt 10240 -or ([Environment]::Is64BitOperatingSystem -and ![Environment]::Is64BitProcess) -or
        !(Test-PlainDirectory $local) -or $local -ne ([Environment]::GetFolderPath('UserProfile') + '\AppData\Local')) {
        throw 'Ripple Windows needs Windows 10 or 11 with native PowerShell and a local, non-redirected AppData folder.'
    }
    $logFile = Initialize-RunLog $plan.mode $plan
    if ($logFile) {
        [Console]::WriteLine("FILE|$logFile")
        Write-LogFile (Format-LogLine 'INFO' "Log started at $logFile")
    } elseif (!$Preview) {
        throw 'Could not create a writable Ripple Windows log directory.'
    }
    Check-Stop
    if ($plan.mode -eq 'checkpoint') {
        if (!(Confirm-Protection)) {
            $script:outcome = 'Blocked - restore point unavailable'
            $script:exitCode = 2
            exit 2
        }
    } elseif ($plan.mode -eq 'apply' -and $plan.protect -ne $false) {
        [void](Confirm-Protection -AllowContinue)
    }
    Check-Stop
    if ($plan.mode -eq 'checkpoint') {
        Stage 'Restore point verified'
        $script:outcome = 'Restore point verified'
    } elseif ($plan.mode -eq 'repair') {
        Invoke-RepairOnly
        $script:outcome = if ($script:issues) { 'Repair incomplete. No restart.' } else { 'Repair finished. Restart requested.' }
        Report $script:outcome
    } elseif ($Undo) {
        Stage 'Restoring saved preferences'
        Update-Preferences
        Update-Choices
        [Console]::WriteLine("SETTINGS|$script:changes|$build")
        Report "Preferences restored - $script:changes"
        $script:outcome = if ($script:issues) { 'Completed with warnings' } else { 'Preferences restored' }
    } else {
        $SkipTune = !$plan.tune
        $SkipSystemCache = !$plan.system
        $SkipRepair = $true
        $KeepPrefetch = !$plan.prefetch
        foreach ($n in $plan.visuals) { if ([int]$n -in 1..8) { $script:off[[int]$n] = $true } }
        if ($Preview) { Stage 'Checking Windows preferences' } else { Stage 'Applying your preferences' }
        Update-Preferences
        Update-Choices
        [Console]::WriteLine("SETTINGS|$script:changes|$build")
        Report "Preference changes - $script:changes"
        Check-Stop
        if ($Preview -or $plan.apps.Count) {
            Stage 'Checking optional apps'
            try { Process-Apps } catch { Warn "App inventory - $($_.Exception.Message)" }
        }
        Check-Stop
        if ($Preview -or $plan.user) {
            if ($Preview) { Stage 'Measuring temporary files' } else { Stage 'Clearing selected caches' }
            try { Clear-UserCaches } catch { Warn "User caches - $($_.Exception.Message)" }
            [Console]::WriteLine("CACHE|$script:cacheFiles|$script:cacheBytes")
        }
        Check-Stop
        if (!$Preview -and ($plan.system -or $plan.prefetch)) {
            Stage 'Starting Windows cleanup'
            Invoke-SystemStage
        }
        $script:outcome = if ($script:issues) { 'Completed with warnings' } elseif ($Preview) { 'Scan complete' } else { 'Finished' }
    }
    Check-Stop
    [Console]::WriteLine("DONE|$script:issues")
    if ($script:issues) { $script:exitCode = 2; exit 2 }
    $script:exitCode = 0
    exit 0
} catch [OperationCanceledException] {
    $script:outcome = 'Cancelled'
    $script:exitCode = 3
    Report 'Cancellation requested. Reverting preferences changed in this run.'
    Undo-RunPreferences
    Report 'Cancelled. Finished system operations, app removals and deleted files cannot be rolled back here.'
    [Console]::WriteLine("CANCELLED|$script:issues")
    exit 3
} catch {
    $errMsg = $_.Exception.Message
    $script:outcome = "Error - $errMsg"
    $script:exitCode = 1
    Write-LogFile (Format-LogLine 'ERROR' $errMsg)
    [Console]::WriteLine('ERROR|' + $errMsg)
    exit 1
} finally {
    Close-RunLog $script:outcome $script:exitCode
}
