# Development and verification · 0.4

## Build

Use Windows x64, PowerShell, .NET Framework 4.8 with the Framework64 compiler and stable x64 Rust supporting edition 2024. [build-engine.ps1](build-engine.ps1) uses a local GNU Rust toolchain under packages/rust if present, or the system x64 toolchain. MSVC Rust requires the matching Windows build tools.

Run from the repository root. Close any running portable build to avoid locking the files. Cargo dependencies are pinned by engine/Cargo.lock. WiX 3.14.1 is pinned and checked by package.ps1.

```powershell
.\bundle.ps1
.\bin\Tests.exe
cargo test --manifest-path engine/Cargo.toml --release --locked
cargo clippy --manifest-path engine/Cargo.toml --release --locked --all-targets -- -D warnings
```

The bundle script runs `package.ps1` to build Still.exe and still_engine.dll, generate dependency notices and create Still-Setup.msi. It then embeds that MSI in Still-Setup.exe, checks the embedded copy and writes SHA256SUMS.txt. The portable folder is bin/release. For the basic debug and test executables use build.ps1. See [Signing](SIGNING.md) for the separate signed MSI build flow. Signing the MSI alone leaves the outer EXE unsigned.

## Interactive tests

Use a normal Explorer session. The following tests show temporary windows and use their own test layouts.

```powershell
.\bin\ManagerTest.exe
.\bin\Probe.exe --write
.\bin\Probe.exe --read
```

For a separate pixel-level test run bin/Probe.exe with some blank wallpaper exposed. It checks relative ordering, two rendered colors, a transparent pixel, mouse target and overlap. Exit 6 means the desktop was covered. A hung or restricted Explorer session may prevent attachment.

## Recorded checks

- Windows 11 build 26300, single 1920 × 1080 display. Rust 1.101.0 GNU x64. Rust tests passed and Clippy passed with warnings denied. The managed build also treats warnings as errors.
- Local tests covered all 12 designs, independent geometry, presets, 32 token entries, refresh cadence, HTML restrictions, malformed packages, legacy script preservation, photo round trips and backup-free atomic replacement.
- ManagerTest confirmed five simultaneous desktop surfaces, template rendering, photo height of 320 px at width 360 px, positioning, editing, removal, tray reopening, saved-state reload and a persistently empty desktop.
- Two fresh processes saved and recovered bounds (220, 200), 400 × 200. Short working-set samples were 71.4 and 66.3 MiB. These measurements are not a controlled comparison with the previous release.
- Extracted the unsigned 0.4.0 MSI and verified both shortcuts and all four payload files against the release build. Installation and removal of this version were not performed.

## Remaining checks

Exercise Windows 10, multi-monitor DPI, display removal, Explorer restart, graphics reset, virtual desktops, long-run CPU and GPU use, memory pressure and power. Repeat the pixel-level probe on exposed wallpaper for the new presenter. Run independent security review and parser fuzzing before broad distribution.
