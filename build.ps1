param([string]$OutputName = "WinWid",[switch]$UseSignedEngine)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    New-Item -ItemType Directory -Force -Path bin | Out-Null
    if (!$UseSignedEngine) { & .\build-engine.ps1 }
    elseif ((Get-AuthenticodeSignature 'bin\winwid_engine.dll').Status -ne 'Valid') {throw 'Expected signed engine'}
    (Get-FileHash -Algorithm SHA256 -LiteralPath 'bin\winwid_engine.dll').Hash | Set-Content -Encoding Ascii bin\engine.sha256
    $flags = @('/nologo', '/warnaserror+', '/codepage:65001', '/optimize+', '/platform:x64', '/win32manifest:app.manifest',
        '/r:System.Runtime.Serialization.dll', '/r:Accessibility.dll', '/resource:bin\engine.sha256,WinWid.engine.sha256', '/resource:assets\icons.svg,WinWid.icons.svg',
        '/resource:assets\tide.gif,WinWid.tide.gif',
        '/resource:assets\orbit.gif,WinWid.orbit.gif',
        '/resource:assets\bloom.gif,WinWid.bloom.gif',
        '/resource:assets\fireflies.gif,WinWid.fireflies.gif')
    & $compiler @flags /out:bin\Bench.exe /main:WinWid.Bench src\*.cs tests\Bench.cs
    if ($LASTEXITCODE) { throw 'Benchmark build failed' }
    & $compiler @flags /out:bin\Probe.exe /main:WinWid.Probe src\*.cs tests\Probe.cs
    if ($LASTEXITCODE) { throw 'Probe build failed' }
    & $compiler @flags /out:bin\Tests.exe /main:WinWid.Tests src\*.cs tests\Tests.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & $compiler @flags /win32icon:installer\WinWid.ico /out:bin\ManagerTest.exe /main:WinWid.ManagerTest src\*.cs tests\ManagerTest.cs
    if ($LASTEXITCODE) { throw 'Manager test build failed' }
    & $compiler @flags /target:winexe /win32icon:installer\WinWid.ico "/out:bin\$OutputName.exe" src\*.cs
    if ($LASTEXITCODE) { throw 'WinWid build failed' }
    $destination = Split-Path -Parent "bin\$OutputName.exe"
    if ($destination -ne 'bin') { Copy-Item -LiteralPath bin\winwid_engine.dll -Destination $destination -Force }
} finally {
    Pop-Location
}
