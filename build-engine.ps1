$ErrorActionPreference = 'Stop'
$rust = Join-Path $PSScriptRoot 'packages\rust'
if (Test-Path "$rust\cargo\bin\cargo.exe") {
    $env:RUSTUP_HOME = "$rust\rustup"
    $env:CARGO_HOME = "$rust\cargo"
    $env:PATH = "$env:CARGO_HOME\bin;$env:PATH"
}
$toolchain = & rustc -vV
if ($LASTEXITCODE -or !($toolchain -match '^host: x86_64-pc-windows-')) { throw 'Install stable x64 Windows Rust first.' }
if ($toolchain -match '^host: x86_64-pc-windows-gnu') {
    $gnu = Join-Path (& rustc --print sysroot) 'lib\rustlib\x86_64-pc-windows-gnu\bin\self-contained'
    $env:PATH = "$gnu;$env:PATH"
    $env:CARGO_TARGET_X86_64_PC_WINDOWS_GNU_LINKER = 'x86_64-w64-mingw32-gcc.exe'
}
# Keep local usernames and checkout paths out of embedded Rust diagnostics.
$previousFlags = $env:CARGO_ENCODED_RUSTFLAGS
try {
    $cargoHome = if ($env:CARGO_HOME) { $env:CARGO_HOME } else { Join-Path $HOME '.cargo' }
    $flags = if ($previousFlags) { @($previousFlags) } else { @($env:RUSTFLAGS -split ' ' | Where-Object { $_ }) }
    $env:CARGO_ENCODED_RUSTFLAGS = (@($flags) + @(
        "--remap-path-prefix=$PSScriptRoot=winwid",
        "--remap-path-prefix=$cargoHome=cargo"
    )) -join [char]31
    & cargo build --manifest-path engine/Cargo.toml --locked --release
    if ($LASTEXITCODE) { throw 'Rust engine build failed' }
} finally {
    $env:CARGO_ENCODED_RUSTFLAGS = $previousFlags
}
Copy-Item -LiteralPath engine\target\release\winwid_engine.dll -Destination bin\winwid_engine.dll -Force
$platform = ($toolchain | Where-Object { $_ -like 'host: *' }) -replace '^host: ',''
$metadata = & cargo metadata --manifest-path engine/Cargo.toml --locked --offline --filter-platform $platform --format-version 1 | ConvertFrom-Json
if ($LASTEXITCODE) { throw 'Unable to collect Rust dependencies' }
$notices = foreach ($crate in $metadata.packages) {
    if ($crate.name -eq 'winwid_engine') { continue }
    "=== $($crate.name) $($crate.version) | $($crate.license) ==="
    $licenses = Get-ChildItem -LiteralPath (Split-Path $crate.manifest_path) -File |
        Where-Object { $_.Name -match '^(copying|licen[cs]e|notice|unlicense)' }
    foreach ($license in $licenses) { Get-Content -Raw -Encoding UTF8 -LiteralPath $license.FullName }
}
$notices | Set-Content -Encoding UTF8 -LiteralPath 'bin\THIRD-PARTY.txt'
