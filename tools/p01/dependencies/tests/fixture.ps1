# In-memory .NET reference vectors. No machine keys, real accounts or certificate-store writes.
param([ValidateSet('store','tls')][string]$Case)
$ErrorActionPreference = 'Stop'
$utf8 = [Text.Encoding]::UTF8
if ($Case -eq 'store') {
    $secret = [Guid]::NewGuid().ToString()
    $json = '{"fixture":"NexaPlay ✓","version":1}'
    $plain = $utf8.GetBytes($json)
    $aes = [Security.Cryptography.Aes]::Create()
    try {
        $aes.Key = [Security.Cryptography.SHA256]::HashData($utf8.GetBytes($secret))
        $aes.GenerateIV()
        $cipher = $aes.CreateEncryptor().TransformFinalBlock($plain, 0, $plain.Length)
        @{
            input = $secret
            encoded = [Convert]::ToBase64String([byte[]]($aes.IV + $cipher))
            device = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
                $utf8.GetBytes('cpu-test|missing_mb|id-test'))).ToLowerInvariant()
        } | ConvertTo-Json -Compress
    } finally { $aes.Dispose() }
} else {
    $rsa = [Security.Cryptography.RSA]::Create(2048)
    try {
        $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new(
            'CN=localhost', $rsa, [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $san = [Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
        $san.AddDnsName('localhost')
        $request.CertificateExtensions.Add($san.Build())
        $now = [DateTimeOffset]::UtcNow
        $cert = $request.CreateSelfSigned($now.AddMinutes(-5),$now.AddHours(1))
        try {
            @{cert=$cert.ExportCertificatePem();key=$rsa.ExportPkcs8PrivateKeyPem()} | ConvertTo-Json -Compress
        } finally { $cert.Dispose() }
    } finally { $rsa.Dispose() }
}
