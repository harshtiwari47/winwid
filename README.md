# WinWid

**Pick up where you left off when you sign in.** Keep today's checklist beside a focus timer, open project files from a desktop folder, and pause music without switching windows. Arrange everything across your monitors once. WinWid restores your layout at the next sign-in.

**[Download WinWid for Windows x64](https://github.com/harshtiwari47/winwid/releases/latest/download/WinWid-Setup.exe)** · [Releases and checksums](https://github.com/harshtiwari47/winwid/releases/latest) · [Widget guide](docs/WIDGET_SDK.md)

![WinWid gallery with categories and live widget previews](docs/gallery.png)

## Try a workspace

- **For a study session**, add Sticky note and Focus matrix. Put your reading list on the left and start a 25-minute timer.
- **For a project**, drop local files into a Glass folder. Hover to find them again. The originals stay in place.
- **For your own look**, add a transparent PNG, a live date in glass lettering or an animated wallpaper. Use **Arrange all** to move and resize everything together.

## Install or upgrade

Use Windows 10 or 11 x64 with .NET Framework 4.8. The installer includes the Rust engine and installs for the current user. This release is unsigned. Windows may display an unknown publisher warning. See [Signing](docs/SIGNING.md).

1. If WinWid or its predecessor Still is running, quit it from the system tray. Closing the manager keeps widgets running.
2. Run **WinWid-Setup.exe** and choose **Install**, then **Launch**. You can also open **WinWid** from Start or the desktop shortcut. The executable is at `%LOCALAPPDATA%\WinWid\WinWid.exe`.
3. On first launch WinWid looks for a previous Still layout and copies it into `%LOCALAPPDATA%\WinWid\Data\widgets.json`. It leaves the old layout alone. Older script widgets remain paused.

**Get update notices.** If you have v0.23.0 or earlier, install this update manually once. From v0.24.0, WinWid checks GitHub after launch and daily while running. A tray notice and **Settings → View release** take you to the new version. You choose when to download and install it. Turn off **Check automatically** in Settings or use **Check for updates** there. GitHub receives a normal HTTPS request. Widget content and Wi-Fi names stay on your PC.

## Restore at sign-in

The installer adds a per-user WinWid shortcut to Windows Startup. When you sign in, WinWid loads your saved widgets and wallpaper in the background. Open the manager from the desktop shortcut or the tray icon. **Settings → Startup apps** opens Windows startup preferences. Quitting from the tray stops the widgets for the rest of the session unless you launch the app again.

Upgrading under the same Windows account keeps the existing workspace in `%LOCALAPPDATA%\WinWid\Data\widgets.json`. The installer leaves that folder in place. Before changing computers, use **Settings → Export workspace**. Portable backups omit local file pins.

## Explore the gallery

Browse sections such as Motivation, Animated GIFs, Timers, Clocks and Music. Combine **All functions** and **All styles** to narrow the results. For example, choose **Clocks** and **Glassmorphism** to see both Afterglow and Twilight focus. Clocks includes timers. Search also matches design names, functions and styles.

| Style | Designs |
| --- | --- |
| Neumorphism | Soft hours, Cloud memory, Porcelain week, Lilac day and Slate stopwatch |
| Glassmorphism | Violet week, Afterglow, Aurora year, Prism memory and Twilight focus |
| Skeuomorphism | Studio meter, Flip clock, Leather planner, Brass memory and Vintage timer |
| Liquid glass | Tidal day, Ripple clock, Lagoon week, Plasma CPU and Current focus |
| Minimalistic | Quiet hours, Date stamp, Daylight and System line |
| Midnight | After hours, Night flights and Moonlit date |
| Sorbet | Peach week, Sunrise and Mint greeting |
| Neon | Electric pulse, Laser year and Signal |

**My widgets** groups saved designs by personal category and shows custom desktop items separately. **On desktop** lists every active widget. Existing Room dial widgets remain usable in saved layouts.

Select a preview to edit it, or use **+** to add a design. With the gallery focused, use the arrow keys to navigate and Enter to activate a selection. Under **On desktop**, select a preview to edit, the monitor icon to move, or **•••** to duplicate, export or remove a widget.

## Arrange the whole desktop

Click **Arrange all** beside **Create widget** or choose **Arrange all widgets** from the WinWid tray menu. WinWid hides the manager and shows a movable toolbar. Widget controls pause while you work.

![Arrange all toolbar showing the selected widget, its position and size, Cancel and Save layout](docs/arrange-all.png)

1. Drag any widget to move it, including between monitors. Pull an edge to change one dimension or a corner to resize both.
2. Pick an overlapping widget from the toolbar list or press **Tab** on a widget to cycle through the layout. Arrow keys nudge the focused widget. Hold **Ctrl** to resize and **Shift** for ten-pixel steps.
3. Choose **Save layout** or press **Enter** to apply all positions and sizes together. **Cancel** or **Esc** discards the entire draft. Either choice returns widgets to normal operation.

## Interactive widgets

- Use **−**, **Reset** and **+** on Counter or Water tracker. WinWid remembers your count. Water tracker counts up to eight glasses and resets manually.
- **Now playing**, **Vinyl club**, **Soundwave** and **Cover player** use the current Windows media session. Long track and artist names scroll automatically. Controls, progress and album covers depend on what your player provides.
- **Meal tracker** records the last feeding time. Edit the widget name to show your pet’s name, then press **Log meal** after feeding.
- **Stopwatch**, **Track day** and **Split time** support Start, Pause, Lap and Reset. Lap records the latest split. Timers reopen paused after you quit.
- Open any Pomodoro preview to set focus and break durations and the number of sessions. **Focus matrix** and **Ember focus** start with four 25-minute sessions, 5-minute short breaks and a 15-minute final break. **Skip** advances to the next phase. Editing the durations resets the timer.
- **Sticky note** treats each line as a separate item. Select **+** to add an item or click a row to edit, complete or delete it. New items appear at the top. Use the arrows beside the page number to browse longer lists.
- These controls also work from **On desktop** in the manager, on the preview or in its **•••** menu.

## Quick controls

Under **Gallery → Quick controls**, add **Control Center** for a dark panel or **Cloud controls** for a light one. Click the buttons on the desktop widget.

- **Wi-Fi** and **Bluetooth** show the current radio state. The Wi-Fi tile shows the connected network name when Windows allows it. Right-click the tile for the full name. Click to switch the radio on or off. Windows may ask for access. If direct control is unavailable, the button opens the matching Windows settings page.
- **Do not disturb** opens Windows Notifications, where you can change the setting. **Settings** opens Windows Settings.
- The battery strip shows the charge level and opens Power settings. You can also add the separate **Battery bar** widget.

## File holders

Choose **Gallery → Files**, then add **Glass folder**, **Blue folder** or **Plum folder**. Drop up to 48 local files and folders onto the desktop widget. WinWid keeps their paths unchanged. While running, WinWid sets the Windows Hidden attribute on pinned items directly on your desktop. Unpin the last reference, remove the holder, or quit WinWid to restore the icons. Existing hidden items stay hidden. System items and reparse points are skipped. Explorer can still show hidden items if you enable **View → Show → Hidden items**.

- Hover over the folder to open the file grid. Click the title or pencil to rename your holder. Press **Enter** or **Done** to save, or **Esc** to cancel.
- Choose **Sort** beside the + button to order all pages by name (A–Z or Z–A), folders first or file type. The order is saved immediately. Use **Edit** to make manual changes.
- Click a file to open it with Windows. Right-click for the classic Explorer menu. Commands such as Delete in this menu affect the original.
- Double-click an item or select **Edit** to reorder or unpin it. The × button removes only the pin. Choose **Done** to return to browsing.
- Drag an item to another folder to copy it there. A successful copy removes its pin. Cancel a drag to keep it.
- File holders accept standard paths up to 259 characters on fixed or removable local drives. A moved or missing file appears as unavailable. Unpin it and drop its new location onto the widget.
- Paths are stored locally in the workspace. Exported widgets, saved designs and portable backups omit pins.

## Interactive wallpapers

Open **Gallery → Wallpapers** and move the pointer over a preview. **Nexus** tracks your pointer around a clock with live CPU and memory history, uptime and power readings. The large centered dial is the default. Turn on **Fit Nexus between widgets** to look for open space around your layout. **Aurora** tilts a ribbon of light over the mountains. **Luma Glass** slides translucent waves across a soft pastel sky with a moving highlight.

Choose **Apply** to fill the primary display behind your icons and widgets. WinWid remembers this choice. **Turn off wallpaper** or quit WinWid to reveal your original background. The Windows wallpaper setting stays unchanged.

![Nexus, Aurora and Luma Glass wallpaper previews](docs/wallpapers.png)

## Desktop stickers

Choose **Gallery → Stickers** and try Moon wings, Headphone cat or Glass escape. Choose **Your sticker** to fit a PNG with transparent edges without cropping it. In the photo editor, use **Transparent** to switch between a cutout and a framed photo.

![Three transparent designs and the custom sticker picker](docs/stickers.png)

## Transparent text

In **Gallery → Transparent text**, choose **Glass hello** to put glossy lettering directly on your desktop. Edit the first line for the headline and use the second line for an optional caption or live date. Toggle **Glass ink** in the editor to switch the effect on or off.

Try **Floating text** or **Clear time** in the gallery, or open **Create widget → Text & live values** and select **Transparent**. Choose a font family, style, text size, alignment and color. The dotted background belongs to the preview. Set **Opacity** above zero to bring back a background.

## Messages and animated GIFs

Select **First light**, **Little steps**, **North star** or **Slow down** in Motivation and edit the message. Live values such as `{weekday}` work here too.

Try **Golden tide**, **In orbit**, **Happy bloom** or **Fireflies** under Animated GIFs. Select **Upload your GIF → Choose GIF** to add a local animation. You can also choose **Create widget → Animated GIF**. You can also import a single GIF or replace a preset animation. Choose **Fill & crop** or **Fit inside**. Desktop animations repeat automatically. Hover over an animation in the gallery to play its preview.

## Rotating photos

Open **Photo reel**, **Instant prints**, **Side by side**, **Memory Lane** or **Midnight prints**. Choose **Manage photos** → **Add photos**. Use Ctrl or Shift for a batch, repeat for other folders, or drop files from Explorer. Arrange 2–10 PNG or JPEG images, select **Use photos**, then set the interval to 5–86,400 seconds. The **Import** button also accepts several pictures together. Exports and backups contain embedded copies.

![New player, galleries, timers, clocks, Soft hours and feeding tracker](docs/showcase.png)

![Widget designs with sample data](docs/variants.png)

## Settings and backups

Open **Settings** in the header for privacy information, the installed version and **Export workspace**. A `.winwid-backup` file includes layout, personal categories, saved designs, notes, photos, animations and your wallpaper selection. Store it privately. **Restore backup** asks before replacing your workspace and saves a copy of the previous workspace under `%LOCALAPPDATA%\WinWid\Data\Backups`.

## Create a collection

1. Open **My widgets → New category**. Give it a name such as *Focus* and choose its icon.
2. Select **Create widget** or open a gallery preview. Customize the text, local photo or [restricted HTML/CSS template](docs/WIDGET_SDK.md). Use **Insert live value** for 34 placeholders including `{cpu}`, `{uptime}` and `{time}`.
3. Adjust the size, text style, colors and border in the live preview. WinWid uses Segoe UI with semibold labels. Text-based widgets, including Quick controls, offer nine font families. Set **Opacity** from 0 to 100%. Under **Finish**, choose Solid, Gradient, Glass or one of the four material styles. **Tint** sets the material accent. Glass highlights and reflections are drawn locally without capturing or blurring your desktop. For photo widgets, a background finish is visible where a fitted image leaves space. Enter a corner radius directly to override the automatic value. Choose **Auto** to restore it, or type **0** for square corners. Set the border to **0** for a borderless photo.
4. Choose **Save to category** and select *Focus*. Click **+** on that saved design to add an independent desktop copy. To skip the library, use **Add to desktop** directly.

Your categories appear under **My widgets**. If they don't fit, choose **More** and search by name. The selected category stays visible when you resize the window. Use **•••** beside a personal category's name to change the icon, rename it or delete it. Removing a saved design leaves desktop copies in place. A workspace holds up to 128 personal categories, 160 saved designs and 20 desktop widgets, within 64 MiB.

![WinWid editor showing font, colors, border and radius controls](docs/customize.png)

## Position and share

- Set width from 240 to 960 px and height from 100 to 960 px, subject to available screen space. Pick a monitor, enter X/Y offsets, use a preset or drag in the preview.
- In **Drag on desktop**, use the corners or arrow keys. Ctrl with left/right changes width and Ctrl with up/down changes height. Shift increases the step. Enter saves and Esc cancels.
- Import `.winwid`, legacy `.still`, supported HTML, GIF, PNG or JPEG files. Exported widgets include text and embedded photos. Review them before sharing.

## Project

WinWid uses a Rust engine and a C# Windows Forms host. See [Build and test](docs/DEVELOPMENT.md), [Architecture](docs/ARCHITECTURE.md) and [Contributing](CONTRIBUTING.md).

[MIT license](LICENSE) · Third-party notices are bundled with the app.
