param(
    [string]$WebProject = 'E:\MyProjectt\steam-sharing',
    [int]$Port = 8027,
    [switch]$UseDevelopmentData,
    [int[]]$AppId = @(101, 2161700, 1222690),
    [ValidateRange(2,120)][int]$AccountCards = 2,
    [switch]$SkipBuild
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$web = (Resolve-Path -LiteralPath $WebProject).Path
$database = Join-Path $web '.private\dev\steam-sharing.stage1.sqlite3'
$manifest = Join-Path $web '.private\dev\nexaplay-local.json'
$exe = Join-Path $repo 'NexaPlay\bin\x64\Debug\net8.0-windows10.0.19041.0\win-x64\NexaPlay.exe'
$msbuild = 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe'
if (!(Test-Path -LiteralPath $database) -or $Port -lt 1024 -or $Port -gt 65535 -or ($AppId | Where-Object { $_ -le 0 })) { throw 'Database salinan/port/App ID tidak valid.' }
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) { throw "Port $Port sudah dipakai. Server yang ada tidak dihentikan." }
$previousConfig = $env:NEXAPLAY_SHARING_LOCAL_CONFIG
$server = $null
try {
    Get-Process NexaPlay -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | ForEach-Object {
        [void]$_.CloseMainWindow()
        if (!$_.WaitForExit(5000)) { $_.Kill(); $_.WaitForExit() }
    }
    if (!$SkipBuild) {
        & $msbuild (Join-Path $repo 'NexaPlay\NexaPlay.csproj') /restore /p:Configuration=Debug /p:Platform=x64 /v:minimal /nologo
        if ($LASTEXITCODE -ne 0) { throw 'Build NexaPlay gagal.' }
    }
    if (!(Test-Path -LiteralPath $exe)) { throw 'Build Debug x64 belum tersedia.' }
    if ($UseDevelopmentData) {
        $arguments = @('sharing_server.py', '--db', '.private/dev/steam-sharing.stage1.sqlite3', '--port', "$Port")
    } else {
        $arguments = @('tests/desktop_fixture_server.py', '--source-db', '.private/dev/steam-sharing.stage1.sqlite3', '--port', "$Port", '--manifest', '.private/dev/nexaplay-local.json', '--account-cards', "$AccountCards")
        foreach ($id in $AppId) { if ($id -ne 101) { $arguments += @('--extra-appid', "$id") } }
    }
    $server = Start-Process python -ArgumentList $arguments -WorkingDirectory $web -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $web '.private\dev\native-server.log') -RedirectStandardError (Join-Path $web '.private\dev\native-server.error.log')
    $base = "http://127.0.0.1:$Port"
    $ready = $false
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        if ($server.HasExited) { throw 'Server lokal berhenti. Periksa .private/dev/native-server.error.log.' }
        try { $client = [System.Net.Sockets.TcpClient]::new('127.0.0.1', $Port); $client.Dispose(); $ready = $true; break } catch { Start-Sleep -Milliseconds 250 }
    }
    if (!$ready) { throw 'Server lokal tidak siap.' }
    if ($UseDevelopmentData) {
        $entries = @()
        foreach ($id in $AppId) {
            $game = Invoke-RestMethod "$base/api/app/v1/steam-sharing/$id" -TimeoutSec 10
            $number = 0
            foreach ($access in $game.accesses) { $number++; $entries += @{ appid=$id; access_id=$access.access_id; label="Lokal $number" } }
        }
        if (!$entries.Count) { throw 'Tidak ada akses pada App ID terpilih.' }
        @{ version=1; origin=$base; entries=$entries } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifest -Encoding UTF8
        Write-Host 'Mode database salinan: tombol kode/laporan memakai mekanisme backend yang dikonfigurasi.'
    } else {
        # Readiness can precede the manifest write by one scheduling tick.
        if (!(Test-Path -LiteralPath $manifest)) { throw 'Manifest fixture tidak dibuat.' }
        Write-Host 'Mode fixture: akun/kode tiruan, database sementara; provider dan Telegram tidak dipanggil.'
    }
    $env:NEXAPLAY_SHARING_LOCAL_CONFIG = $manifest
    Write-Host 'Cari "Lokal" pada tab Steam Sharing. Tutup NexaPlay untuk menghentikan server.'
    $app = Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe -Parent) -PassThru
    $app.WaitForExit()
} finally {
    $env:NEXAPLAY_SHARING_LOCAL_CONFIG = $previousConfig
    if ($server -and !$server.HasExited) {
        if (!$UseDevelopmentData) { try { Invoke-RestMethod "http://127.0.0.1:$Port/__fixture__/shutdown" -TimeoutSec 3 | Out-Null; [void]$server.WaitForExit(3000) } catch {} }
        if (!$server.HasExited) { $server.Kill(); $server.WaitForExit() }
    }
}
