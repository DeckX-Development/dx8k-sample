# DX8K Standby Clock Face — Developer Guide

> **Target Platform:** DeckX Control Studio (.NET 8 / SkiaSharp / Avalonia UI / Windows & Linux)  
> **SDK Package:** `DeckX.Core` (v1.3.5+)  
> **Template:** `DeckX.ClockFace` (`dotnet new deckx-clock`)  
> **Output Package:** `.deckxclock`

---

## Table of Contents
1. [Quick Start (`DeckX.Templates`)](#1-quick-start-deckxtemplates)
2. [Overview & Architecture](#2-overview--architecture)
3. [Project Structure & `.csproj` Configuration](#3-project-structure--csproj-configuration)
4. [Manifest Setup (`clock.json`)](#4-manifest-setup-clockjson)
5. [Core Implementation (`IDeckXClockFace` & SkiaSharp)](#5-core-implementation-ideckxclockface--skiasharp)
6. [Performance & Settings Caching Rules](#6-performance--settings-caching-rules)
7. [Cross-Platform Settings UI (`SettingsWindow.cs`) & Data Storage](#7-cross-platform-settings-ui-settingswindowcs--data-storage)
8. [Localization (`locales/`) & Licensing (`license/`)](#8-localization-locales--licensing-license)
9. [Out-of-Process Sandbox & Security Rules](#9-out-of-process-sandbox--security-rules)
10. [Build, Local Testing & Troubleshooting](#10-build-local-testing--troubleshooting)
11. [Publishing to the DeckX Store](#11-publishing-to-the-deckx-store)

---

## 1. Quick Start (`DeckX.Templates`)

```bash
# 1. Install DeckX templates
dotnet new install DeckX.Templates

# 2. Create your clock face project
dotnet new deckx-clock -n MyClockFace
cd MyClockFace

# 3. Build & auto-package
dotnet build -c Release
```

- Automatically sets `"id": "com.deckx.myclockface"` in `clock.json` and `"assembly": "MyClockFace.dll"`.
- Automatically packages `releases/MyClockFace.deckxclock`.
- Keep templates and docs synced anytime with `dotnet new update` — see [GETTING_STARTED_TEMPLATES.md](../../GETTING_STARTED_TEMPLATES.md).

---

## 2. Overview & Architecture

A **DeckX Clock Face** (`IDeckXClockFace`) renders a custom standby/active clock and telemetry face onto the DX8K display using **SkiaSharp**, with an optional cross-platform **Avalonia** settings window (`SettingsWindow.cs`).

```text
[DeckX Control Studio (1s Tick)]
        │  RenderPreview(SKCanvas, width, height, currentTime)
        ▼
[MyClockFace (.dll)]  ──► Draws OLED background, clock, weather/status badge
        │
        ▼
[DX8K Hardware Display]  (USB Serial frame sync)
```

---

## 3. Project Structure & `.csproj` Configuration

```text
MyClockFace/
├── MyClockFace.csproj                 # .NET 8 project with SkiaSharp, Avalonia & auto-packer
├── clock.json                         # Clock manifest, resolution, preview & permissions
├── SampleClockFace.cs                 # IDeckXClockFace implementation
├── SettingsWindow.cs                  # Cross-platform Avalonia settings dialog (Windows & Linux)
├── preview.png                        # Gallery thumbnail preview
├── locales/                           # Zero-code JSON translations (en.json, si.json, etc.)
├── license/                           # Scroll-to-agree license consent files
└── releases/                          # Auto-generated MyClockFace.deckxclock
```

Always reference `DeckX.Core` with `<PrivateAssets>all</PrivateAssets>` and `<ExcludeAssets>runtime</ExcludeAssets>` so `DeckX.Core.dll` is never bundled inside your `.deckxclock` zip. Running `dotnet build -c Release` automatically creates `releases/<ProjectName>.deckxclock`.

---

## 4. Manifest Setup (`clock.json`)

```json
{
  "$schema": "https://deckx.app/schemas/clock-face.schema.json",
  "id": "com.deckx.myclockface",
  "partnerId": "",
  "name": "My Standby Clock",
  "author": "DeckX Developer",
  "version": "1.0.0",
  "description": "Custom SkiaSharp standby clock face with Avalonia settings UI.",
  "assembly": "MyClockFace.dll",
  "preview": "preview.png",
  "settings": true,
  "layout": "custom",
  "targetDevice": "DX8K",
  "resolution": { "width": 800, "height": 480 },
  "tags": [ "clock", "weather", "standby" ],
  "targetOs": "all",
  "supportedOs": [ "windows", "linux", "macos" ],
  "permissions": [],
  "permissionReasons": {},
  "allowedDomains": []
}
```

### Complete `clock.json` Field Reference

| Field | Type | Description |
| :--- | :--- | :--- |
| `id` | `string` | Auto-generated (`com.deckx.<lowercase-name>`). Use your **[DeckX Partner Portal](https://deckx.com.lk/partners)** ID for store releases. |
| `partnerId` | `string` | Partner Portal publisher ID (leave empty for local Developer Mode testing). |
| `name` / `author` / `version` / `description` | `string` | Gallery metadata (`version` is SemVer `Major.Minor.Patch`). |
| `assembly` | `string` | Exact compiled `.dll` filename (`MyClockFace.dll`). |
| `preview` | `string` | Relative path to thumbnail (`preview.png`). |
| `settings` | `bool` | Set `true` to show the gear button calling `OpenSettings()`. |
| `layout` | `string` | `"custom"` for C# SkiaSharp clock faces. |
| `targetDevice` / `resolution` | `string` / `object` | `"DX8K"` and `{ "width": 800, "height": 480 }`. |
| `targetOs` / `supportedOs` | `string` / `string[]` | `"all"`, `"windows"`, `"linux"`, or `"macos"`. |
| `permissions` / `permissionReasons` / `allowedDomains` | `string[]` / `object` / `string[]` | Declare `"network"` + `allowedDomains` if fetching live weather APIs. |

---

## 5. Core Implementation (`IDeckXClockFace` & SkiaSharp)

> **Note (`DeckX.Core` 1.3.4+):** Metadata (`id`, `name`, `author`, `version`, `description`) is read automatically from `clock.json`.

```csharp
public interface IDeckXClockFace
{
    bool HasSettings { get; }

    void OnInitialize(string packageDirectory);
    void RenderPreview(SKCanvas canvas, int width, int height, DateTime currentTime);
    void OpenSettings();
    void OnShutdown();
}
```

### SkiaSharp Rendering (`RenderPreview`)
- **Deep OLED Background:** `canvas.Clear(new SKColor(8, 10, 16));`
- **Measured Centered Clock Text:**
  ```csharp
  string timeStr = currentTime.ToString(_cachedClockFormat.Equals("12h", StringComparison.OrdinalIgnoreCase) ? "hh:mm" : "HH:mm");
  using var timePaint = new SKPaint { Color = SKColors.White, TextSize = 92f, IsAntialias = true, FakeBoldText = true, TextAlign = SKTextAlign.Center };
  float centerY = height / 2.0f + 20f;
  canvas.DrawText(timeStr, width / 2.0f, centerY, timePaint);
  ```
- **Seconds Indicator Without Overlap:**
  ```csharp
  if (_cachedShowSeconds)
  {
      float textHalfWidth = timePaint.MeasureText(timeStr) / 2.0f;
      canvas.DrawText(currentTime.ToString(":ss"), width / 2.0f + textHalfWidth + 6, centerY - 28, secPaint);
  }
  ```

---

## 6. Performance & Settings Caching Rules

> [!WARNING]
> **Never call `File.ReadAllText` inside `RenderPreview`!** `RenderPreview` runs every second; reading disk on every tick causes I/O contention and frame drops.

- Load `settings.json` once in `OnInitialize(string packageDirectory)` into thread-safe cached fields (`_cachedClockFormat`, `_cachedShowSeconds`, `_cachedAccentColor`).
- Update those cached fields in memory when `SettingsWindow` saves, and write JSON atomically (write temp file → replace).

---

## 7. Cross-Platform Settings UI (`SettingsWindow.cs`) & Data Storage

- **Cross-Platform Avalonia UI:** `SettingsWindow.cs` uses **Avalonia UI** (`Dispatcher.UIThread.Post(...)`) so your settings dialog works identically on both **Windows** and **Linux** without WinForms dependencies.
- **Data Storage:** Store `settings.json` and any cached assets inside `_packageDirectory` (or DeckX's isolated user clock directory) — never hardcode `%AppData%` or `%Temp%`.

---

## 8. Localization (`locales/`) & Licensing (`license/`)

- **Translations (`locales/`):** Add `en.json`, `si.json`, etc. and read via `LocalizationService.Instance.GetString(key, fallback)`. Measure SkiaSharp text with `paint.MeasureText` to avoid clipping across languages.
- **Licensing (`license/`):** Bundle `license/LICENSE.txt` for scroll-to-agree consent on install.

---

## 9. Out-of-Process Sandbox & Security Rules

- **OS Isolation:** Clock faces without custom in-process UI run inside the isolated `DeckX.PluginHost` sandbox (Windows AppContainer / Low Integrity / Job Object 512 MB RAM cap; Linux `bubblewrap`).
- **Pre-Load Binary Scanning:** DeckX scans your `.dll` before loading; any undeclared capability (such as `"network"` for weather APIs) blocks loading unless declared in `clock.json` (`permissions`, `permissionReasons`, `allowedDomains`).

---

## 10. Build, Local Testing & Troubleshooting

1. **Build:** `dotnet build -c Release` → `releases/MyClockFace.deckxclock`.
2. **Enable Developer Mode:** In DeckX **Settings → Developer Options**, turn ON **Developer Mode** (and **Launch Developer CLI** for live logs).
3. **Import:** Import `releases/MyClockFace.deckxclock` in the Screen Saver / Clock Face gallery.

| Issue | Cause | Solution |
| :--- | :--- | :--- |
| **Clock face missing from gallery** | Invalid `clock.json` or wrong `assembly` name | Verify `clock.json` syntax and `"assembly"` matches `<ProjectName>.dll`. |
| **`TypeLoadException` on load** | `DeckX.Core.dll` bundled in `.deckxclock` | Ensure `<ExcludeAssets>runtime</ExcludeAssets>` on `DeckX.Core`. |
| **Weather fetch blocked** | Missing `"network"` permission | Declare `"network"`, `permissionReasons`, and `allowedDomains` in `clock.json`. |

---

## 11. Publishing to the DeckX Store

1. Register at **[DeckX Partner Portal](https://deckx.com.lk/partners)** (`https://deckx.com.lk/partners`).
2. Set `"partnerId"` and your assigned `"id"` in `clock.json`, increment `"version"`, and run `dotnet build -c Release`.
3. Upload `releases/MyClockFace.deckxclock` under **Screensavers**. Approved releases receive an offline-verified `DECKXSIG` ECDSA P-256 signature.
