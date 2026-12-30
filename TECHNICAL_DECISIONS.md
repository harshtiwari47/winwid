# Technical decisions

## 0.4 · Rust engine and bounded templates

Keep WinForms and the verified shell discovery logic. Move the performance-sensitive composition device and image processing into Rust, together with schema validation, native template parsing and live values. The trade-off is a managed/native boundary and two build toolchains. This removes per-widget device initialization and screenshot polling. A controlled performance comparison remains outstanding.

Replace WebView2 with a restricted template renderer. Data becomes typed text and style values without passing through a browser. Old JavaScript widgets are paused. See [OWASP's guidance on output contexts](https://cheatsheetseries.owasp.org/cheatsheets/Cross_Site_Scripting_Prevention_Cheat_Sheet.html) and [image decoding limits](https://docs.rs/image/latest/image/struct.Limits.html). Allocation limits are best effort, so the decoder also checks dimensions, encoded length and decoded bytes.

The entries below describe earlier versions.

## Widget manager 0.2

Retain the tested native child-window presenter. WebView2 is loaded for HTML widgets and produces bitmap previews at approximately 1 Hz. This lets the manager reuse the same desktop composition path for native and web content. It introduces browser memory and capture costs and limits interaction. The web renderer follows [Microsoft's WebView2 security guidance](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/security) by disabling native host objects and messaging and restricting navigation. A full adversarial review is outstanding.

## Prove shell composition before adopting a UI stack

The initial directory contained no project files, dependencies or Git metadata. The machine had Node, WebView2 and the .NET Framework x64 compiler. A Rust toolchain and dotnet SDK were unavailable on PATH. Using C# with Win32 interop lets the prototype test HWND ownership, composition and editing without an installer or downloads. The cost is manual COM bindings and a Windows-only host. If retained, move to SDK-generated bindings and a maintained .NET toolchain before scaling up.

| Candidate | Assessment |
| --- | --- |
| Tauri 2 and Rust | Worth a small follow-up for a typed native core and management shell. It still needs custom shell attachment and composition. Compare a Rust windows-rs presenter against the same probe before considering a port. |
| React and TypeScript | Good fit for a gallery, schema-driven forms and SDK types. A browser runtime and build pipeline add little to this one clock. |
| WebView2 | Candidate for HTML widgets. Prototype composition-controller hosting, focus and isolation separately. Never load untrusted packages into a privileged management view. |
| SQLite | Use once layouts, migrations and transactions span widgets. One replaceable record suffices now. |
| Tailwind CSS | Evaluate for management UI once there are multiple screens. Keep theme tokens independent of the CSS toolchain. |

## Find windows by relationship

The machine reported build 26300. Progman carried WS_EX_NOREDIRECTIONBITMAP, with a layered SHELLDLL_DefView and initially no WorkerW child. Numerous unrelated top-level WorkerW handles existed. We check the owner process, hierarchy and placement. The [Lively compatibility discussion](https://github.com/lively-community/lively/issues/2074) describes the raised icon layer and its divergence from the older split layout. Microsoft does not guarantee this hierarchy.

Create a child directly. [Microsoft's SetParent documentation](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setparent) details style and DPI complications during reparenting. The manifest requests per-monitor awareness. Direct child creation still needs mixed-DPI testing.

## Test pixels as well as handles

The initial [UpdateLayeredWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-updatelayeredwindow) prototype passed window order checks but exposed wallpaper pixels stayed unchanged. Several runs were also obscured by other windows. [Dyn's build 26300 findings](https://github.com/Offblink/Dyn#原理) and [FeatherWall's engineering notes](https://github.com/RitvikDayal/featherwall/blob/main/docs/architecture.md) motivated a DirectComposition test.

The raised branch now presents a [composition swap chain](https://learn.microsoft.com/en-us/windows/win32/api/dxgi1_2/nf-dxgi1_2-idxgifactory2-createswapchainforcomposition) using an explicit alpha mode. It passed the live pixel test. It costs a graphics device and buffers. The [Windows SDK interface declarations](https://github.com/microsoft/win32metadata/blob/main/generation/WinSDK/RecompiledIdlHeaders/um/dcomp.h) define the COM method order. Keep this interop isolated. The editor uses a normal layered tool window, where the [Windows layered window model](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features#layered-windows) suffices.

## Use explicit editing

An icon view in front of the widget makes ordinary widget hit testing unreliable. A tray command opens a local interactive preview. This keeps desktop input intact outside editing. Future interactive widgets need a deliberate focus model and accessibility testing before adopting direct desktop input.
