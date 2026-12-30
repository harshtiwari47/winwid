# Run from a Windows SDK Developer PowerShell with a public code-signing certificate in CurrentUser\My.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$Thumbprint,
    [Parameter(Mandatory)][ValidatePattern('^https?://')][string]$TimestampServer
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $certificate = Get-Item -LiteralPath "Cert:\CurrentUser\My\$Thumbprint" -ErrorAction Stop
    if (!$certificate.HasPrivateKey -or $certificate.NotAfter -le (Get-Date) -or
        $certificate.NotBefore -gt (Get-Date) -or $certificate.Subject -eq $certificate.Issuer) {
        throw 'Select a valid CA-issued signing certificate with its private key available.'
    }
    $signTool = (Get-Command signtool.exe -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
    function Set-StillReleaseSignature([string]$Path) {
        & $signTool sign /sha1 $Thumbprint /fd SHA256 /tr $TimestampServer /td SHA256 /d 'Still Widget Manager' $Path
        if ($LASTEXITCODE) { throw "SignTool could not sign $Path" }
        & $signTool verify /pa /tw /v $Path
        if ($LASTEXITCODE) { throw "Signature or timestamp verification failed for $Path" }
        $check = Get-AuthenticodeSignature -FilePath $Path
        if ($check.Status -ne 'Valid' -or $check.SignerCertificate.Thumbprint -ne $Thumbprint -or
            !$check.TimeStamperCertificate) { throw "Unexpected signing identity or missing timestamp on $Path" }
    }
    & .\build.ps1
    Set-StillReleaseSignature '.\bin\still_engine.dll'
    Set-StillReleaseSignature '.\bin\Still.exe'
    & .\package.ps1 -UseSignedBuild
    Set-StillReleaseSignature '.\Still-Setup.msi'
    Get-FileHash .\Still-Setup.msi -Algorithm SHA256
} finally { Pop-Location }
