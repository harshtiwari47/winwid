param([switch]$ReuseMsi)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (!$ReuseMsi) { & .\package.ps1 }
    $tools = 'packages\wix\tools'
    $extension = "$tools\WixBalExtension.dll"
    & "$tools\candle.exe" -nologo -ext $extension -out bin\WinWid.Bundle.wixobj installer\Bundle.wxs
    if ($LASTEXITCODE) { throw 'Bundle compilation failed' }
    & "$tools\light.exe" -nologo -sval -spdb -ext $extension -out dist\WinWid-Setup.exe bin\WinWid.Bundle.wixobj
    if ($LASTEXITCODE) { throw 'Bundle link failed' }

    # Check the embedded installer without installing or modifying a user's copy.
    $verify = Join-Path 'bin' ('verify-' + [guid]::NewGuid().ToString('N'))
    & "$tools\dark.exe" -nologo -x $verify dist\WinWid-Setup.exe
    if ($LASTEXITCODE) { throw 'Bundle extraction failed' }
    $msi = Join-Path $verify 'AttachedContainer\WinWid-Setup.msi'
    if ((Get-FileHash $msi).Hash -ne (Get-FileHash 'dist\WinWid-Setup.msi').Hash) {
        throw 'The embedded MSI did not match the build.'
    }
    $hash = (Get-FileHash -Algorithm SHA256 'dist\WinWid-Setup.exe').Hash.ToLowerInvariant()
    "$hash  WinWid-Setup.exe" | Set-Content -Encoding ASCII dist\SHA256SUMS.txt
    Get-Item dist\WinWid-Setup.exe, dist\SHA256SUMS.txt | Select-Object FullName, Length
} finally { Pop-Location }
