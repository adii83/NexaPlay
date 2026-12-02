param([switch]$SkipBuild, [switch]$LegacyWebsite)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $repo 'NexaPlay\bin\x64\Debug\net8.0-windows10.0.19041.0\win-x64\NexaPlay.exe'
$msbuild = 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe'
Get-Process NexaPlay -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | ForEach-Object {
    [void]$_.CloseMainWindow()
    if (!$_.WaitForExit(5000)) { throw 'Tutup NexaPlay yang sedang berjalan sebelum melanjutkan.' }
}
if (!$SkipBuild) {
    & $msbuild (Join-Path $repo 'NexaPlay\NexaPlay.csproj') /restore /p:Configuration=Debug /p:Platform=x64 /v:minimal /nologo
    if ($LASTEXITCODE -ne 0) { throw 'Build NexaPlay gagal.' }
}
if (!(Test-Path -LiteralPath $exe)) { throw 'Build Debug x64 belum tersedia.' }
$startInfo = [System.Diagnostics.ProcessStartInfo]::new($exe)
$startInfo.WorkingDirectory = Split-Path $exe -Parent
$startInfo.UseShellExecute = $false
[void]$startInfo.Environment.Remove('NEXAPLAY_SHARING_LOCAL_CONFIG')
[void]$startInfo.Environment.Remove('NEXAPLAY_LICENSE_PROFILE')
[void]$startInfo.Environment.Remove('NEXAPLAY_STANDARD_KEY_FILE')
$startInfo.Environment['NEXAPLAY_SHARING_VPS_V1'] = if ($LegacyWebsite) { '0' } else { '1' }
Write-Host $(if ($LegacyWebsite) { 'Mode website lama untuk pemeriksaan kompatibilitas.' } else { 'Mode halaman aplikasi v1 VPS. Pilih kartu website pada Steam Sharing.' })
Write-Host 'Data akun berasal dari VPS; tombol kode dan laporan memakai layanan nyata.'
$app = [System.Diagnostics.Process]::Start($startInfo)
$app.WaitForExit()
