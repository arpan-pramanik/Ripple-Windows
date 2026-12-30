param([switch]$Publish)
$ErrorActionPreference='Stop'
if ($env:DRAFT_ID -notmatch '^[0-9]{1,18}$') { throw 'Expected numeric draft ID.' }
$repo='arpan-pramanik/Ripple-Windows'
$sha=git rev-parse HEAD
$endpoint="repos/$repo/releases/$env:DRAFT_ID"
$version=([xml](Get-Content src/Setup.wxs -Raw)).Wix.Product.Version
$tag="v$version"
$draft=gh api $endpoint | ConvertFrom-Json
if ($LASTEXITCODE -or !$draft.draft -or $draft.prerelease -or $draft.tag_name -cne $tag -or
    $draft.target_commitish -cne $sha -or $draft.assets.Count -ne 7 -or
    $draft.body -notmatch '(?m)^## Changelog\r?$' -or $draft.body -notmatch '(?m)^- \S') {
    throw 'Draft, notes or commit mismatch.'
}
$manifest=$draft.assets | Where-Object name -CEQ 'update.txt'
if (!$manifest -or $manifest.size -gt 4096) { throw 'Missing update record.' }
$record=@(gh api "repos/$repo/releases/assets/$($manifest.id)" -H 'Accept: application/octet-stream')
if ($LASTEXITCODE -or $record.Count -ne 5 -or $record[0] -cne $tag) { throw 'Invalid update record.' }
$key=[regex]::Match((Get-Content src/InstallUpdate.cs -Raw),'UpdatePublicKey="([^"]+)"').Groups[1].Value
$rsa=[Security.Cryptography.RSA]::Create()
try {
    $rsa.FromXmlString($key)
    $bytes=[Text.Encoding]::ASCII.GetBytes(($record[0..3] -join [char]10))
    if (!$rsa.VerifyData($bytes,[Convert]::FromBase64String($record[4]),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)) {
        throw 'Invalid release signature.'
    }
} finally { $rsa.Dispose() }
$names=@("RippleWindows-$version.msi","RippleWindows-$version-portable.zip")
for ($i=0;$i -lt 2;$i++) {
    $asset=$draft.assets | Where-Object name -CEQ $names[$i]
    foreach($channel in 'alpha','beta'){
        $aliasName=$names[$i].Replace("$version","$version-$channel")
        $legacy=$draft.assets | Where-Object name -CEQ $aliasName
        if (!$legacy -or $legacy.state -ne 'uploaded' -or $legacy.digest -ne $asset.digest) {throw 'Compatibility download mismatch.'}
    }
    if (!$asset -or $asset.state -ne 'uploaded' -or $asset.digest -ne "sha256:$($record[$i+1])") { throw 'Release file mismatch.' }
}
$main=gh api "repos/$repo/commits/main" --jq .sha
if ($LASTEXITCODE -or $main -cne $sha) { throw 'Main has changed. Build a fresh draft.' }
"Verified signed $tag packages."
if ($Publish) {
    if ($env:GITHUB_REF -ne 'refs/heads/main' -or $env:GITHUB_EVENT_NAME -ne 'workflow_dispatch' -or $env:GITHUB_REPOSITORY -ne $repo) {
        throw 'Only the main release workflow publishes.'
    }
    gh api -X PATCH $endpoint -F draft=false --jq .html_url
    if ($LASTEXITCODE) { throw 'Publication failed.' }
}
