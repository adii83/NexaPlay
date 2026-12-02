param([switch]$SkipBuild, [switch]$ValidateOnly)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$keyFile = Join-Path $repo '.private\standard-license-key.txt'
if (!(Test-Path -LiteralPath $keyFile -PathType Leaf)) { throw 'Berkas lisensi Standard pribadi belum tersedia.' }
$configuredKey = (Get-Content -LiteralPath $keyFile -Raw).Trim()
if ($configuredKey -notmatch '^NXP(?:-[A-Z0-9]{4}){4}$') { throw 'Format lisensi Standard tidak valid.' }
$configuredKey = $null
if ($ValidateOnly) { Write-Host 'Konfigurasi launcher Standard valid; aplikasi tidak dijalankan dan lisensi tidak diaktifkan.'; return }
$exe = Join-Path $repo 'NexaPlay\bin\x64\Debug\net8.0-windows10.0.19041.0\win-x64\NexaPlay.exe'
Get-Process NexaPlay -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | ForEach-Object {
    [void]$_.CloseMainWindow()
    if (!$_.WaitForExit(5000)) { throw 'Tutup NexaPlay yang sedang berjalan sebelum melanjutkan.' }
}
if (!$SkipBuild) {
    if (Test-Path -LiteralPath 'E:\MyProjectt\steam-sharing\sharing-site\desktop-v1\account-ui.js') {
        & (Join-Path $PSScriptRoot 'Sync-SteamSharingAssets.ps1')
    }
    & 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe' (Join-Path $repo 'NexaPlay\NexaPlay.csproj') /restore /p:Configuration=Debug /p:Platform=x64 /v:minimal /nologo
    if ($LASTEXITCODE -ne 0) { throw 'Build NexaPlay gagal.' }
}
if (!(Test-Path -LiteralPath $exe)) { throw 'Build Debug x64 belum tersedia.' }
$startInfo = [System.Diagnostics.ProcessStartInfo]::new($exe)
$startInfo.WorkingDirectory = Split-Path $exe -Parent
$startInfo.UseShellExecute = $false
[void]$startInfo.Environment.Remove('NEXAPLAY_SHARING_LOCAL_CONFIG')
$startInfo.Environment['NEXAPLAY_SHARING_VPS_V1'] = '1'
$startInfo.Environment['NEXAPLAY_LICENSE_PROFILE'] = 'standard'
$startInfo.Environment['NEXAPLAY_STANDARD_KEY_FILE'] = $keyFile
Write-Host 'Menjalankan NexaPlay dengan profil lisensi Standard terpisah; aktivasi/validasi memakai server lisensi asli.'
$app = [System.Diagnostics.Process]::Start($startInfo)
$app.WaitForExit()
exit $app.ExitCode
