# Still Widget Manager

Add clocks, calendars, photos and custom widgets to your Windows desktop. Choose from 12 built-in designs or create your own using 32 live values.

**[Download Still-Setup.exe for Windows x64](https://github.com/harshtiwari47/winwid/releases/latest/download/Still-Setup.exe)** · [Release notes and SHA-256](https://github.com/harshtiwari47/winwid/releases/latest) · [Widget guide](WIDGET_SDK.md)

## Install or update

Requires 64-bit Windows 10 or 11 with .NET Framework 4.8. This release is unsigned, so Windows may show an unknown publisher warning. See [Signing](SIGNING.md).

1. If Still is already running, choose **Quit** in the system tray. Closing the manager keeps it running. Back up `%LOCALAPPDATA%\Still\widgets.json` if you plan to roll back.
2. Run **Still-Setup.exe** and choose **Install**. The installer includes the Rust engine and installs for your Windows account.
3. Choose **Launch** when setup finishes. You can reopen **Still Widget Manager** from Start or the desktop shortcut. The installed app is at `%LOCALAPPDATA%\Still Widgets\Still.exe`.

Still reads the older layout and fills in missing heights. Script-based widgets stay saved but paused. You can edit them into [supported templates](WIDGET_SDK.md). A save writes the new layout format, which earlier versions cannot read. Personal layouts remain separate from program files. Portable use requires Still.exe and still_engine.dll in the same directory.

![Widget gallery](docs/gallery.png)

## Create and place widgets

- Select **+** in the gallery to add a design. Select its preview to set dimensions before adding it.
- To make an image widget, choose **Create widget → Photo frame → Choose image**. Pick a local PNG or JPEG. **Fill & crop** covers the frame. **Fit inside** keeps the whole photo visible. Still saves a scaled copy with your layout. An exported photo widget includes that copy.
- In **Text & live values** or **HTML / CSS template**, choose **Insert live value** to insert a placeholder at the cursor. Templates support a restricted, native display language. There is no JavaScript execution.
- Open **On desktop** and select a widget preview to edit its width and height independently. Width ranges from 240 to 960 px, height from 100 to 960 px, subject to available screen space.
- Use **Position** for exact X/Y coordinates, a monitor selector, a draggable preview and nine presets. **Drag on desktop** enables corner resizing. Arrow keys move. Ctrl with left/right changes width and Ctrl with up/down changes height. Shift increases the step. Enter saves and Esc cancels.
- Use **•••** to duplicate, export or remove a widget. Import accepts .still, supported .html/.htm templates and local PNG/JPEG images. There are up to 20 instances per workspace.

![Widget editor](docs/studio.png)

![More gallery widgets](docs/gallery-more.png)

## Project

The Rust engine owns DirectComposition, native data validation, image conversion and live values. The C# Windows host owns Explorer attachment, input, UI and GDI+ drawing. See [Development](DEVELOPMENT.md), [Architecture](ARCHITECTURE.md), [Technical decisions](TECHNICAL_DECISIONS.md) and [Roadmap](ROADMAP.md).
