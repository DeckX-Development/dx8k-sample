# DX8K Canvas Plugin Template

Reference developer template for creating full-screen **480x272** interactive SkiaSharp canvas dashboards for **DeckX Control Studio** and **DX8K**.

## Features
- Event-driven and continuous FPS canvas rendering (`IDeckXCanvasPlugin`).
- Capacitive touch hit-testing (`OnCanvasTouchAsync`) for buttons, sliders, and dials.
- Embedded custom Settings UI support (`CreateSettingsView`).

## Plugin Storage & Backup Rules
- **Always store all plugin files inside `_context.DataDirectory`** (`IDeckXPluginContext.DataDirectory`), including settings JSONs, tokens, downloaded images/wallpapers, caches, and temporary files.
- **Never** hardcode `%AppData%\DeckX\...` or `%Temp%` paths — `_context.DataDirectory` is automatically isolated per DeckX user account and included in **Export / Restore Backup**.
