# Roadmap

## Status in 0.4

The release now has 12 gallery designs, independent dimensions, photo imports, 32 live values, shared Rust graphics resources and a restricted native template format. Browser scripting is retired. Prioritize a sustained performance comparison, fuzzing package and media inputs, display recovery, signed upgrades and accessibility before any further expansion of third-party capabilities.

## Status in 0.2

The native manager, six gallery templates, custom text and HTML editors, local imports, exports and multiple desktop instances have shipped in the workspace build. Remaining priorities include display recovery, per-instance resource budgets, accessibility and signed installer validation. The milestones below describe the original plan.

## 1 · Desktop proof — implemented on one configuration

Transparent clock, desktop child, tray editing, positioning, corner resize and local persistence. [Validation record](DEVELOPMENT.md). Gate wider distribution on shell compatibility, DPI, input and recovery tests.

## 2 · Make placement reliable

- Add a read-only diagnostics view with detected shell layout, last attachment error and a copyable report without window titles or wallpaper images.
- Persist monitor identity and work-area-relative anchors. Keep named layouts for docked and mobile setups. Preview monitor changes with undo.
- Add optional edge and center guides. Prototype icon-aware placement suggestions using only icon bounds, with manual override and no movement of icons.
- Offer 12/24-hour, locale, seconds, font, opacity, background, border and light/dark settings. Use minute scheduling when seconds are hidden. Respect high contrast and reduced motion.
- Measure one shared graphics device per host and one compositor per monitor against per-widget surfaces before scaling. Gate on input accuracy and recovery as well as memory.

## 3 · Built-in gallery and layouts

Introduce a typed registry, SQLite migrations, theme tokens and undoable add, duplicate, remove, edit and switch-layout actions. Ship date/calendar, countdown and Pomodoro first. Then add notes, tasks, photos and galleries. Add weather, system and network monitors and media controls through small host services with explicit data and permission boundaries.

Offer a **share-safe export** preview that removes notes, paths, location and credentials by default. Make themes and widget configurations independently portable. Test round trips across DPI settings and disconnected displays.

## 4 · Developer preview

Implement the [SDK proposal](WIDGET_SDK.md) in a separate renderer. Start with a local, offline sample and package validator. Prove permission denial, crash containment, resource limits and safe removal before allowing arbitrary imports. Evaluate WebView2 composition and the Rust/Tauri management stack with measured prototypes.

## 5 · Distribution

Add signed releases, reversible updates, accessibility checks and an opt-in startup setting. A marketplace depends on publisher identity, review, revocation, permission-diff prompts, rollback and a way to report abuse. Keep local development possible without an account.
