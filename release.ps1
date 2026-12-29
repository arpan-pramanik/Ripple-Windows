param([switch]$Draft, [switch]$CheckOnly, [string]$NotesFile)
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
if ($Draft) {
    if (!$NotesFile) { throw 'Supply the release notes with -NotesFile.' }
    $notes=(Get-Content -LiteralPath $NotesFile -Raw -Encoding UTF8).Trim()
    if (!$notes.StartsWith("## Changelog")) { throw 'Add a Changelog section.' }
}
$sha=git rev-parse HEAD
if ($LASTEXITCODE -or !$sha) { throw 'Missing commit.' }
$dirty=git status --porcelain
if ($LASTEXITCODE -or $dirty) { throw 'Commit your changes before building.' }
if ($Draft) {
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
Push-Location "$work\source"
try {
    foreach ($step in 'build.ps1 -Test','build.ps1 -Test -TestX86','tests\Engine.tests.ps1','tests\ripple.tests.ps1','build.ps1') {
        $parts=$step.Split(' ')
        & powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File @parts
        if ($LASTEXITCODE) { throw "Failed $step" }
    }
    $msi="dist\RippleWindows-$version-alpha.msi"
    $zip="dist\RippleWindows-$version-alpha-portable.zip"
    $hashes=Get-FileHash $msi,$zip | ForEach-Object { $_.Hash+'  '+[IO.Path]::GetFileName($_.Path) }
    $body=$notes+[Environment]::NewLine+[Environment]::NewLine+'Unsigned alpha builds. Extract the entire ZIP before opening RippleWindows.exe.'+[Environment]::NewLine+[Environment]::NewLine+'SHA-256'+[Environment]::NewLine+[Environment]::NewLine+'    '+($hashes -join ([Environment]::NewLine+'    '))
    [IO.File]::WriteAllText("$work\notes.md",$body)
    "Review packages in $work\source\dist"
    if ($Draft) {
        gh release create $tag $msi $zip --repo $repo --target $sha --draft --prerelease --title "Ripple Windows $version (Alpha)" --notes-file "$work\notes.md"
        if ($LASTEXITCODE) { throw 'Check GitHub for a partial draft.' }
    }
} finally { Pop-Location }
