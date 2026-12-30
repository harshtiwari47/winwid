# WinWid

Arrange live clocks, photos, notes and system monitors on your Windows desktop. Start with one of 18 designs, customize it, then save it in a personal category or place it directly on a monitor.

**[Download WinWid for Windows x64](https://github.com/harshtiwari47/winwid/releases/latest/download/WinWid-Setup.exe)** · [Releases and checksums](https://github.com/harshtiwari47/winwid/releases/latest) · [Widget guide](docs/WIDGET_SDK.md)

![WinWid gallery with categories and live widget previews](docs/gallery.png)

## Install or upgrade

Use Windows 10 or 11 x64 with .NET Framework 4.8. The installer includes the Rust engine and installs for the current user. This release is unsigned. Windows may display an unknown publisher warning. See [Signing](docs/SIGNING.md).

1. If WinWid or its predecessor Still is running, quit it from the system tray. Closing the manager keeps widgets running.
2. Run **WinWid-Setup.exe** and choose **Install**, then **Launch**. You can also open **WinWid** from Start or the desktop shortcut. The executable is at `%LOCALAPPDATA%\WinWid\WinWid.exe`.
3. On first launch WinWid looks for a previous Still layout and copies it into `%LOCALAPPDATA%\WinWid\Data\widgets.json`. It leaves the old layout alone. Older script widgets remain paused.

## Explore the gallery

| Collection | Designs |
| --- | --- |
| Default | Digital and analog clocks, world clock, calendar, week, note, photo, countdown, daily greeting, day and year progress |
| Minimalistic | Quiet hours, Date stamp, Daylight and System line |
| System | CPU usage with uptime, RAM usage and battery status |
| My categories | Your own saved designs, organized by name |

Select a preview to edit it, or use **+** to add a design. Under **On desktop**, select a preview to edit, **Position** to move, or **•••** to duplicate, export or remove a widget.

## Create a collection

1. Choose **New category** in the sidebar. Give it a name such as *Focus*.
2. Select **Create widget** or open a gallery preview. Customize the text, local photo or [restricted HTML/CSS template](docs/WIDGET_SDK.md). Use **Insert live value** for 34 placeholders including `{cpu}`, `{uptime}` and `{time}`.
3. Adjust the size, font, colors and border in the live preview. Turn off **Auto radius** to set a corner radius in pixels.
4. Choose **Save to category** and select *Focus*. Click **+** on that saved design to add an independent desktop copy. To skip the library, use **Add to desktop** directly.

Use **•••** beside a category name to rename or delete it. Removing a saved design leaves desktop copies in place. A workspace holds up to 32 personal categories, 80 saved designs and 20 desktop widgets, within 64 MiB.

![WinWid editor showing font, colors, border and radius controls](docs/customize.png)

## Position and share

- Set width from 240 to 960 px and height from 100 to 960 px, subject to available screen space. Pick a monitor, enter X/Y offsets, use a preset or drag in the preview.
- In **Drag on desktop**, use the corners or arrow keys. Ctrl with left/right changes width and Ctrl with up/down changes height. Shift increases the step. Enter saves and Esc cancels.
- Import `.winwid`, legacy `.still`, supported HTML, PNG or JPEG files. Exported widgets include text and embedded photos. Review them before sharing.

## Project

WinWid uses a Rust engine and a C# Windows Forms host. See [Build and test](docs/DEVELOPMENT.md), [Architecture](docs/ARCHITECTURE.md) and [Contributing](CONTRIBUTING.md).

[MIT license](LICENSE) · Third-party notices are bundled with the app.
