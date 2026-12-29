# Exercise the desktop bridge with fake packages. No system or user changes.
$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\build\Engine.ps1'))
$entry=$source.IndexOf('$plan = [Text.Encoding]::UTF8')
if ($entry -lt 0) { throw 'Missing plan parser' }
$end=$source.LastIndexOf('try {',$entry)
. ([scriptblock]::Create($source.Substring(0,$end)))
Assert-RunPlan ([pscustomobject]@{mode='repair';repair=$true;account='Offline mode'})
foreach ($mixed in @(@{mode='apply';repair=$true},@{mode='repair';repair=$true;user=$true},@{mode='repair';repair=$true;apps=@('x')},@{mode='repair';repair=$false})) {
    $rejected=$false
    try { Assert-RunPlan ([pscustomobject]$mixed) } catch { $rejected=$true }
    if (!$rejected) {throw 'Mixed repair was accepted'}
}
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

# Only a mock can receive the elevated request. Inspect the exact payload.
& {
    # CI runs elevated. Always isolate the Windows recovery commands.
    function Test-IsAdmin { return $false }
    function Checkpoint-Computer { throw 'Unexpected real checkpoint path' }
    $mock = [pscustomobject]@{ExitCode=0;Payload=''}
    $mock | Add-Member ScriptMethod WaitForExit {}
    $mock | Add-Member ScriptMethod Dispose {}
    function Start-Process {
        param($FilePath,$WorkingDirectory,$Verb,$WindowStyle,[switch]$PassThru,$ArgumentList)
        if ($Verb -ne 'RunAs') { throw 'Missing elevation request' }
        $mock.Payload=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String(($ArgumentList -split ' ')[-1]))
        return $mock
    }
    if (!(Confirm-Protection)) { throw 'Verified restore point not accepted' }
    $null=[scriptblock]::Create($mock.Payload)
    if (!$mock.Payload.Contains("Ripple Windows - before changes $runId") -or !$mock.Payload.Contains('Get-ComputerRestorePoint') -or
        !$mock.Payload.Contains('Checkpoint-Computer')) { throw 'Missing checkpoint verification' }
    $mock.ExitCode=2
    if (Confirm-Protection) { throw 'Unverified checkpoint accepted' }
    function Start-Process { throw 'Mock UAC cancellation' }
    if (Confirm-Protection) { throw 'Cancelled checkpoint accepted' }
    if (!(Confirm-Protection -AllowContinue)) { throw 'Apply mode must continue when restore point approval is cancelled' }
    $mock.ExitCode=2
    if (!(Confirm-Protection -AllowContinue)) { throw 'Apply mode must continue when restore point cannot be verified' }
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
    function Start-Process { throw 'Mock elevation denied' }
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
