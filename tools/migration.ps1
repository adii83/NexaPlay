param(
    [ValidateSet('Setup', 'Dev', 'BuildDebug', 'BuildRelease', 'PackageProbe', 'PackageMigration', 'SharingProbe', 'DependencyProbe', 'Parity', 'Check')]
    [string]$Action = 'Check'
)
$ErrorActionPreference = 'Stop'
$migrationRoot = Split-Path -Parent $PSScriptRoot
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"

function Invoke-Checked([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program failed (exit $LASTEXITCODE)" }
}

Push-Location (Join-Path $migrationRoot 'desktop')
try {
    switch ($Action) {
        'Setup' {
            Invoke-Checked 'rustup.exe' @('show', 'active-toolchain')
            Invoke-Checked 'npm.cmd' @('ci', '--ignore-scripts')
        }
        'Dev' {
            Invoke-Checked 'cargo.exe' @('build','--locked','-p','nexaplay-helper')
            Invoke-Checked 'npm.cmd' @('run', 'tauri', '--', 'dev')
        }
        'BuildDebug' {
            Invoke-Checked 'cargo.exe' @('build','--locked','-p','nexaplay-helper')
            Invoke-Checked 'npm.cmd' @('run', 'tauri', '--', 'build', '--debug', '--no-bundle')
        }
        'BuildRelease' {
            Invoke-Checked 'cargo.exe' @('build','--locked','--release','-p','nexaplay-helper')
            Invoke-Checked 'npm.cmd' @('run', 'tauri', '--', 'build', '--no-bundle')
        }
        'SharingProbe' {
            Invoke-Checked 'npm.cmd' @('run', 'tauri', '--', 'build', '--debug', '--no-bundle',
                '--features', 'boundary-probe', '--config', 'src-tauri/tauri.boundary.conf.json', '--', '--locked')
        }
        'DependencyProbe' {
            $manifest = Join-Path $migrationRoot 'tools/p01/dependencies/Cargo.toml'
            $output = Join-Path $migrationRoot 'target/p01-dependencies'
            Invoke-Checked 'cargo.exe' @('fmt', '--manifest-path', $manifest, '--', '--check')
            $argsProbe = @('--manifest-path', $manifest, '--target-dir', $output, '--locked')
            Invoke-Checked 'cargo.exe' (@('test') + $argsProbe)
            Invoke-Checked 'cargo.exe' (@('clippy') + $argsProbe + @('--all-targets', '--', '-D', 'warnings'))
        }
        'PackageMigration' {
            Invoke-Checked 'cargo.exe' @('build','--locked','--release','-p','nexaplay-helper')
            $staging = Join-Path $migrationRoot 'target/p12-package'
            New-Item -ItemType Directory -Force -Path $staging | Out-Null
            Copy-Item -LiteralPath (Join-Path $migrationRoot 'target/release/nexaplay-helper.exe') -Destination $staging
            Invoke-Checked 'npm.cmd' @('run','tauri','--','build','--bundles','nsis',
                '--config','src-tauri/tauri.migration.conf.json','--','--locked')
        }
        'PackageProbe' {
            $probe = Join-Path $migrationRoot 'target/p01-package'
            New-Item -ItemType Directory -Force -Path $probe | Out-Null
            Invoke-Checked 'rustc.exe' @('--edition=2024', '--target', 'x86_64-pc-windows-msvc',
                '../tools/p01/package/helper.rs', '-o', (Join-Path $probe 'helper.exe'))
            Invoke-Checked 'npm.cmd' @('run', 'tauri', '--', 'build', '--bundles', 'nsis',
                '--config', 'src-tauri/tauri.package.conf.json', '--', '--locked')
        }
        'Parity' {
            Invoke-Checked 'dotnet.exe' @('build', '../tools/p00/Contracts/NexaPlay.P00.Contracts.csproj', '-c', 'Release')
            Invoke-Checked 'dotnet.exe' @('../tools/p00/Contracts/bin/Release/net8.0/NexaPlay.P00.Contracts.dll', '--verify')
            $packages = @('-p', 'nexaplay-core', '-p', 'nexaplay-runtime', '-p', 'nexaplay-profile')
            Invoke-Checked 'cargo.exe' (@('fmt') + $packages + @('--', '--check'))
            Invoke-Checked 'cargo.exe' (@('test', '--locked') + $packages)
            Invoke-Checked 'cargo.exe' (@('clippy', '--locked', '--all-targets') + $packages + @('--', '-D', 'warnings'))
        }
        'Check' {
            Invoke-Checked 'npm.cmd' @('run', 'build')
            Invoke-Checked 'cargo.exe' @('fmt', '--all', '--', '--check')
            Invoke-Checked 'cargo.exe' @('test', '--workspace', '--all-features', '--locked')
            Invoke-Checked 'cargo.exe' @('clippy', '--workspace', '--all-targets', '--all-features', '--locked', '--', '-D', 'warnings')
        }
    }
}
finally { Pop-Location }
