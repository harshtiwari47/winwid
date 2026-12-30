# Contributing to WinWid

## Report a problem

Check [existing issues](https://github.com/harshtiwari47/winwid/issues) first. Include your WinWid version, Windows build, monitor layout, display scaling, steps to reproduce and expected behavior. For layout problems, include the widget type and pixel dimensions. Crop screenshots to the app and remove personal text, photos and file paths.

For a security concern, use GitHub private vulnerability reporting if available. Otherwise ask the maintainer for a private contact without posting exploit details or sensitive files.

## Work on a change

1. Fork the repository and create a branch from `main`.
2. Follow [Build and test](docs/DEVELOPMENT.md). Use a temporary workspace for test layouts. Running the actual app opens your personal layout.
3. Keep the change focused. Use the existing Windows host for UI and the Rust engine for validation, system values and native rendering. See [Architecture](docs/ARCHITECTURE.md).
4. Add tests for the behavior, run the relevant checks and update the [widget guide](docs/WIDGET_SDK.md) for new settings or placeholders.

For a new design, register it in `src/Widgets.cs`, add it to the gallery and implement its drawing in `src/Faces.cs` or `src/MoreFaces.cs`. Check 240 × 100, 360 × 180, 240 × 960 and 960 × 100, including a long name. Verify both the preview and desktop copy.

Keep imports data-only. Validate new fields in the native and managed schemas, supply defaults for older workspaces and test invalid packages. Templates must never execute scripts, load external assets or resolve arbitrary file paths.

## Open a pull request

Describe the behavior, link any issue and list checks run. Include before-and-after screenshots for UI changes using sample data. Flag any storage migration or compatibility change. Keep toolchains, packages, generated installers, personal workspaces and credentials out of commits.

Contributions are distributed under the [MIT license](LICENSE). Include the source and license for any third-party asset you add.
