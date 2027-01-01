# WinWid

Arrange live clocks, photos, notes and system monitors on your Windows desktop. Start with one of 53 designs, customize it, then save it in a personal category or place it directly on a monitor.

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
| Default | Digital and analog clocks, world clock, calendar, week, note, photo, countdown, daily greeting, day and year progress, Counter, music, hydration, stopwatch, Pomodoro, photo galleries, pet meal log and temperature target |
| Minimalistic | Quiet hours, Date stamp, Daylight and System line |
| System | CPU usage with uptime, RAM usage and battery status |
| Midnight | After hours, Night flights and Moonlit date |
| Sorbet | Peach week, Sunrise and Mint greeting |
| Neon | Electric pulse, Laser year and Signal |
| Personal categories | Saved designs with your choice of ten label icons |

Select a preview to edit it, or use **+** to add a design. With the gallery focused, use the arrow keys to navigate and Enter to activate a selection. Under **On desktop**, select a preview to edit, the monitor icon to move, or **•••** to duplicate, export or remove a widget.

## Interactive widgets

- Use **−**, **Reset** and **+** on Counter or Water tracker. WinWid remembers your count. Water tracker counts up to eight glasses and resets manually.
- **Now playing**, **Vinyl club**, **Soundwave** and **Cover player** use the current Windows media session. Long track and artist names scroll automatically. Controls, progress and album covers depend on what your player provides.
- **Meal tracker** records the last feeding time. Edit the widget name to show your pet’s name, then press **Log meal** after feeding.
- **Room dial** lets you set a temperature target with **−** and **+**. Tap the center button to switch units. It has no connection to a thermostat or sensor.
- **Stopwatch**, **Track day** and **Split time** support Start, Pause, Lap and Reset. Lap records the latest split. Timers reopen paused after you quit.
- Open any Pomodoro preview to set focus and break durations and the number of sessions. **Focus matrix** and **Ember focus** start with four 25-minute sessions, 5-minute short breaks and a 15-minute final break. **Skip** advances to the next phase. Editing the durations resets the timer.
- **Sticky note** treats each line as a separate item. Select **+** to add an item or click a row to edit, complete or delete it. The window lists all items, including those that don't fit on the widget.
- These controls also work from **On desktop** in the manager, on the preview or in its **•••** menu.

## Rotating photos

Open **Photo reel**, **Instant prints**, **Side by side**, **Memory Lane** or **Midnight prints**. Choose **Manage photos** → **Add photos**. Use Ctrl or Shift for a batch, repeat for other folders, or drop files from Explorer. Arrange 2–10 PNG or JPEG images, select **Use photos**, then set the interval to 5–86,400 seconds. The **Import** button also accepts several pictures together. Exports and backups contain embedded copies.

![New player, galleries, timers, clocks, target dial and feeding tracker](docs/showcase.png)

![Widget designs with sample data](docs/variants.png)

## Settings and backups

Open **Settings** in the header for privacy information, the installed version and **Export workspace**. A `.winwid-backup` file includes layout, personal categories, saved designs, notes and photos. Store it privately. **Restore backup** asks before replacing your workspace and saves a copy of the previous workspace under `%LOCALAPPDATA%\WinWid\Data\Backups`.

## Create a collection

1. Choose **New category** above the collection strip. Give it a name such as *Focus* and choose its icon.
2. Select **Create widget** or open a gallery preview. Customize the text, local photo or [restricted HTML/CSS template](docs/WIDGET_SDK.md). Use **Insert live value** for 34 placeholders including `{cpu}`, `{uptime}` and `{time}`.
3. Adjust the size, text style, colors and border in the live preview. WinWid uses Segoe UI throughout. Set **Opacity** from 0 to 100% and choose **Solid**, **Gradient** with an end color, or **Glass** for a translucent highlight. Glass does not blur the desktop. Enter a corner radius directly to override the automatic value. Choose **Auto** to restore it, or type **0** for square corners. Set the border to **0** for a borderless photo.
4. Choose **Save to category** and select *Focus*. Click **+** on that saved design to add an independent desktop copy. To skip the library, use **Add to desktop** directly.

Your categories appear alongside the built-in collections. If they don't fit, choose **More** and search by name. The selected category stays visible when you resize the window. Use **•••** beside a personal category's name to change the icon, rename it or delete it. Removing a saved design leaves desktop copies in place. A workspace holds up to 128 personal categories, 160 saved designs and 20 desktop widgets, within 64 MiB.

![WinWid editor showing font, colors, border and radius controls](docs/customize.png)

## Position and share

- Set width from 240 to 960 px and height from 100 to 960 px, subject to available screen space. Pick a monitor, enter X/Y offsets, use a preset or drag in the preview.
- In **Drag on desktop**, use the corners or arrow keys. Ctrl with left/right changes width and Ctrl with up/down changes height. Shift increases the step. Enter saves and Esc cancels.
- Import `.winwid`, legacy `.still`, supported HTML, PNG or JPEG files. Exported widgets include text and embedded photos. Review them before sharing.

## Project

WinWid uses a Rust engine and a C# Windows Forms host. See [Build and test](docs/DEVELOPMENT.md), [Architecture](docs/ARCHITECTURE.md) and [Contributing](CONTRIBUTING.md).

[MIT license](LICENSE) · Third-party notices are bundled with the app.
