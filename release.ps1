param([switch]$Draft, [switch]$UpdateSignatureOnly, [switch]$CheckOnly, [string]$NotesFile)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if ($Draft -and $CheckOnly) { throw 'Choose either a draft or a check.' }
$repo='arpan-pramanik/Ripple-Windows'
$version=([xml](Get-Content src/Setup.wxs -Raw)).Wix.Product.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid MSI version.' }
$tag="v$version"
foreach ($file in 'src/RippleWindows.cs','src/app.manifest','src/Engine.ps1','src/Pages.cs','build.ps1') {
    $versions=[regex]::Matches((Get-Content $file -Raw),'(?<!\d)\d+\.\d+\.\d+\b') | ForEach-Object Value
    if ($version -notin $versions -or @($versions | Where-Object {$_ -ne $version -and $_ -ne '4.0.30319'}).Count) {
        throw "Check the version in $file"
    }
}
if ($CheckOnly) { "Checked $tag."; return }
$notes=''
if ($Draft -or $NotesFile) {
    if (!$NotesFile) { throw 'Supply the release notes with -NotesFile.' }
    $notes=(Get-Content -LiteralPath $NotesFile -Raw -Encoding UTF8).Trim()
    if (!$notes.StartsWith("## Changelog") -or $notes -notmatch '(?m)^- \S') { throw 'Include a Changelog heading and at least one bullet.' }
}

$sha=git rev-parse HEAD
if ($LASTEXITCODE -or !$sha) { throw 'Missing commit.' }
$dirty=git status --porcelain
if ($LASTEXITCODE -or $dirty) { throw 'Commit your changes before building.' }
if ($Draft) {
    if (!$env:RIPPLE_SIGNTOOL) {
        $localTool=git config --local --get ripple.signtool
        if ($localTool) { $env:RIPPLE_SIGNTOOL=$localTool }
    }
    $remote=gh api "repos/$repo/commits/main" --jq .sha
    if ($LASTEXITCODE -or $remote -ne $sha) { throw 'Push the release commit to main first.' }
    $tags=gh release list --repo $repo --limit 100 --json tagName --jq '.[].tagName'
    if ($LASTEXITCODE -or $tag -in $tags) { throw 'Could not verify a new release tag.' }
}

# Build a fresh copy. Local settings and previous packages stay out.
$work=Join-Path $PSScriptRoot ('build\release-'+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($work)
git archive --format=zip "--output=$work\source.zip" $sha
if ($LASTEXITCODE) { throw 'Could not export the commit.' }
Expand-Archive -LiteralPath "$work\source.zip" -DestinationPath "$work\source"
# The build verifies the WiX archive hash before extraction.
if (Test-Path build/wix.zip) {
    [void][IO.Directory]::CreateDirectory("$work/source/build")
    Copy-Item build/wix.zip "$work/source/build/wix.zip"
}
Push-Location "$work\source"
try {
    foreach ($step in 'build.ps1 -Test','build.ps1 -Test -TestX86','tests\Engine.tests.ps1','tests\ripple.tests.ps1','build.ps1') {
        $parts=$step.Split(' ')
        if ($Draft -and !$UpdateSignatureOnly -and $step -eq 'build.ps1') {
            $parts+='-SignRelease'
        }
        & powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File @parts
        if ($LASTEXITCODE) { throw "Failed $step" }
    }
    $msi="dist\RippleWindows-$version.msi"
    $zip="dist\RippleWindows-$version-portable.zip"
    [IO.File]::WriteAllText("$work\notes.md",$notes)
    "Review packages in $work\source\dist"
    if ($Draft) {
        # Only the release owner can sign updates. CI verifies the public key.
        $provider=[Security.Cryptography.CspParameters]::new(24)
        $provider.KeyContainerName='RippleWindows.Release.v1'
        $provider.Flags=[Security.Cryptography.CspProviderFlags]::UseExistingKey
        $rsa=[Security.Cryptography.RSACryptoServiceProvider]::new($provider)
        try {
            $key=[regex]::Match((Get-Content src/InstallUpdate.cs -Raw),'UpdatePublicKey="([^"]+)"').Groups[1].Value
            if ($rsa.ToXmlString($false) -cne $key) {throw 'Wrong release key.'}
            $record=@($tag,(Get-FileHash $msi).Hash,(Get-FileHash $zip).Hash,(Get-FileHash dist/Mint/RippleWindows.exe).Hash)
            $bytes=[Text.Encoding]::ASCII.GetBytes(($record -join [char]10))
            $signature=$rsa.SignData($bytes,'SHA256')
            ($record + [Convert]::ToBase64String($signature)) | Set-Content dist/update.txt -Encoding Ascii
        } finally { $rsa.Dispose() }
        # Older clients request the original filenames. The bytes must be identical.
        $compat=@()
        foreach($channel in 'alpha','beta'){
            foreach($source in $msi,$zip){
                $aliasPath=$source.Replace("$version","$version-$channel")
                Copy-Item -LiteralPath $source -Destination $aliasPath
                $compat+=$aliasPath
            }
        }
        gh release create $tag $msi $zip @compat dist/update.txt --repo $repo --target $sha --draft --title "Ripple Windows $version" --notes-file "$work\notes.md"
        if ($LASTEXITCODE) { throw 'Check GitHub for a partial draft.' }
        $drafts=gh api "repos/$repo/releases" | ConvertFrom-Json
        $pending=$drafts | Where-Object { $_.draft -and $_.tag_name -ceq $tag -and $_.target_commitish -ceq $sha }
        if ($LASTEXITCODE -or !$pending.id) { throw 'Could not find the new draft.' }
        $env:DRAFT_ID=[string]$pending.id
        Write-Output "Draft $env:DRAFT_ID"
        & pwsh.exe -NoProfile -File tests/Publish.ps1
        if ($LASTEXITCODE) { throw 'Draft verification failed.' }
        gh workflow run windows.yml --repo $repo --ref main -f "draft_id=$env:DRAFT_ID"
        if ($LASTEXITCODE) { throw 'Draft is ready. Retry the Windows workflow with the draft ID.' }
    }
} finally { Pop-Location }
