# DX8K Button Plugin Template

Reference **8-button** C# plugin template for **DeckX Control Studio** and **DX8K** hardware.

## Features
- Custom action buttons (`IDeckXPlugin`) with SVG, bitmap, and **1 FPS animated GIF** icons plus live LCD tickers.
- Opt-in continuous hold-repeat and release lifecycle hooks (`OnActionHeldAsync`, `OnActionHoldRepeatAsync`, `OnActionReleasedAsync`) demonstrated on Tap Counter (`sample.live_counter`).
- Out-of-the-box `defaultPage` layout with custom wallpaper support.
- Embedded Settings UI (`CreateSettingsView`) and multi-language `locales/` support.

## Plugin Storage & Backup Rules
- **Always store all plugin files inside `_context.DataDirectory`** (`IDeckXPluginContext.DataDirectory`), including settings JSONs, OAuth tokens, downloaded wallpapers/images, caches, and temporary files.
- **Never** hardcode `%AppData%\DeckX\...` or `%Temp%` paths — `_context.DataDirectory` is automatically isolated per DeckX user account and included in **Export / Restore Backup**.
