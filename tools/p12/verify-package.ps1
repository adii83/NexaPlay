param(
    [string]$ExpectedSigner,
    [switch]$InspectUnsigned,
    [string]$Manifest
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$release = Join-Path $root 'target/release'
$version = (Get-Content -LiteralPath (Join-Path $root 'desktop/src-tauri/tauri.conf.json') -Raw | ConvertFrom-Json).version
$installer = Join-Path $release "bundle/nsis/NexaPlay Migration_${version}_x64-setup.exe"
if (-not $InspectUnsigned -and ($ExpectedSigner -notmatch '^[a-fA-F0-9]{40}$' -or -not $Manifest)) {
    throw 'Supply the independently verified publisher certificate thumbprint and final manifest.'
}
$artifacts = [ordered]@{
    app = Join-Path $release 'nexaplay-migration.exe'
    helper = Join-Path $release 'nexaplay-helper.exe'
    installer = $installer
}
$result = [ordered]@{}
foreach ($entry in $artifacts.GetEnumerator()) {
    $file = Get-Item -LiteralPath $entry.Value
    $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
    if (-not $InspectUnsigned -and ($signature.Status -ne 'Valid' -or
        $signature.SignerCertificate.Thumbprint -ne $ExpectedSigner -or
        -not $signature.TimeStamperCertificate)) {
        throw "Publisher or timestamp validation failed for $($entry.Key)"
    }
    $result[$entry.Key] = [ordered]@{
        name = $file.Name
        bytes = $file.Length
        sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
        signature = $signature.Status.ToString()
    }
}
if ($Manifest) {
    $data = Get-Content -LiteralPath $Manifest -Raw -Encoding UTF8 | ConvertFrom-Json
    $url = [uri]$data.installerUrl
    if ($data.version -cne $version -or $data.installerSha256 -ne $result.installer.sha256 -or
        $url.Scheme -ne 'https' -or $url.Host -ne 'github.com' -or $url.UserInfo -or
        -not $url.IsDefaultPort -or -not $url.AbsolutePath.StartsWith('/adii83/NexaPlay/releases/download/') -or
        [Uri]::UnescapeDataString($url.Segments[-1]) -cne $result.installer.name) {
        throw 'Manifest identity or hash mismatch.'
    }
}
[ordered]@{
    version = $version
    inspectionOnly = [bool]$InspectUnsigned
    manifestChecked = [bool]$Manifest
    artifacts = $result
} | ConvertTo-Json -Depth 5
