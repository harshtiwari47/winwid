param([switch]$UseSignedBuild)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $archive = 'packages\wix.zip'
    $tools = 'packages\wix\tools'
    New-Item -ItemType Directory -Force -Path 'packages' | Out-Null
    New-Item -ItemType Directory -Force -Path 'dist' | Out-Null
    if ($UseSignedBuild) {
        $app = 'bin\WinWid.exe'
        if ((Get-AuthenticodeSignature $app).Status -ne 'Valid') { throw 'Expected a signed build.' }
        if ((Get-AuthenticodeSignature 'bin\winwid_engine.dll').Status -ne 'Valid') { throw 'Expected a signed engine.' }
    } else {
        New-Item -ItemType Directory -Force -Path 'bin\release' | Out-Null
        & .\build.ps1 -OutputName 'release\WinWid'
        $app = 'bin\release\WinWid.exe'
        Copy-Item -LiteralPath 'examples\Daylight.html','bin\THIRD-PARTY.txt','LICENSE' -Destination 'bin\release'
    }
    if ((Get-Item -LiteralPath $app).VersionInfo.FileVersion -ne '0.14.0.0') { throw 'Unexpected app version.' }
    if (!(Test-Path -LiteralPath $archive)) {
        Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/wix/3.14.1/wix.3.14.1.nupkg' -OutFile $archive -UseBasicParsing
    }
    if ((Get-FileHash $archive).Hash -ne '15D50463C73DCE31FBEA5440AC33AF47E92D54D4188166D207E9E39577B8FE0F') {
        throw 'WiX package checksum mismatch'
    }
    if (!(Test-Path "$tools\candle.exe")) { Expand-Archive $archive 'packages\wix' }
    & "$tools\candle.exe" -nologo -arch x64 "-dAppExe=$app" -out bin\WinWid.wixobj installer\WinWid.wxs
    if ($LASTEXITCODE) { throw 'WiX compile failed' }
    & "$tools\light.exe" -nologo -sval -spdb -out dist\WinWid-Setup.msi bin\WinWid.wixobj
    if ($LASTEXITCODE) { throw 'WiX link failed' }
    Get-Item dist\WinWid-Setup.msi | Select-Object FullName, Length
} finally { Pop-Location }
