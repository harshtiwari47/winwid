# WinWid widget authoring

## Live values

Use **Insert live value** in the text or HTML template editor. Select a category to see current values. Names are case-sensitive. Unknown placeholders stay literal. Results are drawn as text and are never evaluated again.

| Category | Supported tokens |
| --- | --- |
| Clock | `{time}` `{time12}` `{hour}` `{hour12}` `{minute}` `{seconds}` `{ampm}` `{utc}` `{offset}` `{unix}` |
| Date | `{date}` `{isoDate}` `{day}` `{weekday}` `{weekdayShort}` `{month}` `{monthShort}` `{monthNumber}` `{year}` |
| Calendar | `{quarter}` `{week}` `{dayOfYear}` `{daysInMonth}` `{daysLeft}` |
| Progress & greeting | `{greeting}` `{dayProgress}` `{yearProgress}` |
| System | `{ram}` `{ramUsed}` `{ramTotal}` `{battery}` `{power}` `{cpu}` `{uptime}` |

Clock and calendar values use English formatting and local time except for UTC and Unix time. Week numbers use ISO weeks. Days left excludes today. Year progress counts completed days. RAM and CPU usage are sampled from Windows. The first CPU reading displays an ellipsis until the next sample. Uptime shows hours and minutes since Windows started. Missing battery or power data displays N/A or Unknown.

## HTML / CSS templates

Import [Daylight.html](../examples/Daylight.html) or paste this into the template editor.

```html
<main style="background:#173c47; border-radius:22px">
  <small style="color:#b3f6c5">{weekday}, {date}</small>
  <h1 style="font-size:44px">{time}</h1>
  <p style="color:#ffcc94">{dayProgress} of today</p>
</main>
```

WinWid parses a small HTML-shaped language in Rust and draws native text and colors. It has no browser, scripting environment, native method bridge or external asset loader.

- Use one lowercase `main` with 1–6 direct `h1`, `p` or `small` children. Each child takes up to 512 UTF-8 bytes of plain text. The entire template is limited to 8 KiB.
- Only a double-quoted inline `style` attribute in the form shown above is recognized. The main element accepts background or background-color and border-radius (0–48px). Text accepts color, font-size (10–72px) and font-weight (normal or bold). Colors use six hex digits with a leading #.
- Scripts, links, handlers, URLs in styles, nested markup, frames, external CSS, arbitrary selectors and browser extensions are unsupported. No DOM or JavaScript APIs are provided. Use **Photo frame** for local pictures.
- Existing incompatible HTML remains in the layout as a paused widget. Edit the source and save a supported template, or cancel to keep the old source.

## Sharing and data

Legacy .still packages can also be imported. A .winwid file holds a single widget definition in JSON. Use the app's export command. It replaces the instance ID and clears desktop coordinates. Review the contents before sharing, especially notes and photos. The app generates a fresh ID on import. Unknown object fields and duplicate keys are rejected.

Animated GIFs must be local files up to 8 MiB, with 2–160 frames, at most 960 pixels per side and at most 16 million total canvas pixels across frames. Large animations are scaled for playback to keep decoded buffers within about 24 MB. Each GIF widget loops one animation. Animations are separate from photo slideshows.

Photo files must be JPEG or PNG up to 20 MiB, 8192 px per side and 32 megapixels, with an additional 128 MiB decoded-size limit. WinWid auto-orients and re-encodes the visible pixels at up to 960 px per side. Local paths are not included. Photo galleries hold 2 to 10 embedded images totaling up to 16 MiB after base64 encoding. Package files are capped at 24 MiB and the workspace at 64 MiB.
