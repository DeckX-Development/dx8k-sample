# DX8K Browser Canvas Plugin — Developer Guide

> **Target Platform:** DeckX Control Studio (.NET 8 / SkiaSharp 480x272 / Chrome & Edge MV3 Bridge / Windows & Linux)  
> **SDK Package:** `DeckX.Core` (v1.3.5+)  
> **Template:** `DeckX.BrowserCanvasPlugin` (`dotnet new deckx-browser-canvas`)  
> **Target Display:** 480x272 4.3" Capacitive Touch Display (DX8K Control Pad)

---

## Table of Contents
1. [Quick Start (`DeckX.Templates`)](#1-quick-start-deckxtemplates)
2. [Browser Bridge Setup & Architecture](#2-browser-bridge-setup--architecture)
3. [Project Structure & `.csproj` Configuration](#3-project-structure--csproj-configuration)
4. [Manifest Setup (`plugin.json`)](#4-manifest-setup-pluginjson)
5. [Core Implementation (`BrowserCanvasPlugin.cs`)](#5-core-implementation-browsercanvasplugincs)
6. [Supported Browser Bridge Commands & Error Handling](#6-supported-browser-bridge-commands--error-handling)
7. [480x272 SkiaSharp Rendering & Performance Rules](#7-480x272-skiasharp-rendering--performance-rules)
8. [Embedded Settings UI & Data Storage](#8-embedded-settings-ui--data-storage)
9. [Localization (`locales/`) & Licensing (`license/`)](#9-localization-locales--licensing-license)
10. [Out-of-Process Sandbox & Security Rules](#10-out-of-process-sandbox--security-rules)
11. [Build, Local Testing & Publishing](#11-build-local-testing--publishing)

---

## 1. Quick Start (`DeckX.Templates`)

Build full-screen **480x272 Virtual Canvas** plugins that control any website in Chrome or Edge using the official **DeckX Browser Bridge** extension.

```bash
# 1. Install DeckX templates
dotnet new install DeckX.Templates

# 2. Create your browser canvas project
dotnet new deckx-browser-canvas -n MyBrowserCanvas
cd MyBrowserCanvas

# 3. Build & auto-package
dotnet build -c Release
```

- Automatically sets `"id": "com.deckx.mybrowsercanvas"` in `plugin.json` and `"assembly": "MyBrowserCanvas.dll"`.
- Automatically packages `releases/MyBrowserCanvas.deckxplugin`.
- Keep templates and docs synced anytime with `dotnet new update` — see [GETTING_STARTED_TEMPLATES.md](../../GETTING_STARTED_TEMPLATES.md).

---

## 2. Browser Bridge Setup & Architecture

### Developer Setup
1. Install **[DeckX Browser Bridge - Microsoft Edge Add-ons](https://microsoftedge.microsoft.com/addons/detail/deckx-browser-bridge/cemkjmbiioglbmcepoaiibmdaejefnho)** (works in Edge and Chrome).
2. Launch **DeckX Control Studio** (starts `ws://127.0.0.1:48295/`).
3. Open your target website in Edge/Chrome, click the **DeckX Browser Bridge** extension icon, and click **Allow DeckX on This Site**.

> **Automatic UI Indicator:** Because `plugin.json` declares `"requiresBrowserExtension": true`, DeckX Control Studio automatically displays an **Install Extension** button or **Extension Connected** badge below the Live Preview.

### Architecture
```text
[MyBrowserCanvas (.dll)]  (IDeckXCanvasPlugin, 480x272 SkiaSharp — runs in DeckX.PluginHost)
        │  BrowserBridgeService.Instance.SendCommandAsync(...) (IPC forwarded)
        ▼
[DeckX.Core BrowserBridgeService]  (ws://127.0.0.1:48295/)
        │  Local WebSocket (JSON)
        ▼
[DeckX Browser Bridge Extension (MV3)]
        │  User-permitted Tab / Media / DOM actions
        ▼
[Any Website in Edge / Chrome]
```

---

## 3. Project Structure & `.csproj` Configuration

```text
MyBrowserCanvas/
├── MyBrowserCanvas.csproj             # .NET 8 project with SkiaSharp + auto-packer
├── BrowserCanvasPlugin.cs             # IDeckXCanvasPlugin implementation
├── plugin.json                        # Manifest with "isCanvasPlugin": true & "requiresBrowserExtension": true
├── README.md                          # Auto-imported as Marketplace Overview
├── CHANGELOG.md                       # Auto-imported as Marketplace Release Notes
├── locales/                           # Zero-code JSON translations (en.json, si.json, etc.)
├── license/                           # Scroll-to-agree license consent files
└── releases/                          # Auto-generated MyBrowserCanvas.deckxplugin
```

Always reference `DeckX.Core` with `<PrivateAssets>all</PrivateAssets>` and `<ExcludeAssets>runtime</ExcludeAssets>` so `DeckX.Core.dll` is never bundled inside your `.deckxplugin` zip.

---

## 4. Manifest Setup (`plugin.json`)

```json
{
  "id": "com.deckx.mybrowsercanvas",
  "partnerId": "",
  "name": "My Browser Canvas",
  "version": "1.0.0",
  "author": "DeckX Developer",
  "assembly": "MyBrowserCanvas.dll",
  "isCanvasPlugin": true,
  "hideActionItems": true,
  "requiresBrowserExtension": true,
  "browserDomains": [],
  "targetDevice": "DX8K",
  "supportedDevices": [ "DX8K" ],
  "targetOs": "all",
  "supportedOs": [ "windows", "linux", "macos" ],
  "permissions": [ "browser" ],
  "permissionReasons": {
    "browser": "Connects to the DeckX Browser Bridge Chrome/Edge extension to display active tab info and execute user-triggered tab, media, and DOM commands."
  },
  "allowedDomains": []
}
```

### Key Fields
- `id`: Auto-generated (`com.deckx.<lowercase-name>`). Use your **[DeckX Partner Portal](https://deckx.com.lk/partners)** ID for store releases.
- `isCanvasPlugin`: Must be `true` for 480x272 Virtual Canvas plugins.
- `requiresBrowserExtension`: Set `true` to show the **Install Extension / Extension Connected** status pill.
- `browserDomains`: Optional domain allowlist (e.g. `["youtube.com"]`). Leave `[]` to allow any user-permitted site.
- `permissions`: Must include `"browser"` with `permissionReasons["browser"]`.
- **Image Icons & Page Shade Styling:** Supports `categoryIconPath` / `iconPath` (`.png`, `.jpg`, `.jpeg`, `.webp`, `.bmp`), SVG paths, and `pageShadeBgColorHex`, `pageShadeBorderColorHex`, `pageShadeTileBgColorHex`, `pageShadeIconFullFill`, `pageShadeShowText`.

---

## 5. Core Implementation (`BrowserCanvasPlugin.cs`)

> **Note (`DeckX.Core` 1.3.4+):** Plugin metadata is read automatically from `plugin.json`. Store `_context` in `OnInitialize` and pass `_context?.PluginId` to `BrowserBridgeService`.

### A. Initialize & Subscribe to Bridge Events
```csharp
public void OnInitialize(IDeckXPluginContext context)
{
    _context = context;
    BrowserBridgeService.Instance.EnsureStarted();

    BrowserBridgeService.Instance.ConnectionStateChanged += _ => RequestRedraw?.Invoke();
    BrowserBridgeService.Instance.BrowserEventReceived += (eventName, data) =>
    {
        if (eventName is "tab.activated" or "tab.updated")
        {
            _activeTitle = data.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
            _activeUrl = data.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
            RequestRedraw?.Invoke();
        }
    };
}
```

### B. Render the 480x272 Canvas (`RenderCanvas`)
Use `SkiaSharp` (`SKCanvas`) to draw your dashboard, status bar, and interactive touch tiles (`480x272`), and raise `RequestRedraw?.Invoke()` whenever state changes.

### C. Handle Touch Input (`OnCanvasTouchAsync`)
Hit-test `(e.X, e.Y)` against your `SKRect` regions and dispatch `BrowserBridgeService.Instance.SendCommandAsync(...)` with `pluginId: _context?.PluginId`:
```csharp
var res = await BrowserBridgeService.Instance.SendCommandAsync("media.playPause", pluginId: _context?.PluginId);
```

---

## 6. Supported Browser Bridge Commands & Error Handling

All commands use:
```csharp
Task<JsonElement?> SendCommandAsync(string action, object? parameters = null, int timeoutMs = 5000, string? pluginId = null)
```

### Tab Commands (`tabs` permission)
| Action | Parameters | Result |
|---|---|---|
| `tab.getActive` | `null` | `{ id, url, title, muted, audible }` |
| `tab.list` | `null` | `[{ id, windowId, active, url, title, muted, audible }, ...]` |
| `tab.open` | `{ url, active? }` | `{ id, url }` |
| `tab.focus` | `{ urlMatch?, tabId? }` | `{ id, url, title }` |
| `tab.close` | `{ urlMatch?, tabId? }` | `{ closedId }` |
| `tab.reload` | `{ urlMatch?, tabId?, bypassCache? }` | `{ id }` |
| `tab.mute` | `{ urlMatch?, tabId?, muted? }` | `{ id, muted }` |

### Media Commands (requires user site permission)
| Action | Parameters | Description |
|---|---|---|
| `media.playPause` | `{ urlMatch?, tabId? }` | Toggle play / pause |
| `media.play` | `{ urlMatch?, tabId? }` | Play primary `<video>` / `<audio>` |
| `media.pause` | `{ urlMatch?, tabId? }` | Pause primary media |
| `media.seek` | `{ seconds, urlMatch?, tabId? }` | Seek relative seconds (e.g. `10`, `-10`) |
| `media.setVolume` | `{ volume, urlMatch?, tabId? }` | Set volume (`0.0` to `1.0`) |
| `media.mute` | `{ muted?, urlMatch?, tabId? }` | Toggle or set media mute |
| `media.getState` | `{ urlMatch?, tabId? }` | Returns `{ found, paused, muted, volume, currentTime, duration }` |

### Safe DOM Commands (requires user site permission)
| Action | Parameters | Description |
|---|---|---|
| `dom.click` | `{ selector / selectors, excludeWords?, urlMatch?, tabId? }` | Clicks matching element |
| `dom.getText` | `{ selector / selectors, excludeWords?, urlMatch?, tabId? }` | Reads `{ ok, text }` |
| `dom.getAttribute` | `{ selector / selectors, attribute, urlMatch?, tabId? }` | Reads `{ ok, value }` |
| `dom.exists` | `{ selector / selectors, urlMatch?, tabId? }` | Checks `{ exists: true/false }` |
| `dom.setInput` | `{ selector / selectors, value, submit?, urlMatch?, tabId? }` | Sets React-compatible input value |
| `dom.dispatchKey` | `{ key, modifiers?: { ctrl, shift, alt, meta }, selector?, urlMatch? }` | Dispatches `keydown` / `keyup` |
| `dom.sendCustomEvent` | `{ eventName, detail?, urlMatch?, tabId? }` | Dispatches a `CustomEvent` |
| `dom.queryBatch` | `{ queries: { ... }, urlMatch? }` | Reads multiple elements in one round-trip |

### Handling `PERMISSION_REQUIRED` & `DOMAIN_BLOCKED`
```csharp
if (res.HasValue && res.Value.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String)
{
    string msg = err.GetString() ?? "";
    if (msg.StartsWith("PERMISSION_REQUIRED:", StringComparison.Ordinal))
        _lastFeedback = "Click Allow in DeckX Browser Bridge!";
    else if (msg.StartsWith("DOMAIN_BLOCKED:", StringComparison.Ordinal))
        _lastFeedback = "Site outside plugin browserDomains";
    RequestRedraw?.Invoke();
}
```

---

## 7. 480x272 SkiaSharp Rendering & Performance Rules

- **Virtual Framebuffer & Hardware Sync:** DeckX renders your 480x272 `SKCanvas` and streams it over USB Serial to all connected DX8K displays.
- **Never Block the Render Loop:** Keep `RenderCanvas` fast and allocation-free; execute `BrowserBridgeService` calls asynchronously.
- **Throttle `RequestRedraw`:** Set `NeedsContinuousStream = false` and invoke `RequestRedraw?.Invoke()` only when bridge events or touches change state.

---

## 8. Embedded Settings UI & Data Storage

- **Embedded Settings UI:** Set `"settings": true` in `plugin.json` and implement `HasSettings => true` + `CreateSettingsView()` returning pure-C# Avalonia controls (zero XAML).
- **Data Storage:** Always store runtime data inside `_context.DataDirectory` using `_context.ResolveDataPath("file.json")` for per-user isolation, automatic backup/restore, and clean uninstall.

---

## 9. Localization (`locales/`) & Licensing (`license/`)

- **Translations:** Add JSON packs in `locales/` (`en.json`, `si.json`, etc.) and read via `LocalizationService.Instance.GetString(key, fallback)`. Measure SkiaSharp text with `paint.MeasureText` to prevent clipping.
- **Licensing:** Include `license/LICENSE.txt` for scroll-to-agree consent on install.

---

## 10. Out-of-Process Sandbox & Security Rules

- **Browser Bridge IPC:** Plugins using `BrowserBridgeService` run **out-of-process** inside the isolated `DeckX.PluginHost` sandbox via IPC forwarding.
- **OS Isolation:** Windows AppContainer (`CapabilityCount = 0`) when `"network"` is not declared, Low Integrity (`S-1-16-4096`) when `"network"` is declared, Job Object caps (**512 MB RAM**, `BELOW_NORMAL` CPU, `2s` canvas render timeout), and Linux `bubblewrap` (`bwrap`).
- **Pre-Load Binary Scanning:** Any undeclared capability (`"browser"`, `"network"`, `"process"`, `"filesystem"`, etc.) blocks loading.

---

## 11. Build, Local Testing & Publishing

1. **Build:** `dotnet build -c Release` → `releases/MyBrowserCanvas.deckxplugin`.
2. **Test Locally:** Enable **Developer Mode** (and **Launch Developer CLI** for logs) in DeckX **Settings → Developer Options**, then import your `.deckxplugin`.
3. **Publish:** Set `"partnerId"` and your Partner Portal `"id"` in `plugin.json`, increment `"version"`, update `README.md` and `CHANGELOG.md`, build, and upload to **[DeckX Partner Portal](https://deckx.com.lk/partners)** under **Plugins**.
