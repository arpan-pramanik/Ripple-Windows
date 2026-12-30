param([switch]$Test, [switch]$NoMsi, [switch]$TestX86, [switch]$SignRelease)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

if ($SignRelease) {
    if ($Test -or $NoMsi) { throw 'Release builds need both Windows packages.' }
    $publisher='Arpan Pramanik'
    $certificates=@(Get-ChildItem Cert:\CurrentUser\My,Cert:\LocalMachine\My -CodeSigningCert |
        Where-Object {
            $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) -and
            $_.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName,$false) -ceq $publisher -and
            $_.Issuer -ne $_.Subject -and $_.Verify()
        })
    if ($certificates.Count -ne 1) { throw "Expected one valid code signing certificate for $publisher." }
    $cert=$certificates[0]
    $tool=$env:RIPPLE_SIGNTOOL
    if (!$tool) { $tool=(Get-Command signtool.exe -CommandType Application -ErrorAction Stop).Source }
    $sdk=Get-AuthenticodeSignature -LiteralPath $tool
    if ($sdk.Status -ne 'Valid' -or $sdk.SignerCertificate.Subject -notmatch '(^|, )O=Microsoft Corporation(,|$)') {
        throw 'Expected Microsoft SignTool.'
    }
}
function Complete-WindowsPackage([string]$Path) {
    if (!$SignRelease) { return }
    $location=@()
    if ($cert.PSParentPath -match 'LocalMachine\\My$') { $location=@('/sm') }
    & $tool sign @location /sha1 $cert.Thumbprint /fd SHA256 /tr 'http://timestamp.digicert.com' /td SHA256 /d 'Ripple Windows' $Path
    if ($LASTEXITCODE) { throw "Could not sign $Path" }
    & $tool verify /pa /all /tw $Path
    if ($LASTEXITCODE) { throw "Could not verify $Path" }
    $signature=Get-AuthenticodeSignature -LiteralPath $Path
    if ($signature.Status -ne 'Valid' -or !$signature.TimeStamperCertificate -or
        $signature.SignerCertificate.Thumbprint -ne $cert.Thumbprint) {
        throw "Unexpected publisher or missing timestamp for $Path"
    }
}

[void][IO.Directory]::CreateDirectory("$PSScriptRoot\build")
[void][IO.Directory]::CreateDirectory("$PSScriptRoot\dist")
$source = [IO.File]::ReadAllText("$PSScriptRoot\ripple.sh")
# These markers in ripple.sh tell the desktop build which bits to reuse.
function Extract-Block($start,$stop) {
    $i = $source.IndexOf($start)
    $j = $source.IndexOf($stop,$i)
    if ($i -lt 0 -or $j -le $i) { throw "Missing shared functions at $start" }
    return $source.Substring($i,$j-$i)
}
$engine = (Extract-Block 'function Test-PlainDirectory' 'function Confirm-AppRemoval') +
          (Extract-Block 'function Set-Preference' 'function Select-Appearance') +
          (Extract-Block 'function Update-Preferences' 'function Finish-Panel') +
          [IO.File]::ReadAllText("$PSScriptRoot\src\Choices.ps1") + [Environment]::NewLine +
          [IO.File]::ReadAllText("$PSScriptRoot\src\Engine.ps1")
$null = [scriptblock]::Create($engine)
[IO.File]::WriteAllText("$PSScriptRoot\build\Engine.ps1",$engine)
$fw = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319"
$refs = @('PresentationFramework','PresentationCore','WindowsBase') | ForEach-Object { "/r:$fw\WPF\$_.dll" }
$platform = 'anycpu'
if ($TestX86) {
    if (!$Test) { throw 'Use -TestX86 with -Test' }
    $platform = 'x86'
}
$flags = @('/nologo','/target:winexe',"/platform:$platform",'/optimize+','/codepage:65001','/r:System.Xml.Linq.dll','/r:System.Windows.Forms.dll','/r:System.Xaml.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll','/r:System.Management.dll','/r:System.IO.Compression.dll',
    '/resource:assets\buy-me-a-coffee.png,coffee-button','/resource:LICENSE,project-license','/resource:src\Choices.ps1,choices','/resource:build\Engine.ps1,engine','/resource:src\Theme.xaml,theme','/win32manifest:src\app.manifest')
& "$PSScriptRoot\src\Icon.ps1"

$files = (Get-ChildItem 'src\*.cs').FullName
if ($Test) {
    # Windows can keep a font mapped after the first test exits.
    foreach ($font in Get-ChildItem 'src\Roboto*') {
        $target=Join-Path build $font.Name
        if (!(Test-Path $target) -or (Get-FileHash $target).Hash -ne (Get-FileHash $font.FullName).Hash) {
            Copy-Item -LiteralPath $font.FullName -Destination $target
        }
    }
    & "$fw\csc.exe" @refs @flags /win32icon:src\RippleWindows.ico /define:TEST /out:build\RippleWindows.Test.exe @files tests\Gui.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    $testRun = Start-Process -FilePath "$PSScriptRoot\build\RippleWindows.Test.exe" -WorkingDirectory $PSScriptRoot -WindowStyle Hidden -PassThru -Wait
    Get-Content build\results.txt
    if ($testRun.ExitCode) { throw 'GUI tests failed' }
    return
}
[void][IO.Directory]::CreateDirectory("$PSScriptRoot\dist\Mint")
Copy-Item -Path 'src\Roboto*' -Destination dist\Mint
& "$fw\csc.exe" @refs @flags /win32icon:src\RippleWindows.ico /out:dist\Mint\RippleWindows.exe @files
if ($LASTEXITCODE) { throw 'Compilation failed' }
Complete-WindowsPackage 'dist\Mint\RippleWindows.exe'
Compress-Archive -Path dist\Mint\RippleWindows.exe,dist\Mint\Roboto* -DestinationPath dist\RippleWindows-1.0.5-portable.zip -Force
if ($NoMsi) { return }
if (!(Test-Path build\wix\candle.exe)) {
    if (!(Test-Path build\wix.zip)) {
        Invoke-WebRequest -UseBasicParsing https://github.com/wixtoolset/wix3/releases/download/wix3141rtm/wix314-binaries.zip -OutFile build\wix.zip
    }
    if ((Get-FileHash build\wix.zip).Hash -ne '6AC824E1642D6F7277D0ED7EA09411A508F6116BA6FAE0AA5F2C7DAA2FF43D31') { throw 'WiX archive mismatch' }
    Expand-Archive build\wix.zip build\wix
}
& build\wix\candle.exe -nologo -arch x86 -out build\Setup.wixobj src\Setup.wxs
if ($LASTEXITCODE) { throw 'Installer compile failed' }
& build\wix\light.exe -nologo -ext WixUIExtension -spdb -out dist\RippleWindows-1.0.5.msi build\Setup.wixobj
if ($LASTEXITCODE) { throw 'Installer link failed' }
Complete-WindowsPackage 'dist\RippleWindows-1.0.5.msi'

