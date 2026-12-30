param([switch]$ReuseMsi)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (!$ReuseMsi) { & .\package.ps1 }
    $tools = 'packages\wix\tools'
    $extension = "$tools\WixBalExtension.dll"
    & "$tools\candle.exe" -nologo -ext $extension -out bin\Still.Bundle.wixobj installer\Bundle.wxs
    if ($LASTEXITCODE) { throw 'Bundle compilation failed' }
    & "$tools\light.exe" -nologo -sval -spdb -ext $extension -out Still-Setup.exe bin\Still.Bundle.wixobj
    if ($LASTEXITCODE) { throw 'Bundle link failed' }

    # Check the embedded installer without installing or modifying a user's copy.
    $verify = Join-Path 'bin' ('verify-' + [guid]::NewGuid().ToString('N'))
    & "$tools\dark.exe" -nologo -x $verify Still-Setup.exe
    if ($LASTEXITCODE) { throw 'Bundle extraction failed' }
    $msi = Join-Path $verify 'AttachedContainer\Still-Setup.msi'
    if ((Get-FileHash $msi).Hash -ne (Get-FileHash 'Still-Setup.msi').Hash) {
        throw 'The embedded MSI did not match the build.'
    }
    $hash = (Get-FileHash -Algorithm SHA256 'Still-Setup.exe').Hash.ToLowerInvariant()
    "$hash  Still-Setup.exe" | Set-Content -Encoding ASCII SHA256SUMS.txt
    Get-Item Still-Setup.exe, SHA256SUMS.txt | Select-Object FullName, Length
} finally { Pop-Location }
