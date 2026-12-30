param([switch]$UseSignedBuild)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $archive = 'packages\wix.zip'
    $tools = 'packages\wix\tools'
    New-Item -ItemType Directory -Force -Path 'packages' | Out-Null
    if ($UseSignedBuild) {
        $app = 'bin\Still.exe'
        if ((Get-AuthenticodeSignature $app).Status -ne 'Valid') { throw 'Expected a signed build.' }
        if ((Get-AuthenticodeSignature 'bin\still_engine.dll').Status -ne 'Valid') { throw 'Expected a signed engine.' }
    } else {
        New-Item -ItemType Directory -Force -Path 'bin\release' | Out-Null
        & .\build.ps1 -OutputName 'release\Still'
        $app = 'bin\release\Still.exe'
        Copy-Item -LiteralPath 'examples\Daylight.html','bin\THIRD-PARTY.txt' -Destination 'bin\release'
    }
    if ((Get-Item -LiteralPath $app).VersionInfo.FileVersion -ne '0.4.0.0') { throw 'Unexpected app version.' }
    if (!(Test-Path -LiteralPath $archive)) {
        Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/wix/3.14.1/wix.3.14.1.nupkg' -OutFile $archive -UseBasicParsing
    }
    if ((Get-FileHash $archive).Hash -ne '15D50463C73DCE31FBEA5440AC33AF47E92D54D4188166D207E9E39577B8FE0F') {
        throw 'WiX package checksum mismatch'
    }
    if (!(Test-Path "$tools\candle.exe")) { Expand-Archive $archive 'packages\wix' }
    & "$tools\candle.exe" -nologo -arch x64 "-dAppExe=$app" -out bin\Still.wixobj installer\Still.wxs
    if ($LASTEXITCODE) { throw 'WiX compile failed' }
    & "$tools\light.exe" -nologo -sval -spdb -out Still-Setup.msi bin\Still.wixobj
    if ($LASTEXITCODE) { throw 'WiX link failed' }
    Get-Item Still-Setup.msi | Select-Object FullName, Length
} finally { Pop-Location }
