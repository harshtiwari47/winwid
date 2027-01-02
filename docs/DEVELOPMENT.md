# Development and verification

## Build

Use Windows x64, PowerShell, .NET Framework 4.8 with the Framework64 compiler and stable x64 Rust supporting edition 2024. [build-engine.ps1](../build-engine.ps1) uses a local GNU Rust toolchain under packages/rust if present, or the system x64 toolchain. MSVC Rust requires the matching Windows build tools.

Run from the repository root. Close any running portable build to avoid locking the files. Cargo dependencies are pinned by engine/Cargo.lock. WiX 3.14.1 is pinned and checked by package.ps1.

```powershell
.\bundle.ps1
.\bin\Tests.exe
cargo test --manifest-path engine/Cargo.toml --release --locked
cargo clippy --manifest-path engine/Cargo.toml --release --locked --all-targets -- -D warnings
```

The bundle script runs `package.ps1` to build WinWid.exe and winwid_engine.dll, generate dependency notices and create dist/WinWid-Setup.msi. It then embeds that MSI in dist/WinWid-Setup.exe, checks the embedded copy and writes dist/SHA256SUMS.txt. The portable folder is bin/release. For the basic debug and test executables use build.ps1. See [Signing](SIGNING.md) for the separate signed MSI build flow. Signing the MSI alone leaves the outer EXE unsigned.

## Security and performance checks

Run `bin\Tests.exe` for private directory permissions, interrupted and locked writes, pin recovery, native digest mismatches, bounded inputs, layout and rendering tests. To exercise the junction check, set `WINWID_TEST_JUNCTION` to the absolute path of an existing test junction before running the suite. The check opens the path without writing through it. Use `bin\Tests.exe --check-github` for an opt-in live release query.

Run `bin\Bench.exe` with the same screen configuration for each comparison. It warms each operation and reports the median of five batches. The following measurements were made on one Windows desktop with a 1920 × 1020 working area. Each baseline was recorded before changing the corresponding operation.

| Work per batch | Before | v0.24.0 |
| --- | ---: | ---: |
| Find space among 19 widgets, 20 times | 93.65 ms | 37.93 ms |
| Lay out a row in a 40-item note, 2,000 times | 14.56 ms | 0.13 ms |
| Validate a built-in sticker package, 5 times | 183.08 ms | 0.48 ms |
| Render a CPU meter, 60 frames | 101.20 ms | 94.63 ms |
| Render a clock, 60 frames | 100.05 ms | 92.45 ms |

The first three operations skip unnecessary work. Placement stops evaluating a candidate as soon as it cannot improve the result. Notes reuse rows until their content changes. Bundled sticker IDs are checked against a fixed list. Uploaded photos still undergo full decoding. Frame timings varied between runs, so the last two rows are controls. These measurements do not establish a whole-app CPU percentage or long-term memory savings.

## Interactive tests

Use a normal Explorer session. The following tests show temporary windows and use their own test layouts.

```powershell
.\bin\ManagerTest.exe
.\bin\ManagerTest.exe --scroll
.\bin\Probe.exe --write
.\bin\Probe.exe --read
```

The scroll benchmark runs three trips from the first row to the last and back. Each trip forces 80 synchronous redraws. Compare runs at the same window size and display scale. These timings measure application work, excluding monitor refresh and input latency.

For a separate pixel-level test run bin/Probe.exe with some blank wallpaper exposed. It checks relative ordering, two rendered colors, a transparent pixel, mouse target and overlap. Exit 6 means the desktop was covered. A hung or restricted Explorer session may prevent attachment.
