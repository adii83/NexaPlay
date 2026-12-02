param([string]$WebProject='E:\MyProjectt\steam-sharing')
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
$source=Join-Path $WebProject 'sharing-site'
if(!(Test-Path -LiteralPath (Join-Path $source 'desktop-v1/game.html'))){throw 'Renderer Steam Sharing tidak ditemukan.'}
$target=Join-Path $repo 'NexaPlay/Assets/Web/steam-sharing'
$desktop=Join-Path $target 'app/v1/assets'
$images=Join-Path $target 'steam-sharing/assets'
New-Item -ItemType Directory -Path $desktop,$images -Force | Out-Null
$files=@('game.html','desktop.css','desktop.js','account-ui.js','nexaplay-logo.png','font-inter-latin.woff2','font-space-grotesk-latin.woff2')
foreach($name in $files){Copy-Item -LiteralPath (Join-Path $source ('desktop-v1/'+$name)) -Destination (Join-Path $desktop $name)}
Get-ChildItem -LiteralPath (Join-Path $source 'assets') -File | Where-Object {$_.Extension -in @('.png','.jpg','.jpeg','.webp','.svg')} | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $images $_.Name)
}
$manifest=@($files | ForEach-Object { @{file=('app/v1/assets/'+$_);sha256=(Get-FileHash -LiteralPath (Join-Path $desktop $_) -Algorithm SHA256).Hash.ToLowerInvariant()} })
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $target 'asset-manifest.json') -Encoding UTF8
Write-Output 'Renderer dan ikon Steam Sharing disamakan dengan sumber web lokal.'
