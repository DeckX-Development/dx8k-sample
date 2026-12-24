# DX8K Browser Bridge Plugin — Developer Guide

> **Target Platform:** DeckX Control Studio (.NET 8 / Chrome & Edge MV3 Bridge / Windows & Linux)  
> **SDK Package:** `DeckX.Core` (v1.3.5+)  
> **Template:** `DeckX.BrowserPlugin` (`dotnet new deckx-browser`)  
> **Target Device:** DX8K (8-Key Physical Macro Deck)

---

## Table of Contents
1. [Quick Start (`DeckX.Templates`)](#1-quick-start-deckxtemplates)
2. [Browser Bridge Setup & Architecture](#2-browser-bridge-setup--architecture)
3. [Project Structure & `.csproj` Configuration](#3-project-structure--csproj-configuration)
4. [Manifest Setup (`plugin.json`)](#4-manifest-setup-pluginjson)
5. [Core Implementation (`BrowserSamplePlugin.cs`)](#5-core-implementation-browsersampleplugincs)
6. [Supported Browser Bridge Commands & Error Handling](#6-supported-browser-bridge-commands--error-handling)
7. [Hardware LCD API & Performance Rules](#7-hardware-lcd-api--performance-rules)
8. [Embedded Settings UI & Data Storage](#8-embedded-settings-ui--data-storage)
9. [Localization (`locales/`) & Licensing (`license/`)](#9-localization-locales--licensing-license)
10. [Out-of-Process Sandbox & Security Rules](#10-out-of-process-sandbox--security-rules)
11. [Build, Local Testing & Publishing](#11-build-local-testing--publishing)

---

## 1. Quick Start (`DeckX.Templates`)

Build **8-Button Grid** plugins that control any website in Chrome or Edge using the official **DeckX Browser Bridge** extension — without building your own browser extension.

```bash
# 1. Install DeckX templates
dotnet new install DeckX.Templates

# 2. Create your browser plugin project
dotnet new deckx-browser -n MyBrowserPlugin
cd MyBrowserPlugin

# 3. Build & auto-package
dotnet build -c Release
```

- Automatically sets `"id": "com.deckx.mybrowserplugin"` in `plugin.json` and `"entryPoint"` / `"assembly"` to `MyBrowserPlugin.dll`.
- Automatically packages `releases/MyBrowserPlugin.deckxplugin`.
- Keep templates and docs synced anytime with `dotnet new update` — see [GETTING_STARTED_TEMPLATES.md](../../GETTING_STARTED_TEMPLATES.md).

---

## 2. Browser Bridge Setup & Architecture

### Developer Setup
1. Install **[DeckX Browser Bridge - Microsoft Edge Add-ons](https://microsoftedge.microsoft.com/addons/detail/deckx-browser-bridge/cemkjmbiioglbmcepoaiibmdaejefnho)** (works in Edge and Chrome).
2. Launch **DeckX Control Studio** (starts the local WebSocket bridge at `ws://127.0.0.1:48295/`).
3. Open your target website in Edge/Chrome, click the **DeckX Browser Bridge** extension icon, and click **Allow DeckX on This Site**.

> **Automatic UI Indicator:** Because `plugin.json` declares `"requiresBrowserExtension": true`, DeckX Control Studio automatically displays an **Install Extension** button or **Extension Connected** badge below the Live Preview.

### Architecture
```text
[MyBrowserPlugin (.dll)]  (IDeckXPlugin, 8-Button Actions — runs in DeckX.PluginHost)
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
MyBrowserPlugin/
├── MyBrowserPlugin.csproj             # .NET 8 project with auto-packer
├── BrowserSamplePlugin.cs             # IDeckXPlugin implementation
├── plugin.json                        # Manifest, permissions, browserDomains & styling
├── README.md                          # Auto-imported as Marketplace Overview
├── CHANGELOG.md                       # Auto-imported as Marketplace Release Notes
├── locales/                           # Zero-code JSON translations (en.json, si.json, etc.)
├── license/                           # Scroll-to-agree license consent files
└── releases/                          # Auto-generated MyBrowserPlugin.deckxplugin
```

Always reference `DeckX.Core` with `<PrivateAssets>all</PrivateAssets>` and `<ExcludeAssets>runtime</ExcludeAssets>` so `DeckX.Core.dll` is never bundled inside your `.deckxplugin` zip.

---

## 4. Manifest Setup (`plugin.json`)

```json
{
  "id": "com.deckx.mybrowserplugin",
  "partnerId": "",
  "name": "My Browser Plugin",
  "version": "1.0.0",
  "author": "DeckX Developer",
  "entryPoint": "MyBrowserPlugin.dll",
  "category": "Browser",
  "categoryIconPath": "assets/category.png",
  "targetDevices": [ "dx8k" ],
  "targetOs": "all",
  "supportedOs": [ "windows", "linux", "macos" ],
  "requiresBrowserExtension": true,
  "browserDomains": [],
  "permissions": [ "browser" ],
  "permissionReasons": {
    "browser": "Connects to the DeckX Browser Bridge Chrome/Edge extension to execute user-triggered tab, media, and DOM actions on websites you allow."
  },
  "allowedDomains": []
}
```

### Key Fields
- `id`: Auto-generated (`com.deckx.<lowercase-name>`). Use your **[DeckX Partner Portal](https://deckx.com.lk/partners)** ID for store releases.
- `requiresBrowserExtension`: Set `true` to show the **Install Extension / Extension Connected** status pill.
- `browserDomains`: Optional domain allowlist (e.g. `["youtube.com"]`). Leave `[]` to allow any user-permitted site.
- `permissions`: Must include `"browser"` with a clear `permissionReasons["browser"]` explanation.
- **Image Icons & Page Shade Styling:** Supports `categoryIconPath` / `iconPath` (`.png`, `.jpg`, `.jpeg`, `.webp`, `.bmp`), SVG paths, and `pageShadeBgColorHex`, `pageShadeBorderColorHex`, `pageShadeTileBgColorHex`, `pageShadeIconFullFill`, `pageShadeShowText`.

---

## 5. Core Implementation (`BrowserSamplePlugin.cs`)

### Initialize & Subscribe to Bridge Events
```csharp
public void OnInitialize(IDeckXPluginContext context)
{
    _context = context;
    BrowserBridgeService.Instance.EnsureStarted();

    BrowserBridgeService.Instance.ConnectionStateChanged += _ =>
    {
        _context?.TriggerKeyUpdate("browser_sample.status", UpdateStatusKey);
    };

    BrowserBridgeService.Instance.BrowserEventReceived += (eventName, data) =>
    {
        if (eventName is "tab.activated" or "tab.updated")
        {
            _activeTabTitle = data.TryGetProperty("title", out var t) ? t.GetString() ?? "TAB" : "TAB";
            _context?.TriggerKeyUpdate("browser_sample.active_tab", UpdateActiveTabKey);
        }
    };
}
```

### Execute Commands on Key Press
Pass `pluginId: _context?.PluginId` so `BrowserBridgeService` can enforce `browserDomains`:
```csharp
if (!BrowserBridgeService.Instance.IsExtensionConnected)
{
    _context?.ShowAlert("Install/connect DeckX Browser Bridge in Chrome or Edge.");
    return;
}

var res = await BrowserBridgeService.Instance.SendCommandAsync(
    "media.playPause",
    pluginId: _context?.PluginId);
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
        _context?.ShowAlert("Open DeckX Browser Bridge in Edge/Chrome and click Allow DeckX on This Site!");
    else if (msg.StartsWith("DOMAIN_BLOCKED:", StringComparison.Ordinal))
        _context?.ShowAlert("Active tab is outside this plugin's allowed browserDomains.");
}
```

---

## 7. Hardware LCD API & Performance Rules

- **Updating Key Visuals:** Use `ctx.SetTitle(...)`, `ctx.SetBackgroundColor(...)`, `ctx.SetBorder(...)`, `ctx.SetIcon(...)`, and `ctx.ShowAlert(...)`.
- **Never Block the UI Thread:** Use `async`/`await` for all `BrowserBridgeService` calls.
- **Multi-Device Render Cache:** Always key your render cache by `"{ctx.DeviceSerial}_{ctx.KeyIndex}"` so multiple connected DX8K decks stay in sync without flooding USB serial.

---

## 8. Embedded Settings UI & Data Storage

- **Embedded Settings UI:** Set `"settings": true` in `plugin.json` and implement `HasSettings => true` + `CreateSettingsView()` returning pure-C# Avalonia controls (zero XAML).
- **Data Storage:** Always store runtime data inside `_context.DataDirectory` using `_context.ResolveDataPath("file.json")` for per-user isolation, automatic backup/restore, and clean uninstall.

---

## 9. Localization (`locales/`) & Licensing (`license/`)

- **Translations:** Add JSON packs in `locales/` (`en.json`, `si.json`, etc.) and read via `LocalizationService.Instance.GetString(key, fallback)`. Keep button titles concise (1–2 words) to avoid clipping.
- **Licensing:** Include `license/LICENSE.txt` for scroll-to-agree consent on install.

---

## 10. Out-of-Process Sandbox & Security Rules

- **Browser Bridge IPC:** Plugins using `BrowserBridgeService` run **out-of-process** inside the isolated `DeckX.PluginHost` sandbox via IPC forwarding.
- **OS Isolation:** Windows AppContainer (`CapabilityCount = 0`) when `"network"` is not declared, Low Integrity (`S-1-16-4096`) when `"network"` is declared, Job Object caps (**512 MB RAM**, `BELOW_NORMAL` CPU, `10s` action timeout), and Linux `bubblewrap` (`bwrap`).
- **Pre-Load Binary Scanning:** Any undeclared capability (`"browser"`, `"network"`, `"process"`, `"filesystem"`, etc.) blocks loading.

---

## 11. Build, Local Testing & Publishing

1. **Build:** `dotnet build -c Release` → `releases/MyBrowserPlugin.deckxplugin`.
2. **Test Locally:** Enable **Developer Mode** (and **Launch Developer CLI** for logs) in DeckX **Settings → Developer Options**, then import your `.deckxplugin`.
3. **Publish:** Set `"partnerId"` and your Partner Portal `"id"` in `plugin.json`, increment `"version"`, update `README.md` and `CHANGELOG.md`, build, and upload to **[DeckX Partner Portal](https://deckx.com.lk/partners)** under **Plugins**.
