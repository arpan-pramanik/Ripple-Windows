# Exercise the desktop bridge with fake packages. No system or user changes.
$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\build\Engine.ps1'))
$entry=$source.IndexOf('$plan = [Text.Encoding]::UTF8')
if ($entry -lt 0) { throw 'Missing plan parser' }
$end=$source.LastIndexOf('try {',$entry)
. ([scriptblock]::Create($source.Substring(0,$end)))
& {
    $Undo=$false
    $plan=@{choices=@('extensions','custom')}
    $build=22000
    $writes=New-Object System.Collections.ArrayList
    function Set-Preference($key,$name,$value){[void]$writes.Add("$key|$name|$value")}
    Update-Choices
    if($writes.Count -ne 1 -or $writes[0] -ne 'Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced|HideFileExt|0'){throw 'Unexpected preference'}
    $Undo=$true
    $writes.Clear()
    Update-Choices
    if($writes.Count -lt 38){throw 'Settings missing from restore'}
}
'PASS Only reviewed preferences run and all are restorable'
Assert-RunPlan ([pscustomobject]@{mode='repair';repair=$true;account='Offline mode'})
foreach ($mixed in @(@{mode='apply';repair=$true},@{mode='repair';repair=$true;user=$true},@{mode='repair';repair=$true;apps=@('x')},@{mode='repair';repair=$false})) {
    $rejected=$false
    try { Assert-RunPlan ([pscustomobject]$mixed) } catch { $rejected=$true }
    if (!$rejected) {throw 'Mixed repair was accepted'}
}
& {
    function New-TestKey {
        $obj=[pscustomobject]@{values=@{}}
        $obj | Add-Member ScriptMethod GetValueNames {return @($this.values.Keys)}
        $obj | Add-Member ScriptMethod GetValueKind {return 'DWord'}
        $obj | Add-Member ScriptMethod GetValue {param($name) $this.values[$name]}
        $obj | Add-Member ScriptMethod SetValue {param($name,$value) $this.values[$name]=$value}
        $obj | Add-Member ScriptMethod DeleteValue {param($name) $this.values.Remove($name)}
        $obj | Add-Member ScriptMethod Flush {}
        $obj | Add-Member ScriptMethod Dispose {}
        return $obj
    }
    $hive=[pscustomobject]@{keys=@{prefs=(New-TestKey);backup=(New-TestKey)}}
    $hive | Add-Member ScriptMethod OpenSubKey {param($path) $this.keys[$path]}
    $backupPath='backup'
    $Undo=$Preview=$false
    $script:journal=[Collections.Generic.Stack[object]]::new()
    $prefs=$hive.keys.prefs.values
    $back=$hive.keys.backup.values
    $prefs['present']=7
    $back['prefs|present']='2'
    Set-Preference prefs present 0
    Set-Preference prefs added 1
    if ($prefs.present -ne 0 -or $prefs.added -ne 1 -or $script:journal.Count -ne 2){throw 'Missing undo information'}
    Undo-RunPreferences
    if ($prefs.present -ne 7 -or $prefs.ContainsKey('added') -or $back.Count -ne 1 -or $back['prefs|present'] -ne '2'){throw 'Wrong cancellation restore'}
    $script:journal.Clear()
    $Undo=$true
    Set-Preference prefs present 7
    if ($prefs.present -ne 2 -or $back.Count -ne 0){throw 'Restore fixture failed'}
    Undo-RunPreferences
    if ($prefs.present -ne 7 -or $back['prefs|present'] -ne '2'){throw 'Cancelled restore lost its backup'}
    $Undo=$false
    $script:journal.Clear()
    Set-Preference prefs present 8
    $prefs['present']=99
    Undo-RunPreferences
    if ($prefs.present -ne 99){throw 'Reverted a later edit'}
    $script:issues=$script:changes=0
    $script:journal.Clear()
}
'PASS Cancellation reverses only this run and preserves later changes'
& {
    $script:stopSignal=[Threading.ManualResetEvent]::new($false)
    $script:tools=@()
    function Run-AdminRepair($tool,$arguments,$emit){$script:tools+=$tool;[void]$script:stopSignal.Set();return $true}
    $SkipSystemCache=$KeepPrefetch=$true
    $SkipRepair=$false
    try {
        Invoke-SystemStageDirect
        if(($script:tools -join ',') -ne 'DISM.exe'){throw 'SFC ran after cancellation'}
    } finally {$script:stopSignal.Dispose();$script:stopSignal=$null}
}
'PASS Cancel between repair tools'
'PASS Mixed repair requests rejected'
& {
    function Test-IsAdmin {return $true}
    function Run-AdminRepair($tool,$arguments,$emit){$script:tools+=$tool;return $true}
    function Clear-CacheFiles {throw 'Unexpected cleanup'}
    $script:tools=@()
    Invoke-RepairOnly
    if (($script:tools -join ',') -ne 'DISM.exe,sfc.exe' -or $script:issues){throw 'Repair must run alone in order'}
}
'PASS Standalone repair runs DISM then SFC without cleanup'
function Get-AppxPackage { param($PackageTypeFilter)
    foreach($id in 'used','kept','unused','open','changed','excluded'){
        [pscustomobject]@{Name='Microsoft.BingWeather';PackageFullName=$id}
    }
}
function Get-RunningPaths {}
function Get-AppAction($pkg) {
    switch($pkg.PackageFullName){
        'unused' {return 'Remove'}
        'excluded' {return 'Remove'}
        'open' {return 'Running'}
        'kept' {return 'Keep'}
        default {return 'Ask'}
    }
}
$removed=[Collections.Generic.List[string]]::new()
function Remove-AppxPackage { param($Package,$Confirm,$ErrorAction) $removed.Add($Package) }
$plan=@{apps=@('used','kept','unused','open','changed');consented=@('used','open','kept')}
$Preview=$false
Process-Apps
if (($removed -join ',') -ne 'used,unused' -or $script:issues -ne 3) {throw 'Removal consent guard failed'}
'PASS Package names, consent and changed app state'
foreach ($option in 0..7) {
    $SkipSystemCache=[bool]($option -band 1)
    $SkipRepair=[bool]($option -band 2)
    $KeepPrefetch=[bool]($option -band 4)
    $text=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String((Get-SystemCommand)))
    $null=[scriptblock]::Create($text)
    foreach ($flag in 'SkipSystemCache','SkipRepair','KeepPrefetch'){
        if (!$text.Contains('$'+$flag+' = '+[int](Get-Variable $flag -ValueOnly))) {throw "Missing $flag"}
    }
}
'PASS Eight independent system option combinations'

& {
    function Test-IsAdmin { return $false }
    function Checkpoint-Computer { throw 'Unexpected direct checkpoint' }
    function Invoke-RippleMaintenance($task) { $script:requested=$task }
    if (!(Confirm-Protection) -or $script:requested -ne 1) {throw 'Wrong checkpoint request'}
    $Preview=$false
    foreach($test in @(@(2,$false,$true),@(3,$true,$false),@(4,$false,$false),@(5,$true,$true))){
        $SkipSystemCache=$test[1]
        $KeepPrefetch=$test[2]
        $SkipRepair=$test[0] -ne 5
        Invoke-SystemStage
        if ($script:requested -ne $test[0]) {throw 'Wrong system request'}
    }
    function Invoke-RippleMaintenance {throw 'Mock refusal'}
    if (Confirm-Protection) {throw 'Unverified checkpoint accepted'}
    if (!(Confirm-Protection -AllowContinue)) {throw 'Expected continue-on-skip'}
}
'PASS Checkpoint success, failed verification, cancelled approval, and apply continue-on-skip'

& {
    function Test-IsAdmin { return $true }
    function Checkpoint-Computer { param($Description,$RestorePointType,$WarningAction,$ErrorAction)
        $script:fakePoint=$Description
    }
    function Get-ComputerRestorePoint { param($ErrorAction)
        [pscustomobject]@{Description=$script:fakePoint}
    }
    if (!(Confirm-Protection) -or $script:fakePoint -ne "Ripple Windows - before changes $runId") {throw 'Admin point not verified'}
    function Get-ComputerRestorePoint { param($ErrorAction) [pscustomobject]@{Description='Older point'} }
    if (Confirm-Protection) {throw 'Unrelated point was accepted'}
}
'PASS Elevated recovery checks with simulated restore points'

# Verify non-admin system stage degrades gracefully when Windows denies approval.
& {
    function Test-IsAdmin { return $false }
    function Invoke-RippleMaintenance { throw 'Mock elevation denied' }
    $script:issues = 0
    $Preview = $false
    $SkipSystemCache = $false
    $SkipRepair = $false
    $KeepPrefetch = $false
    Invoke-SystemStage
    if ($script:issues -ne 1) { throw 'Expected warning when elevation is denied' }
}
'PASS System stage logs warning and continues when admin approval is denied'

# Verify timestamped run log format and fallback behavior.
$testLogPath = Initialize-RunLog 'scan' ([pscustomobject]@{ account = 'Offline mode' })
try {
    if (!$testLogPath -or ![IO.File]::Exists($testLogPath)) { throw 'Run log was not created' }
    Report 'Test info line'
    Warn 'Test warning line'
    Close-RunLog 'Scan complete' 0
    $logText = [IO.File]::ReadAllText($testLogPath)
    if ($logText -notmatch '\[\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3}\] \[INFO\] Test info line' -or
        $logText -notmatch '\[WARN\] Warning - Test warning line' -or
        !$logText.Contains('Account      : Offline mode') -or
        !$logText.Contains('Outcome      : Scan complete')) { throw 'Run log formatting failed' }
} finally {
    if ($testLogPath -and [IO.File]::Exists($testLogPath)) { [IO.File]::Delete($testLogPath) }
}
'PASS Timestamped run log creation, header, events and footer'
