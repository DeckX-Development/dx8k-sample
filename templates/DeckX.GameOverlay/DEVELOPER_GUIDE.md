# DX8K Game Overlay & Telemetry HUD — Developer Guide

> **Target Platform:** DeckX Control Studio (.NET 8 / SkiaSharp / Avalonia UI / Windows & Linux)  
> **SDK Package:** `DeckX.Core` (v1.3.5+)  
> **Template:** `DeckX.GameOverlay` (`dotnet new deckx-overlay`)  
> **Output Package:** `.deckxoverlay`

---

## Table of Contents
1. [Quick Start (`DeckX.Templates`)](#1-quick-start-deckxtemplates)
2. [Overview & Telemetry Pipeline](#2-overview--telemetry-pipeline)
3. [Project Structure & `.csproj` Configuration](#3-project-structure--csproj-configuration)
4. [Manifest Setup (`overlay.json`)](#4-manifest-setup-overlayjson)
5. [Core Implementation (`IDeckXGameOverlay` & Telemetry Contract)](#5-core-implementation-ideckxgameoverlay--telemetry-contract)
6. [SkiaSharp 480x272 HUD Layout & Rendering Helpers](#6-skiasharp-480x272-hud-layout--rendering-helpers)
7. [Cross-Platform Settings UI (`SettingsWindow.cs`) & Performance Rules](#7-cross-platform-settings-ui-settingswindowcs--performance-rules)
8. [Localization (`locales/`) & Licensing (`license/`)](#8-localization-locales--licensing-license)
9. [Out-of-Process Sandbox & Security Rules](#9-out-of-process-sandbox--security-rules)
10. [Build, Local Testing & Troubleshooting](#10-build-local-testing--troubleshooting)
11. [Publishing to the DeckX Store](#11-publishing-to-the-deckx-store)

---

## 1. Quick Start (`DeckX.Templates`)

```bash
# 1. Install DeckX templates
dotnet new install DeckX.Templates

# 2. Create your game overlay project
dotnet new deckx-overlay -n MyGameOverlay
cd MyGameOverlay

# 3. Build & auto-package
dotnet build -c Release
```

- Automatically sets `"id": "com.deckx.mygameoverlay"` in `overlay.json` and `"assembly": "MyGameOverlay.dll"`.
- Automatically packages `releases/MyGameOverlay.deckxoverlay`.
- Keep templates and docs synced anytime with `dotnet new update` — see [GETTING_STARTED_TEMPLATES.md](../../GETTING_STARTED_TEMPLATES.md).

---

## 2. Overview & Telemetry Pipeline

A **DeckX Game Overlay** (`IDeckXGameOverlay`) renders a live **480x272** hardware telemetry HUD (FPS, active game, CPU/GPU temps, clocks, fan RPM, RAM/VRAM usage) onto the DX8K display whenever a game is running.

```text
[Host Hardware Sensors & Game FPS]
        │  GameOverlayTelemetryData (injected by DeckX Control Studio)
        ▼
[MyGameOverlay (.dll)]  ──► RenderOverlay(SKCanvas, 480, 272, telemetry)
        │
        ▼
[DX8K 480x272 Hardware Display]
```

---

## 3. Project Structure & `.csproj` Configuration

```text
MyGameOverlay/
├── MyGameOverlay.csproj               # .NET 8 project with SkiaSharp, Avalonia & auto-packer
├── overlay.json                       # Overlay manifest, 480x272 resolution & permissions
├── SampleGameOverlay.cs               # IDeckXGameOverlay implementation + SkiaSharp HUD
├── SettingsWindow.cs                  # Cross-platform Avalonia settings dialog (Windows & Linux)
├── preview.png                        # Gallery thumbnail preview
├── locales/                           # Zero-code JSON translations (en.json, si.json, etc.)
├── license/                           # Scroll-to-agree license consent files
└── releases/                          # Auto-generated MyGameOverlay.deckxoverlay
```

Always reference `DeckX.Core` with `<PrivateAssets>all</PrivateAssets>` and `<ExcludeAssets>runtime</ExcludeAssets>` so `DeckX.Core.dll` is never bundled inside your `.deckxoverlay` zip. Running `dotnet build -c Release` automatically creates `releases/<ProjectName>.deckxoverlay`.

---

## 4. Manifest Setup (`overlay.json`)

```json
{
  "$schema": "https://deckx.app/schemas/game-overlay.schema.json",
  "id": "com.deckx.mygameoverlay",
  "partnerId": "",
  "name": "Cyber Neon Telemetry HUD",
  "author": "DeckX Developer",
  "version": "1.0.0",
  "description": "Real-time FPS, CPU/GPU thermal and memory telemetry HUD.",
  "assembly": "MyGameOverlay.dll",
  "preview": "preview.png",
  "settings": true,
  "layout": "custom",
  "targetDevice": "DX8K",
  "resolution": { "width": 480, "height": 272 },
  "tags": [ "game", "overlay", "hud", "telemetry", "fps" ],
  "targetOs": "all",
  "supportedOs": [ "windows", "linux", "macos" ],
  "permissions": [],
  "permissionReasons": {},
  "allowedDomains": []
}
```

### Key Fields
- `id`: Auto-generated (`com.deckx.<lowercase-name>`). Use your **[DeckX Partner Portal](https://deckx.com.lk/partners)** ID for store releases.
- `resolution`: `{ "width": 480, "height": 272 }`.
- `settings`: Set `true` to show the gear button calling `OpenSettings()`.
- `permissions`: Leave `[]` when using only DeckX's built-in `GameOverlayTelemetryData` (no extra OS/network permissions required).

---

## 5. Core Implementation (`IDeckXGameOverlay` & Telemetry Contract)

> **Note (`DeckX.Core` 1.3.4+):** Metadata (`id`, `name`, `author`, `version`, `description`) is read automatically from `overlay.json`.

```csharp
public interface IDeckXGameOverlay
{
    bool HasSettings { get; }
    event Action? SettingsSaved;

    void OnInitialize(string packageDirectory);
    void RenderOverlay(SKCanvas canvas, int width, int height, GameOverlayTelemetryData telemetry);
    void OpenSettings();
    void OnShutdown();
}
```

### `GameOverlayTelemetryData` Properties
| Property | Type | Description |
| :--- | :--- | :--- |
| `ActiveGameName` / `Fps` / `TimeText` | `string` / `int` / `string` | Focused game title, live FPS, local time. |
| `CpuName` / `CpuUsagePercent` / `CpuTempC` / `CpuClockGhz` / `CpuFanRpm` | `string` / `int` / `float` | CPU model, load %, temp °C, clock GHz, fan RPM. |
| `GpuName` / `GpuUsagePercent` / `GpuTempC` / `GpuClockMhz` / `GpuFanRpm` | `string` / `int` / `float` | GPU model, load %, temp °C, clock MHz, fan RPM. |
| `RamUsagePercent` / `RamUsedGb` / `RamFreeGb` | `int` / `float` | System RAM load %, used GB, free GB. |
| `VramUsagePercent` / `VramUsedGb` / `VramFreeGb` | `int` / `float` | Dedicated GPU VRAM load %, used GB, free GB. |

---

## 6. SkiaSharp 480x272 HUD Layout & Rendering Helpers

```text
  0,0 ───────────────────────────────────────────────────────────── 480,0
   │  [ACTIVE GAME NAME]              [144 FPS]          [TIME]   │ (Top Bar: H=28)
  0,28 ──────────────────────────────────────────────────────────── 480,28
   │ ┌───────────────────────────┐  ┌───────────────────────────┐ │
   │ │ CPU  Ryzen 9 7950X        │  │ GPU  RTX 4090 OC          │ │ (Top Cards: H=144)
   │ └───────────────────────────┘  └───────────────────────────┘ │
  0,176 ─────────────────────────────────────────────────────────── 480,176
   │ ┌───────────────────────────┐  ┌───────────────────────────┐ │
   │ │ RAM  32 GB        64%     │  │ GPU VRAM          82%     │ │ (Bottom Cards: H=90)
   │ └───────────────────────────┘  └───────────────────────────┘ │
  0,272 ─────────────────────────────────────────────────────────── 480,272
```

- **Card Frames (`DrawCardFrame`):** Rounded `SKRoundRect` (`radius = 10`) with 1.2px border stroke and `IsAntialias = true`.
- **Arc Gauges (`DrawArcGauge`):** 270° background track + sweeping temperature arc (`SKStrokeCap.Round`).
- **Progress Bars & Text Truncation:** Measure text with `paint.MeasureText` and truncate with `...` (`TruncateText`) so long CPU/GPU names never overflow cards.

---

## 7. Cross-Platform Settings UI (`SettingsWindow.cs`) & Performance Rules

- **Cross-Platform Avalonia UI:** `SettingsWindow.cs` uses **Avalonia UI** (`Dispatcher.UIThread.Post(...)`) so the settings dialog (7 cyberpunk presets, sensor card toggles, CPU/GPU label overrides) runs natively on both **Windows** and **Linux**.
- **Trigger `SettingsSaved?.Invoke()`** when saving so DeckX immediately re-renders the HUD.
- **Performance Rules:** Cache `settings.json` in memory on `OnInitialize` — **never** read disk inside `RenderOverlay`.

---

## 8. Localization (`locales/`) & Licensing (`license/`)

- **Translations (`locales/`):** Add `en.json`, `si.json`, etc. and read via `LocalizationService.Instance.GetString(key, fallback)`. Measure SkiaSharp text to prevent clipping.
- **Licensing (`license/`):** Bundle `license/LICENSE.txt` for scroll-to-agree consent on install.

---

## 9. Out-of-Process Sandbox & Security Rules

- **OS Isolation:** Overlays without custom in-process UI run inside the isolated `DeckX.PluginHost` sandbox (Windows AppContainer / Low Integrity / Job Object 512 MB RAM cap; Linux `bubblewrap`).
- **Pre-Load Binary Scanning:** DeckX scans your `.dll` before loading; declare any sensitive capability in `overlay.json` (`permissions`, `permissionReasons`, `allowedDomains`).

---

## 10. Build, Local Testing & Troubleshooting

1. **Build:** `dotnet build -c Release` → `releases/MyGameOverlay.deckxoverlay`.
2. **Enable Developer Mode:** In DeckX **Settings → Developer Options**, turn ON **Developer Mode** (and **Launch Developer CLI** for live logs).
3. **Import:** Import `releases/MyGameOverlay.deckxoverlay` in the Game Overlay gallery.

| Issue | Cause | Solution |
| :--- | :--- | :--- |
| **Overlay missing from gallery** | Invalid `overlay.json` or wrong `assembly` name | Verify `overlay.json` syntax and `"assembly"` matches `<ProjectName>.dll`. |
| **`TypeLoadException` on load** | `DeckX.Core.dll` bundled in `.deckxoverlay` | Ensure `<ExcludeAssets>runtime</ExcludeAssets>` on `DeckX.Core`. |
| **Settings don't apply live** | `SettingsSaved` not invoked | Raise `SettingsSaved?.Invoke()` after saving settings. |

---

## 11. Publishing to the DeckX Store

1. Register at **[DeckX Partner Portal](https://deckx.com.lk/partners)** (`https://deckx.com.lk/partners`).
2. Set `"partnerId"` and your assigned `"id"` in `overlay.json`, increment `"version"`, and run `dotnet build -c Release`.
3. Upload `releases/MyGameOverlay.deckxoverlay` under **Game Overlays**. Approved releases receive an offline-verified `DECKXSIG` ECDSA P-256 signature.
