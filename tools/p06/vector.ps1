# Synthetic .NET compatibility vector only. Production always generates a new IV.
$ErrorActionPreference = 'Stop'
$utf = [Text.UTF8Encoding]::new($false)
$sha = [Security.Cryptography.SHA256]::Create()
$aes = [Security.Cryptography.Aes]::Create()
try {
    $device = [BitConverter]::ToString($sha.ComputeHash($utf.GetBytes('CPU-06|missing_mb|UUID-06'))).Replace('-','').ToLowerInvariant()
    $record = [ordered]@{license_key='NXP-TEST-TEST-TEST-TEST';device_id=$device;plan='premium';activated_at='2026-12-29T00:00:00.0000000Z'}
    $bytes = $utf.GetBytes(($record | ConvertTo-Json -Compress))
    $aes.Key = $sha.ComputeHash($utf.GetBytes('synthetic-only-06'))
    $aes.IV = [byte[]](0..15)
    $enc = $aes.CreateEncryptor()
    $cipher = $enc.TransformFinalBlock($bytes,0,$bytes.Length)
    $vector = [ordered]@{device=$device;encoded=[Convert]::ToBase64String([byte[]]($aes.IV+$cipher))}
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'vector.json'),($vector | ConvertTo-Json -Compress) + "`n",$utf)
} finally {
    $aes.Dispose()
    $sha.Dispose()
}
