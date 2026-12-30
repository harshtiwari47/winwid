param([string]$OutputName = "Still")
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    New-Item -ItemType Directory -Force -Path bin | Out-Null
    & .\build-engine.ps1
    $flags = @('/nologo', '/warnaserror+', '/codepage:65001', '/optimize+', '/platform:x64', '/win32manifest:app.manifest',
        '/r:System.Runtime.Serialization.dll')
    & $compiler @flags /out:bin\Probe.exe /main:Still.Probe src\*.cs tests\Probe.cs
    if ($LASTEXITCODE) { throw 'Probe build failed' }
    & $compiler @flags /out:bin\Tests.exe /main:Still.Tests src\*.cs tests\Tests.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & $compiler @flags /out:bin\ManagerTest.exe /main:Still.ManagerTest src\*.cs tests\ManagerTest.cs
    if ($LASTEXITCODE) { throw 'Manager test build failed' }
    & $compiler @flags /target:winexe /win32icon:installer\Still.ico "/out:bin\$OutputName.exe" src\*.cs
    if ($LASTEXITCODE) { throw 'Still build failed' }
    $destination = Split-Path -Parent "bin\$OutputName.exe"
    if ($destination -ne 'bin') { Copy-Item -LiteralPath bin\still_engine.dll -Destination $destination -Force }
} finally {
    Pop-Location
}
