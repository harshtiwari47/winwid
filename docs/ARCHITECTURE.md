# Architecture · 0.5

## Rust engine

The x64 Rust cdylib in [engine](../engine/src/lib.rs) exposes C ABI functions to the Windows host. Byte buffers are explicitly sized. Rust owns the result allocations until the host copies and releases them. Only WinWid's internal window and locked bitmap code uses native pointers.

- [graphics.rs](../engine/src/graphics.rs) shares one D3D11 device, immediate context, DXGI factory and DirectComposition device between active layers on the UI thread. Per-widget swap chains and targets are independently released. Weak references let an unused device go away.
- [model.rs](../engine/src/model.rs) parses typed JSON, checks limits, identifiers, widget types and duplicate keys, and migrates previous layouts. The managed serializer reads the engine's canonical output.
- [markup.rs](../engine/src/markup.rs) translates a limited grammar to typed text rows and bounded style data. It has no code evaluation or URL resolution.
- [values.rs](../engine/src/values.rs) expands live values, queries aggregate CPU use, uptime, memory and power and determines refresh periods. The host passes the local wall time and UTC offset.
- [photo.rs](../engine/src/photo.rs) decodes PNG/JPEG with byte and dimension limits, applies orientation and resizes selected pictures. The host receives encoded photo data or premultiplied BGRA pixels.

## Windows host

[Program.cs](../src/Program.cs) owns a tray-driven STA loop and a single-instance activation event. [Manager](../src/Manager.cs) and [Studio](../src/Studio.cs) present the gallery, settings and draft editor. [Widgets.cs](../src/Widgets.cs) manages instance records, local file selection and atomic layout replacement. The version 3 workspace holds up to 20 desktop instances, 80 saved templates and 32 personal categories. The gallery copies designs to the desktop with fresh IDs. The native parser reads versions 1 and 2 with default appearance fields and an empty library. Appearance settings use bounded dimensions, RGB colors and font indexes.

[Desktop.cs](../src/Desktop.cs) matches the process of Explorer's shell window. The raised layout places the widget child below SHELLDLL_DefView and above WorkerW under Progman. The older split layout uses a layered child of the wallpaper WorkerW. A bounded undocumented 0x052C request is attempted only when necessary. The app checks sibling order, performs periodic rediscovery and never moves or destroys Explorer windows.

[Surface.cs](../src/Surface.cs) owns each child HWND. [Composition.cs](../src/Composition.cs) connects the bitmap to the shared Rust presenter. [Faces.cs](../src/Faces.cs), [MoreFaces.cs](../src/MoreFaces.cs) and [ClockFace.cs](../src/ClockFace.cs) draw GDI+ visuals. Static widgets redraw on surface creation or edits. A one-second timer schedules other draws according to the shortest live-value period. Photo bitmaps are cached by content reference.

[PositionDialog](../src/PositionDialog.cs) converts monitor-relative coordinates to physical virtual-desktop bounds. [Editor](../src/Editor.cs) temporarily replaces a click-through child with a widget-sized tool window for dragging. [Placement](../src/Placement.cs) clamps both dimensions independently. Normal desktop operation uses no global mouse hooks.

## Limits

Explorer's hierarchy is undocumented. Mixed-DPI displays, Explorer restarts and GPU device removal require broader testing. The native DLL and app must stay together. Trust depends on the integrity of the installed binaries as well as input validation. No parser or renderer comes with a universal security guarantee.
