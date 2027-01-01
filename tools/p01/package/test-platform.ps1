param([string]$MakeNsis = (Join-Path $env:LOCALAPPDATA 'tauri/NSIS-3.13/makensis.exe'))
$ErrorActionPreference = 'Stop'
$output = Join-Path $PSScriptRoot '../../../target/p01-package'
New-Item -ItemType Directory -Force -Path $output | Out-Null
& $MakeNsis '/V2' (Join-Path $PSScriptRoot 'platform-test.nsi')
if ($LASTEXITCODE) { throw 'NSIS test compile failed' }
$cases = [ordered]@{
    minimum = 0
    old = 72
    x86 = 71
    arm64 = 71
    missing = 73
    'empty-version' = 73
    host = 0
}
foreach ($test in $cases.GetEnumerator()) {
    $proc = Start-Process -FilePath (Join-Path $output 'platform-test.exe') `
        -ArgumentList $test.Key -Wait -PassThru -WindowStyle Hidden
    if ($proc.ExitCode -ne $test.Value) { throw "$($test.Key) returned $($proc.ExitCode), expected $($test.Value)" }
    [pscustomobject]@{ Case = $test.Key; ExitCode = $proc.ExitCode }
}
