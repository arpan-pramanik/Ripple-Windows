# Windows PowerShell 5.1. Never run the main entry point or elevate.
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\ripple.sh'))
$start = $source.IndexOf('param([switch]$Preview')
$end = $source.IndexOf('# Main')
if ($start -lt 0 -or $end -le $start) { throw 'Cannot locate functions' }
. ([scriptblock]::Create($source.Substring($start,$end-$start))) -Preview
function Check($ok,$message) {
    if (!$ok) { throw "FAIL - $message" }
    Write-Host "PASS - $message"
}
function Make-File($path,[switch]$Old) {
    [IO.File]::WriteAllText($path,'test')
    if ($Old) {
        [IO.File]::SetCreationTimeUtc($path,[DateTime]::UtcNow.AddDays(-10))
        [IO.File]::SetLastWriteTimeUtc($path,[DateTime]::UtcNow.AddDays(-10))
    }
}
$rootTest = Join-Path $PSScriptRoot "fixture-$runId"
$hive = [Microsoft.Win32.Registry]::CurrentUser
$testKey = "Software\WindowsTuneTest-$runId"
$backupPath = "$testKey\backup"
$local = $rootTest
$dir = "$rootTest\Temp"
$link = "$dir\link"
if ([IO.Directory]::Exists($rootTest) -or $hive.OpenSubKey($testKey)) { throw 'Fixture collision' }
try {
    & {
        $Interactive = $true
        $Dashboard = $true
        $build = 22631
        $frames = [Collections.Generic.List[string]]::new()
        $written = [Collections.Generic.List[string]]::new()
        function Write-Host { param($Object,[switch]$NoNewline) $frames.Add([string]$Object) }
        function Set-Preference($path,$name,$value) { $written.Add($name) }
        function Assert-Menu($ok,$description) {
            if (!$ok) { throw "FAIL - $description" }
            [Console]::WriteLine("PASS - $description")
        }
        $inputBefore = [Console]::In
        try {
            [Console]::SetIn([IO.StringReader]::new([Environment]::NewLine))
            $continue = Select-Appearance
            Update-Preferences
            Assert-Menu ($continue -and $written.Count -eq 4 -and !$script:off.Count) 'Enter preserves all appearance preferences'
            $menu = $frames[$frames.Count-1]
            Assert-Menu (([regex]::Matches($menu,'KEEP  ')).Count -eq 8 -and $menu.Contains('Transparency') -and $menu.Contains('Feedback requests')) 'eight complete feature descriptions'
            Assert-Menu (($menu -split '\n').Count -lt 24 -and $menu.Contains('Terminal') -and $menu.Contains('arpanpramanik.in')) 'dashboard fits 80 by 24'
            $written.Clear()
            [Console]::SetIn([IO.StringReader]::new("bad`n1 2 5`n2`n`n"))
            $continue = Select-Appearance
            Update-Preferences
            Assert-Menu ($continue -and $written.Count -eq 7 -and $written.Contains('EnableTransparency') -and
                $written.Contains('BingSearchEnabled') -and !$written.Contains('TaskbarDa')) 'only selected appearance settings are touched'
            $written.Clear()
            $build = 19045
            [Console]::SetIn([IO.StringReader]::new("1,2,3,4,5,6,7,8`n`n"))
            $continue = Select-Appearance
            Update-Preferences
            Assert-Menu ($written.Contains('ShellFeedsTaskbarViewMode') -and !$written.Contains('TaskbarDa') -and
                $written.Contains('ShowStartupPanel') -and $written.Contains('NumberOfSIUFInPeriod')) 'Windows 10 taskbar and optional prompts'
            [Console]::SetIn([IO.StringReader]::new('q'))
            Assert-Menu (!(Select-Appearance)) 'Q cancels before writes'
            $Interactive = $false
            $script:off[1] = $true
            Assert-Menu ((Select-Appearance) -and !$script:off.Count) 'unattended defaults preserve appearance'
            $script:history.Clear()
            $script:screen = @()
            Report ('X' * 130 + [char]27 + 'end')
            Assert-Menu ($script:history.Count -eq 2 -and ($script:history -join '').EndsWith(' end')) 'long messages wrap and strip terminal commands'
            $script:percent = 35
            Show-Panel -Force
            Assert-Menu ($frames[$frames.Count-1].Contains('35%')) 'repair progress drawn'
            $script:percent = $null
            [Console]::SetIn([IO.StringReader]::new("p`nn`n`n"))
            foreach ($n in 1..12) { Report "line $n" }
            Finish-Panel
            Assert-Menu (($frames -join '').Contains('line 3') -and ($frames -join '').Contains('line 12')) 'page through earlier terminal output'
        } finally { [Console]::SetIn($inputBefore) }
    }
    foreach ($sub in @('Temp\sub','Prefetch','Logs','Outside','Packages')) {
        [void][IO.Directory]::CreateDirectory("$rootTest\$sub")
    }
    foreach ($file in @('old.tmp','sub\test.cache','notes.docx','held.tmp','sub\report.tmp.txt','AutoRecover.tmp')) {
        Make-File "$dir\$file" -Old
    }
    Make-File "$dir\recent.tmp"
    Make-File "$rootTest\Outside\safe.tmp" -Old
    [void](New-Item -ItemType Junction -Path $link -Target "$rootTest\Outside")
    Check (!(Test-PlainDirectory $link)) 'junction rejected'
    Clear-CacheFiles $dir '\.(tmp|temp|cache)$' 'test preview' 7 -Nested
    Check ([IO.File]::Exists("$dir\old.tmp")) 'preview preserves files'
    $Preview = $false
    $held = [IO.File]::Open("$dir\held.tmp",'Open','Read','None')
    try { Clear-CacheFiles $dir '\.(tmp|temp|cache)$' 'test apply' 7 -Nested }
    finally { $held.Dispose() }
    Check (![IO.File]::Exists("$dir\old.tmp") -and ![IO.File]::Exists("$dir\sub\test.cache")) 'stale temp files removed'
    foreach ($file in @('recent.tmp','notes.docx','held.tmp','sub\report.tmp.txt','link\safe.tmp','AutoRecover.tmp')) {
        Check ([IO.File]::Exists("$dir\$file")) "protected $file"
    }
    $profileDir = "$local\Google\Chrome\User Data\Default"
    [void][IO.Directory]::CreateDirectory("$profileDir\Cache\Cache_Data")
    Make-File "$profileDir\Cache\Cache_Data\abcdef0123456789_0"
    Make-File "$profileDir\Cookies"
    Make-File "$profileDir\History"
    Make-File "$profileDir\Cache\Cache_Data\other.txt"
    & {
        function Get-Process { param($Name,$ErrorAction) }
        Clear-UserCaches
    }
    Check (![IO.File]::Exists("$profileDir\Cache\Cache_Data\abcdef0123456789_0")) 'browser cache removed'
    foreach ($file in @('Cookies','History','Cache\Cache_Data\other.txt')) {
        Check ([IO.File]::Exists("$profileDir\$file")) "protected $file"
    }
    $pkg = [pscustomobject]@{
        Name='Microsoft.BingNews'; PackageFamilyName='Microsoft.BingNews_8wekyb3d8bbwe'
        SignatureKind='Store'; NonRemovable=$false; Status='Ok'; InstallLocation="$win\Mock"; PackageFullName='Test.News'
    }
    $appRoot = "$local\Packages\$($pkg.PackageFamilyName)"
    $runningPaths = @()
    Check ((Get-AppAction $pkg) -eq 'Remove') 'absent package data'
    [void][IO.Directory]::CreateDirectory("$appRoot\LocalState")
    Check ((Get-AppAction $pkg) -eq 'Remove') 'empty package'
    $runningPaths = @("$win\Mock\app.exe")
    Check ((Get-AppAction $pkg) -eq 'Running') 'running app detected'
    $runningPaths = @()
    $pkg.NonRemovable = $true
    Check ((Get-AppAction $pkg) -eq 'Keep') 'protected app'
    $pkg.NonRemovable = $false
    Make-File "$appRoot\LocalState\notes.txt"
    Check ((Get-AppAction $pkg) -eq 'Ask') 'local app files require confirmation'
    & {
        function Get-AppxPackage { param($PackageTypeFilter) $pkg }
        function Get-RunningPaths { if ($simulateOpen) { "$win\Mock\app.exe" } }
        $calls = [Collections.Generic.List[string]]::new()
        function Remove-AppxPackage { param($Package,$Confirm,$ErrorAction) $calls.Add($Package) }
        $Interactive = $true
        $originalInput = [Console]::In
        try {
            foreach ($reply in @('','n','no','  ','maybe')) {
                [Console]::SetIn([IO.StringReader]::new($reply + [Environment]::NewLine))
                Invoke-AppCleanup
                Check ($calls.Count -eq 0) "kept on '$reply' or end of input"
            }
            [Console]::SetIn([IO.StringReader]::new('yes'))
            $Interactive = $false
            Invoke-AppCleanup
            Check (!$calls.Count) 'no unattended consent'
            $Interactive = $true
            $Preview = $true
            Invoke-AppCleanup
            Check (!$calls.Count) 'preview cannot uninstall'
            $Preview = $false
            $simulateOpen = $true
            Invoke-AppCleanup
            Check (!$calls.Count) 'even an approved open app must close first'
            $simulateOpen = $false
            [Console]::SetIn([IO.StringReader]::new(' Y '))
            Invoke-AppCleanup
            Check ($calls.Count -eq 1 -and $calls[0] -eq 'Test.News') 'yes uninstalls only the approved package'
            $pkg.NonRemovable = $true
            [Console]::SetIn([IO.StringReader]::new('yes'))
            Invoke-AppCleanup
            Check ($calls.Count -eq 1) 'consent cannot override protection'
            $pkg.NonRemovable = $false
        } finally { [Console]::SetIn($originalInput) }
    }
    $pkg.Name='Microsoft.WindowsStore'
    Check ((Get-AppAction $pkg) -eq 'Keep') 'other packages rejected'
    $reg = $hive.CreateSubKey($testKey)
    try {
        $reg.SetValue('before',7,'DWord')
        foreach ($i in 1,2) {
            Set-Preference $testKey 'before' 0
            Set-Preference $testKey 'absent' 1
            Set-Preference $testKey 'edited' 0
        }
        Check ($reg.GetValue('before') -eq 0 -and $reg.GetValue('absent') -eq 1) 'apply twice'
        $reg.SetValue('edited',5,'DWord')
        $Undo = $true
        foreach ($name in @('before','edited')) { Set-Preference $testKey $name 0 }
        Set-Preference $testKey 'absent' 1
        Check ($reg.GetValue('before') -eq 7 -and $null -eq $reg.GetValue('absent')) 'restore original and absent values'
        Check ($reg.GetValue('edited') -eq 5 -and !$script:issues) 'preserve later changes'
    } finally { $reg.Dispose() }

    # Test the encoded child with a fixture Windows root and mock repairs.
    Make-File "$rootTest\Prefetch\PROGRAM.EXE-1234ABCD.pf"
    Make-File "$rootTest\Prefetch\other.pf"
    $win = $rootTest
    $original = [Text.Encoding]::Unicode.GetString([Convert]::FromBase64String((Get-SystemCommand)))
    $null = [scriptblock]::Create($original)
    $mock = $original.Replace("[Environment]::GetFolderPath('Windows')",("'" + $rootTest.Replace("'","''") + "'"))
    # Exercise both encodings with harmless output from two child processes.
    $mock = $mock.Replace('$proc.StartInfo.FileName = "$win\System32\$tool"', '$proc.StartInfo.FileName = "$PSHOME\powershell.exe"')
    $emit = @'
            $body = "[Console]::WriteLine('Progress 45%'); Start-Sleep -Milliseconds 1150; [Console]::WriteLine('Done 100%')"
            if ($tool -eq 'sfc.exe') { $body = '[Console]::OutputEncoding = [Text.Encoding]::Unicode; ' + $body }
            $proc.StartInfo.Arguments = '-NoProfile -NonInteractive -EncodedCommand ' + [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($body))
'@
    $mock = $mock.Replace('$proc.StartInfo.Arguments = $arguments',$emit)
    if ($mock.Contains('GetFolderPath') -or $mock.Contains('$win\System32\$tool') -or !$mock.Contains($rootTest) -or
        !$mock.Contains('Progress 45%') -or !$mock.Contains('FileName = "$PSHOME\powershell.exe"')) { throw 'Invalid mock' }
    function Get-SystemCommand { [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($mock)) }
    $invoke = (Get-Command Invoke-SystemStage).Definition.Replace('-Verb RunAs','-Verb Open').Replace('$exe = "$win\System32\WindowsPowerShell\v1.0\powershell.exe"','$exe = "$PSHOME\powershell.exe"').Replace('-WorkingDirectory "$win\System32"','-WorkingDirectory $rootTest')
    if ($invoke.Contains('RunAs')) { throw 'Elevation disabled in tests' }
    & ([scriptblock]::Create($invoke))
    $summary = [IO.File]::ReadAllText("$rootTest\Logs\Ripple Windows-$runId.log")
    Check (!$script:issues -and $summary -match '(?s)DISM.exe.*sfc.exe') 'child log and repair order'
    Check (([regex]::Matches($summary,'Progress 45%')).Count -eq 2 -and $script:percent -eq 100) 'both live repair output formats decoded'
    Check (![IO.File]::Exists("$rootTest\Prefetch\PROGRAM.EXE-1234ABCD.pf") -and [IO.File]::Exists("$rootTest\Prefetch\other.pf")) 'Prefetch names filtered'
} finally {
    $hive.DeleteSubKeyTree($testKey,$false)
    if ([IO.Directory]::Exists($link)) { [IO.Directory]::Delete($link) }
    if ([IO.Directory]::GetParent($rootTest).FullName -eq $PSScriptRoot -and
        [IO.Path]::GetFileName($rootTest) -eq "fixture-$runId" -and (Test-PlainDirectory $rootTest)) {
        [IO.Directory]::Delete($rootTest,$true)
    }
}
