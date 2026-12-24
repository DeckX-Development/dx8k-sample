# DX8K Canvas Plugin — Developer Guide

> **Target Platform:** DeckX Control Studio (.NET 8 / SkiaSharp 2D Graphics / Windows & Linux)  
> **SDK Package:** `DeckX.Core` (v1.3.5+)  
> **Template:** `DeckX.CanvasPlugin` (`dotnet new deckx-canvas`)  
> **Target Display:** 480x272 4.3" Capacitive Touch Display (DX8K Control Pad)

---

## Table of Contents
1. [Quick Start (`DeckX.Templates`)](#1-quick-start-deckxtemplates)
2. [Overview & Architecture (480x272 Canvas)](#2-overview--architecture-480x272-canvas)
3. [Project Structure & `.csproj` Configuration](#3-project-structure--csproj-configuration)
4. [Manifest Setup (`plugin.json`)](#4-manifest-setup-pluginjson)
5. [Core Implementation (`CanvasSamplePlugin.cs`)](#5-core-implementation-canvassampleplugincs)
6. [Mastering SkiaSharp 2D Rendering & Performance Rules](#6-mastering-skiasharp-2d-rendering--performance-rules)
7. [Embedded Settings UI & Data Storage](#7-embedded-settings-ui--data-storage)
8. [Localization (`locales/`) & Licensing (`license/`)](#8-localization-locales--licensing-license)
9. [Out-of-Process Sandbox & Security Rules](#9-out-of-process-sandbox--security-rules)
10. [Build, Local Testing & Troubleshooting](#10-build-local-testing--troubleshooting)
11. [Publishing to the DeckX Store](#11-publishing-to-the-deckx-store)

---

## 1. Quick Start (`DeckX.Templates`)

Install the official `DeckX.Templates` NuGet pack once and scaffold a new full-screen Canvas plugin:

```bash
# 1. Install DeckX templates
dotnet new install DeckX.Templates

# 2. Create your canvas plugin project
dotnet new deckx-canvas -n MyCanvasPlugin
cd MyCanvasPlugin

# 3. Build & auto-package
dotnet build -c Release
```

- Automatically sets `"id": "com.deckx.mycanvasplugin"` in `plugin.json` and `"assembly": "MyCanvasPlugin.dll"`.
- Automatically packages `releases/MyCanvasPlugin.deckxplugin` inside your project folder.
- Keep templates and docs synced anytime with `dotnet new update` — see [GETTING_STARTED_TEMPLATES.md](../../GETTING_STARTED_TEMPLATES.md) for Visual Studio and all 6 templates.

---

## 2. Overview & Architecture (480x272 Canvas)

A **Canvas Plugin** (`IDeckXCanvasPlugin`) takes full ownership of the **entire 480x272 DX8K hardware screen**. Instead of fitting into individual 8-key button tiles, you draw directly on a **SkiaSharp `SKCanvas`** surface and receive real-time **Capacitive Touch Coordinates `(X, Y)`** (`X`: `0..480`, `Y`: `0..272`).

| Feature | Button Plugin (`IDeckXPlugin`) | Canvas Plugin (`IDeckXCanvasPlugin`) |
| :--- | :--- | :--- |
| **Display Area** | 8 individual button tiles (4x2 grid) | Full-screen continuous 480x272 canvas |
| **Rendering API** | `SetTitle`, `SetBackgroundColor`, `SetIcon`, `SetStatusCard` | Direct 2D SkiaSharp (`SKCanvas`, `SKPaint`, `DrawArc`, `DrawPath`) |
| **Input Handling** | Key tap/hold per button index (`1..8`) | Capacitive touch coordinates `(e.X, e.Y)` with `SKRect` hit-testing |
| **Update Mechanism** | `TriggerKeyUpdate` | `RenderCanvas(...)` and `RequestRedraw?.Invoke()` |
| **Manifest Flag** | Standard `plugin.json` | `"isCanvasPlugin": true` in `plugin.json` |

```mermaid
sequenceDiagram
    autonumber
    actor User as User Finger
    participant Screen as DX8K Touchscreen (480x272)
    participant Host as DeckX Control Studio
    participant Plugin as CanvasPlugin
    participant Skia as SkiaSharp Engine

    User->>Screen: Taps on screen (X=85, Y=106)
    Screen->>Host: Serial Touch Packet (TOUCH_DOWN, X=85, Y=106)
    Host->>Plugin: OnCanvasTouchAsync(CanvasTouchEventArgs(X=85, Y=106))
    Note over Plugin: HitRectToggle.Contains(85, 106) == true
    Plugin->>Plugin: RequestRedraw?.Invoke()
    Host->>Plugin: RenderCanvas(SKCanvas, width=480, height=272)
    Plugin->>Skia: Draws cards, gauges, waveforms, and active state
    Host->>Screen: Streams RGB565 frame over USB Serial
    Screen-->>User: Physical display updates instantly
```

---

## 3. Project Structure & `.csproj` Configuration

```text
MyCanvasPlugin/
├── MyCanvasPlugin.csproj              # .NET 8 project with SkiaSharp + auto-packer
├── plugin.json                        # Manifest with "isCanvasPlugin": true
├── CanvasSamplePlugin.cs              # Core C# class implementing IDeckXCanvasPlugin
├── CanvasSampleSettingsView.cs        # Optional pure-C# Avalonia settings UI
├── assets/                            # Optional icons, fonts, or background PNGs
├── locales/                           # Zero-code JSON translations (en.json, si.json, etc.)
├── license/                           # Scroll-to-agree license consent files
└── releases/                          # Auto-generated MyCanvasPlugin.deckxplugin
```

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="DeckX.Core" Version="1.3.5">
      <PrivateAssets>all</PrivateAssets>
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="SkiaSharp" Version="2.88.8" />
  </ItemGroup>
</Project>
```

- **Why `<ExcludeAssets>runtime</ExcludeAssets>`?** `DeckX.Core.dll` is loaded by DeckX Control Studio; bundling it inside your `.deckxplugin` zip causes CLR type collisions.
- **Auto-Packer:** `dotnet build -c Release` stages all assets and creates `releases/<ProjectName>.deckxplugin`.

---

## 4. Manifest Setup (`plugin.json`)

> [!IMPORTANT]
> `"isCanvasPlugin": true` is mandatory. It instructs DeckX to bypass the 8-key grid and stream your 480x272 SkiaSharp surface to the hardware display.

```json
{
  "id": "com.deckx.mycanvasplugin",
  "partnerId": "",
  "name": "My Canvas Dashboard",
  "version": "1.0.0",
  "author": "DeckX Developer",
  "description": "Full-screen 480x272 interactive canvas dashboard.",
  "category": "Custom Dashboards",
  "categoryIconPath": "assets/category.png",
  "targetDevice": "DX8K",
  "supportedDevices": [ "DX8K" ],
  "targetOs": "all",
  "supportedOs": [ "windows", "linux", "macos" ],
  "assembly": "MyCanvasPlugin.dll",
  "isCanvasPlugin": true,
  "hideActionItems": true,
  "settings": true,
  "actions": [
    {
      "id": "canvas_page:sample_dashboard",
      "actionType": "Plugin:CanvasPage",
      "title": "Sample Canvas Dashboard",
      "description": "Interactive 480x272 dashboard.",
      "iconGeometry": "M3 3h18v18H3V3zm16 16V5H5v14h14z",
      "category": "Custom Dashboards"
    }
  ]
}
```

### Key Fields
- `id`: Auto-generated (`com.deckx.<lowercase-name>`). Use your **[DeckX Partner Portal](https://deckx.com.lk/partners)** ID for store releases.
- `isCanvasPlugin`: Must be `true`.
- `hideActionItems`: Recommended `true` so only the canvas category is shown in the sidebar.
- **Image Icons:** Use `categoryIconPath` / `iconPath` (`.png`, `.jpg`, `.jpeg`, `.webp`, `.bmp`) or SVG path strings (`M... Z`).
- **Page Dropdown Shade Styling:** Customize `pageShadeBgColorHex`, `pageShadeBorderColorHex`, `pageShadeTileBgColorHex`, `pageShadeIconFullFill`, and `pageShadeShowText`.
- **OS & Permissions:** Set `targetOs`, `supportedOs`, `permissions`, `permissionReasons`, and `allowedDomains` as needed.

---

## 5. Core Implementation (`CanvasSamplePlugin.cs`)

### `IDeckXCanvasPlugin` Interface Contract
> **Note (`DeckX.Core` 1.3.4+):** Plugin metadata (`id`, `name`, `author`, `version`, `description`, `category`, `categoryIcon`) is read automatically from `plugin.json`.

```csharp
public interface IDeckXCanvasPlugin : IDeckXPlugin
{
    int TargetFps { get; }
    bool NeedsContinuousStream { get; }
    event Action? RequestRedraw;

    void RenderCanvas(SKCanvas canvas, int width, int height);
    Task OnCanvasTouchAsync(CanvasTouchEventArgs e);
}
```

### Event-Driven vs. Continuous Streaming Mode
- **Event-Driven (`NeedsContinuousStream = false`) — Recommended:** Redraws only when you invoke `RequestRedraw?.Invoke()` (on touch or timer tick), saving CPU and USB Serial bandwidth.
- **Continuous Streaming (`NeedsContinuousStream = true`):** Calls `RenderCanvas(...)` continuously at `TargetFps` (e.g., `15`) for high-speed VU meters or waveforms.
- **Multi-Device Broadcasting:** DeckX automatically streams the 480x272 frame to **all** connected DX8K devices showing your Canvas page.

### Zero-Allocation Touch Hit-Testing (`SKRect`)
Pre-calculate static `SKRect` regions (4–8 px larger than visual shapes for comfortable finger ergonomics):
```csharp
private static readonly SKRect HitRectToggle = new(20, 56, 150, 150);
private static readonly SKRect HitRectMinus  = new(20, 164, 76, 224);
private static readonly SKRect HitRectPlus   = new(94, 164, 150, 224);

public Task OnCanvasTouchAsync(CanvasTouchEventArgs e)
{
    if (HitRectToggle.Contains(e.X, e.Y))
    {
        _isToggleOn = !_isToggleOn;
        RequestRedraw?.Invoke();
    }
    else if (HitRectMinus.Contains(e.X, e.Y))
    {
        _counterValue = Math.Max(0, _counterValue - 1);
        RequestRedraw?.Invoke();
    }
    else if (HitRectPlus.Contains(e.X, e.Y))
    {
        _counterValue++;
        RequestRedraw?.Invoke();
    }
    return Task.CompletedTask;
}
```

### The 6 Interactive Widgets Demonstrated in the Template
1. **Top Header Bar:** Title, badge, live clock (`DateTime.Now:HH:mm:ss`), and status indicator.
2. **Toggle Switch Card:** Animated pill switch with glowing accent border.
3. **Step Counter:** `[-]` and `[+]` touch targets with centered numeric value.
4. **Radial Gauge Meter:** 270° circular arc sweep percentage gauge.
5. **Sparkline Waveform:** Smooth `SKPath` time-series telemetry curve.
6. **Theme Cycler & Reset Buttons:** Cycles 6 accent palettes and resets state.

---

## 6. Mastering SkiaSharp 2D Rendering & Performance Rules

- **Enable Anti-Aliasing:** Always set `IsAntialias = true` on `SKPaint`.
- **Rounded Cards:**
  ```csharp
  var cardRect = new SKRoundRect(new SKRect(20, 56, 150, 150), 12, 12);
  paint.Style = SKPaintStyle.Fill;
  paint.Color = new SKColor(24, 27, 36);
  canvas.DrawRoundRect(cardRect, paint);
  ```
- **Radial Arc Gauges:** Use `canvas.DrawArc(arcBounds, 135, 270 * pct, false, paint)` with `SKStrokeCap.Round`.
- **Sparklines:** Pre-allocate `_waveformData` and draw with `SKPath` (`MoveTo` / `LineTo`).
- **Critical Performance Rules:**
  1. Never allocate large arrays/collections or parse strings inside `RenderCanvas()`.
  2. Never call REST APIs or slow I/O on the render thread — fetch in a background `Task`/`Timer`, cache values, then call `RequestRedraw?.Invoke()`.
  3. Implement `IDisposable` (`OnShutdown()`) to dispose timers cleanly.

---

## 7. Embedded Settings UI & Data Storage

- **Pure C# Settings UI:** Set `"settings": true` in `plugin.json` and implement `HasSettings => true` + `CreateSettingsView()` returning an Avalonia control. *(Plugins with custom Avalonia UI run in-process; plugins without custom Avalonia UI run in the out-of-process sandbox.)*
- **Data Storage:** Always store JSON configs, tokens, and caches inside `_context.DataDirectory` using `_context.ResolveDataPath("settings.json")`. Never hardcode `%AppData%` or `%Temp%`. If writing outside `DataDirectory`, declare `"filesystem"` + `"externalDataPaths"` in `plugin.json`.

---

## 8. Localization (`locales/`) & Licensing (`license/`)

- **Translations (`locales/`):** Add `en.json`, `si.json`, etc. and call `LocalizationService.Instance.GetString(key, fallback)`. Measure dynamic text with `paint.MeasureText(text)` and scale down if needed to prevent clipping.
- **License Consent (`license/`):** Bundle `license/LICENSE.txt` (and localized variants). DeckX enforces scroll-to-agree consent on install.

---

## 9. Out-of-Process Sandbox & Security Rules

User-installed plugins run inside **`DeckX.PluginHost`**:
- **Windows:** AppContainer (`CapabilityCount = 0`) when `"network"` is not declared; Low Integrity (`S-1-16-4096`) when `"network"` is declared; Job Object caps (**512 MB RAM**, `BELOW_NORMAL` CPU, `ACTIVE_PROCESS_LIMIT = 1` unless `"process"` is declared, `2s` canvas render timeout).
- **Linux:** `bubblewrap` (`bwrap`) namespaces (`--unshare-pid`, `--unshare-net` unless `"network"` is declared, writable `_context.DataDirectory` only).
- **Pre-Load Binary Scanning:** Any undeclared sensitive API (`HttpClient`, `Process`, `SpecialFolder`, `Registry`, etc.) blocks loading unless declared in `"permissions"` with `"permissionReasons"`.

---

## 10. Build, Local Testing & Troubleshooting

1. **Build:** `dotnet build -c Release` → `releases/MyCanvasPlugin.deckxplugin`.
2. **Developer Mode & CLI:** Enable **Developer Mode** in DeckX **Settings → Developer Options** to sideload unsigned local builds, and use **Launch Developer CLI** for live logs.
3. **Import:** Import your `.deckxplugin` in DeckX Control Studio.

| Issue | Cause | Solution |
| :--- | :--- | :--- |
| **Appears as empty 8-key grid** | Missing `"isCanvasPlugin": true` | Add `"isCanvasPlugin": true` at root of `plugin.json`. |
| **Canvas doesn't update on tap** | Missing `RequestRedraw?.Invoke()` | Invoke `RequestRedraw?.Invoke()` after state changes. |
| **Touch targets miss visuals** | Mismatched `SKRect` coordinates | Match `HitRect` bounds to your `DrawRoundRect`/`DrawArc` coordinates. |
| **Blurry shapes or high CPU** | `IsAntialias = false` or needless continuous stream | Enable `IsAntialias = true` and use `NeedsContinuousStream = false`. |

---

## 11. Publishing to the DeckX Store

1. Register at **[DeckX Partner Portal](https://deckx.com.lk/partners)** (`https://deckx.com.lk/partners`).
2. Set your `"partnerId"` and assigned `"id"` in `plugin.json`, increment `"version"`, and run `dotnet build -c Release`.
3. Upload `releases/MyCanvasPlugin.deckxplugin` under the **Plugins** category. Approved releases receive an offline-verified `DECKXSIG` ECDSA P-256 signature.
