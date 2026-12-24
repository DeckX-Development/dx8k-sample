# DX8K Browser Canvas Plugin — Developer Guide

Build full-screen **480x272 Virtual Canvas** plugins for **DeckX Control Studio** that control any website in Chrome or Edge using the official **DeckX Browser Bridge** extension — without building or publishing your own browser extension.

---

## 1. Install DeckX Browser Bridge Extension (Developer Setup)

Before developing and testing this template, install the official **DeckX Browser Bridge** extension:

- **Microsoft Edge Add-ons:** [DeckX Browser Bridge - Microsoft Edge Addons](https://microsoftedge.microsoft.com/addons/detail/deckx-browser-bridge/cemkjmbiioglbmcepoaiibmdaejefnho)

Once installed:
1. Launch **DeckX Control Studio** (it starts the local bridge WebSocket server at `ws://127.0.0.1:48295/`).
2. Open any website you want to control in Edge/Chrome.
3. Click the **DeckX Browser Bridge** extension icon and click **Allow DeckX on This Site** to grant per-site permission.

> **Automatic UI Indicator:** Because `plugin.json` declares `"requiresBrowserExtension": true`, DeckX Control Studio automatically displays an **Install Extension** button or **Extension Connected** badge below the Live Preview when this canvas page is active.

---

## 2. Architecture Overview

```text
[BrowserCanvasPlugin (.dll)]  (IDeckXCanvasPlugin, 480x272 SkiaSharp)
        │  BrowserBridgeService.Instance.SendCommandAsync(...)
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

## 3. Manifest Setup (`plugin.json`)

```json
{
  "id": "com.dx8k.canvas.browsertemplate",
  "partnerId": "",
  "name": "DX8K Browser Canvas Template",
  "version": "1.0.0",
  "author": "DeckX Developer",
  "assembly": "DX8K.Plugin.BrowserCanvasTemplate.dll",
  "isCanvasPlugin": true,
  "requiresBrowserExtension": true,
  "browserDomains": [],
  "targetOs": "all",
  "supportedOs": [ "windows", "linux", "macos" ],
  "permissions": [ "browser" ],
  "permissionReasons": {
    "browser": "Connects to the DeckX Browser Bridge Chrome/Edge extension to display active tab info and execute user-triggered tab, media, and DOM commands."
  },
  "allowedDomains": []
}
```

### Complete `plugin.json` Field Reference

| Field | Type | Description |
| :--- | :--- | :--- |
| `id` | `string` | Unique identifier. For **Marketplace / Partner Portal** submissions, you **must** use the package ID assigned by the **[DeckX Partner Portal](https://deckx.com.lk/partners)** (arbitrary custom IDs cannot be used for store releases). For **local development & sideloading**, you may use any custom reverse-DNS ID. Read automatically from manifest JSON (`DeckX.Core` `1.3.4+`). |
| `partnerId` | `string` | Optional Partner Portal publisher ID (auto-populated/verified when uploading to the DeckX Marketplace). |
| `name` | `string` | Human-readable plugin name displayed in DeckX Control Studio and Marketplace. |
| `version` | `string` | Semantic version (`Major.Minor.Patch`, e.g. `1.0.0`). |
| `author` | `string` | Developer or organization name. |
| `description` | `string` | Short summary of what the plugin does. |
| `category` | `string` | Sidebar category name (e.g. `Browser`). |
| `categoryIcon` | `string` | SVG path geometry string for the category icon. |
| `pageShadeBgColorHex` | `string?` | Optional hex background color for the swipe-down Page Dropdown shade when this page is active (e.g. `"#08080A"`). |
| `pageShadeBorderColorHex` | `string?` | Optional hex border color for the selected tile in the Page Dropdown shade (e.g. `"#FFFFFF"`). |
| `pageShadeTileBgColorHex` | `string?` | Optional hex tile background color for this page in the Page Dropdown shade (e.g. `"#141416"`). |
| `pageShadeIconFullFill` | `bool?` | Optional override for full-fill icon rendering in the Page Dropdown shade (`false` by default). |
| `pageShadeShowText` | `bool?` | Optional override for showing the page title below the icon in the Page Dropdown shade (`true` by default). |
| `targetDevice` | `string` | Primary hardware model (`DX8K`). |
| `supportedDevices` | `string[]` | List of supported hardware models (e.g. `["DX8K"]`). |
| `assembly` | `string` | Exact filename of the compiled `.dll` (e.g. `DX8K.Plugin.BrowserCanvasTemplate.dll`). |
| `isCanvasPlugin` | `bool` | Must be `true` to register this plugin as a full-screen 480x272 Virtual Canvas (`IDeckXCanvasPlugin`). |
| `hideActionItems` | `bool` | When `true`, hides the sub-action item list under the category header in the left sidebar (recommended for Canvas plugins). |
| `requiresBrowserExtension` | `bool` | When `true`, displays the **Install Extension / Extension Connected** status pill under the Live Preview. |
| `browserDomains` | `string[]` | Optional website domain allowlist (e.g. `["youtube.com"]`). Leave `[]` to allow any user-permitted site. |
| `actions` | `object[]` | Action catalog entries (`id`, `actionType`: `"Plugin:CanvasPage"`, `title`, `description`, `iconGeometry`, `category`). |
| `targetOs` | `string` | Primary OS target (`"all"`, `"windows"`, `"linux"`, or `"macos"`). |
| `supportedOs` | `string[]` | Array of supported OS identifiers (`["windows", "linux", "macos"]`). |
| `permissions` | `string[]` | Required capabilities — must include `"browser"` to use `BrowserBridgeService`. |
| `permissionReasons` | `object` | Map explaining why each declared permission is needed (shown to users during install/review). |
| `allowedDomains` | `string[]` | Network domains allowed when `"network"` permission is declared for direct C# HTTP calls (not used by Browser Bridge). |

---

## 4. Implementing `IDeckXCanvasPlugin` (`BrowserCanvasPlugin.cs`)

> **Note (DeckX.Core 1.3.4+):** Plugin metadata (id, 
ame, uthor, ersion, description, category, categoryIcon) is read automatically from plugin.json. Use _context?.PluginId (from OnInitialize) when passing a plugin ID to BrowserBridgeService.

### A. Initialize & Subscribe to Bridge Events

```csharp
public void OnInitialize(IDeckXPluginContext context)
{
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

### B. Render the 480x272 Canvas (`RenderFrame`)

Use `SkiaSharp` (`SKCanvas`) to draw your dashboard, status bar, and interactive touch tiles (`480x272`), and raise `RequestRedraw?.Invoke()` whenever state changes.

### C. Handle Touch Input (`OnTouchDown`)

Hit-test touch coordinates `(x, y)` against your `SKRect[]` tiles and dispatch `BrowserBridgeService.Instance.SendCommandAsync(...)` with `pluginId: Id`:

```csharp
var res = await BrowserBridgeService.Instance.SendCommandAsync("media.playPause", pluginId: Id);
```

---

## 5. Supported Browser Bridge Commands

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

---

## 6. Handling `PERMISSION_REQUIRED` & `DOMAIN_BLOCKED`

```csharp
if (res.HasValue && res.Value.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String)
{
    string msg = err.GetString() ?? "";
    if (msg.StartsWith("PERMISSION_REQUIRED:", StringComparison.Ordinal))
    {
        _lastFeedback = "Click Allow in DeckX Browser Bridge!";
        RequestRedraw?.Invoke();
    }
    else if (msg.StartsWith("DOMAIN_BLOCKED:", StringComparison.Ordinal))
    {
        _lastFeedback = "Site outside plugin browserDomains";
        RequestRedraw?.Invoke();
    }
}
```

---

## 7. Building, Versioning & Publishing (`https://deckx.com.lk/partners`)

```bash
dotnet build -c Release
```

- **Local Output Folder:** Every build automatically creates a `releases/` folder inside your project directory and packages `releases/DX8K.Plugin.BrowserCanvasTemplate.deckxplugin` (containing `plugin.json`, `.dll`, `README.md`, `CHANGELOG.md`, `locales/`, and `license/`). No files are auto-copied to `%APPDATA%`.
- **Update Version Before Publishing:** Whenever you build a new release to publish, remember to **increment `"version"`** in `plugin.json` (e.g. `"1.0.0"` → `"1.0.1"`).
- **Publish via DeckX Partner Portal:**
  1. Create a Partner account at **[DeckX Partner Portal](https://deckx.com.lk/partners)** (`https://deckx.com.lk/partners`) and copy your **Partner ID** (`partnerId`).
  2. Set `"partnerId"` and your updated `"version"` in `plugin.json`, update `README.md` (Marketplace Overview) and `CHANGELOG.md` (Release Notes), then run `dotnet build -c Release`.
  3. Upload the `.deckxplugin` file from your project's `releases/` folder and select the matching **category** on the Partner Portal. The portal automatically extracts `version`, `description`, `README.md`, `CHANGELOG.md`, `permissions`, `browserDomains`, and SHA-256 hash.
  4. Your submission will be **reviewed by the DeckX Partner team** before it is published publicly on the DeckX Marketplace.

---

## 8. Project Structure Anatomy & Auto-Packaging (`.csproj`)

```text
DX8K.Plugin.BrowserCanvasTemplate/
├── DX8K.Plugin.BrowserCanvasTemplate.csproj   # Auto-packages .deckxplugin on build
├── BrowserCanvasPlugin.cs                     # IDeckXCanvasPlugin (480x272 SkiaSharp)
├── plugin.json                                # Manifest, actions, permissions & styling
├── README.md                                  # Auto-imported as Marketplace Full Overview
├── CHANGELOG.md                               # Auto-imported as Marketplace Release Notes
├── locales/
│   └── en.json                                # Multi-language string dictionaries
├── license/
│   └── LICENSE.txt                            # End-user license agreement shown on install
└── releases/                                  # Auto-generated .deckxplugin output
```

### Critical `.csproj` Configuration
Always ensure `DeckX.Core` is referenced with `<Private>false</Private>` and `<ExcludeAssets>runtime</ExcludeAssets>` so `DeckX.Core.dll` is **never** bundled inside your `.deckxplugin` zip (which would cause `TypeLoadException` / `FileLoadException` at runtime).

---

## 9. Canvas Rendering (`480x272` SkiaSharp) & Critical Performance Rules

### A. Virtual Canvas Framebuffer & Hardware Sync
`RenderFrame(SKCanvas canvas, int width, int height)` draws directly onto a `480x272` SkiaSharp canvas. DeckX Control Studio automatically encodes the framebuffer into an RGB565 binary frame and streams it over USB Serial to the physical DX8K screen whenever `RequestRedraw?.Invoke()` is raised.

### B. Never Block the UI Thread or Render Loop
- Never call `.Result` or `.Wait()` inside `RenderFrame(...)` or `OnTouchDown(...)`.
- Dispatch `BrowserBridgeService.Instance.SendCommandAsync(...)` inside `async` handlers or `Task.Run()`, then call `RequestRedraw?.Invoke()` once state updates.

### C. Throttle `RequestRedraw` & Avoid Unnecessary Repaints
- Only invoke `RequestRedraw?.Invoke()` when tab title, playback state, or feedback text actually changes — avoid 60 FPS continuous redraw loops so USB serial bandwidth stays fast and responsive.
- Reuse `SKPaint` and `SKTypeface` instances across frames instead of allocating new native Skia objects inside `RenderFrame`.

---

## 10. Multi-Language Localization (i18n) & Anti-Clipping Guidelines

Place translation JSON dictionaries inside `locales/` (e.g. `locales/en.json`, `locales/si.json`, `locales/ja.json`, `locales/de.json`, `locales/es.json`):

```json
{
  "Canvas_NoTab": "No Active Browser Tab",
  "Canvas_AllowSite": "Allow DeckX on This Site"
}
```

Read localized strings anywhere in C#:
```csharp
using DeckX.Core.Services;

string label = LocalizationService.Instance.GetString("Canvas_NoTab", "No Active Browser Tab");
```

- **Dynamic Skia Measuring (Anti-Clipping):** Always measure strings with `paint.MeasureText(text)` and scale down `paint.TextSize` or truncate with `...` if `textWidth > tileRect.Width - padding`.

---

## 11. Developer Mode, Interactive Diagnostic CLI & Popups

Open **DeckX Control Studio → Settings → Developer Options & Diagnostics** and turn **Developer Mode** ON, then click **Launch Developer CLI** to inspect real-time Bridge logs, WebSocket events, hardware touch coordinates, and plugin exceptions.

```csharp
if (_context?.IsDeveloperMode == true)
{
    DeckX.Core.Services.DeveloperConsoleService.Log("Canvas touch dispatched.", ConsoleLogLevel.Debug, "BrowserCanvas");
}

// Show a native OS toast / alert popup:
_context?.ShowPopup("Browser Canvas", "Tab action executed!");
```

---

## 12. Embedded Custom Settings UI (Pure C# — Zero XAML)

Set `"settings": true` in `plugin.json` and implement `HasSettings` / `CreateSettingsView()` on your `IDeckXCanvasPlugin` class to render a native Avalonia settings panel directly inside the DeckX Studio sidebar:

```csharp
public bool HasSettings => true;

public object? CreateSettingsView()
{
    var panel = new Avalonia.Controls.StackPanel { Spacing = 12 };
    panel.Children.Add(new Avalonia.Controls.TextBlock
    {
        Text = "Browser Canvas Settings",
        FontWeight = Avalonia.Media.FontWeight.Bold
    });
    panel.Children.Add(new Avalonia.Controls.TextBox
    {
        Watermark = "Preferred URL match (e.g. music.youtube.com)"
    });
    return panel;
}
```

---

## 13. Security, Permissions, Licensing & Pre-Load Scanning

- **`"browser"` Permission:** Required for `BrowserBridgeService`. Always provide a clear explanation in `"permissionReasons": { "browser": "..." }`.
- **Pre-Load Binary Scanning:** DeckX Control Studio scans your compiled `.dll` metadata before `Assembly.Load()`. Any undeclared sensitive capability (`network`, `process`, `filesystem`, `registry`, `bluetooth`) blocks loading.
- **Bundled `license/` Folder:** Include `license/LICENSE.txt` in your `.csproj` output. Users must scroll through and accept the license before installation.
- **Offline ECDSA Signing:** Approved Marketplace packages carry an embedded `DECKXSIG` ECDSA P-256 signature verified offline by DeckX Control Studio. Unsigned local builds require **Developer Mode** ON.

---

## 14. Page Dropdown Shade Styling (`plugin.json`)

Pre-configure the Swipe-Down Dropdown Shade icon and colors in `plugin.json`:
- `categoryIcon` / `categoryIconGeometry` — SVG path data for the dropdown tile icon.
- `pageShadeBgColorHex` — Dropdown panel background hex (e.g. `"#08080A"`).
- `pageShadeBorderColorHex` — Selected tile border hex (e.g. `"#FFFFFF"`).
- `pageShadeTileBgColorHex` — Tile button background hex (e.g. `"#141416"`).
- `pageShadeIconFullFill` — `true` to fill the tile with the icon (`false` by default).
- `pageShadeShowText` — `true` to show the page name below the icon (`true` by default).

---

## 15. Troubleshooting & Verification

| Issue | Cause | Solution |
| :--- | :--- | :--- |
| **`Install Extension` pill stays visible** | Extension not installed or WebSocket port `48295` not connected. | Install **DeckX Browser Bridge** in Edge/Chrome and refresh/reopen a tab. |
| **`PERMISSION_REQUIRED` error on tap** | Site not allowed in extension popup. | Click the **DeckX Browser Bridge** extension icon and click **Allow DeckX on This Site**. |
| **Canvas page does not appear** | `"isCanvasPlugin": true` or `"actionType": "Plugin:CanvasPage"` missing. | Verify `plugin.json` has `"isCanvasPlugin": true` and valid `"assembly"` filename. |
| **`TypeLoadException` on plugin load** | `DeckX.Core.dll` was packaged inside `.deckxplugin`. | Ensure `<Private>false</Private>` and `<ExcludeAssets>runtime</ExcludeAssets>` are set on `DeckX.Core`. |

---

## DeckX.Core NuGet SDK & Local Testing (Developer Mode)

- **Build Against Official `DeckX.Core` NuGet Package:** Every template builds against the official **[DeckX.Core NuGet package](https://www.nuget.org/packages/DeckX.Core/)** (`https://www.nuget.org/packages/DeckX.Core/`). Before building, **check for `DeckX.Core` NuGet updates** and update to the latest version (`dotnet add package DeckX.Core`) so your plugin uses the latest SDK APIs.
- **Testing Local Builds Without `partnerId`:** Normal mode only imports signed releases published through the Partner Portal. To test unsigned local builds (without `partnerId` / Marketplace signing), open **Settings** in **DeckX Control Studio**, turn ON **Developer Mode** (and **Developer CLI** if you want real-time diagnostic logs), and then import your `.deckxplugin` from the project's `releases/` folder.

---

### Supported Permissions & Security Scanning
Every sensitive capability detected in your compiled `.dll` by DeckX's pre-load binary scanner **must** be declared in `"permissions"` with a clear justification in `"permissionReasons"`:

| Permission | Display Title | Detected APIs / Usage | Companion Manifest Field |
| :--- | :--- | :--- | :--- |
| `"network"` | Network & Internet Access | `HttpClient`, `HttpMessageInvoker`, `System.Net.Sockets`, `System.Net.WebSockets`, `WebClient`, `HttpWebRequest`, `WebRequest` | `"allowedDomains": [...]` |
| `"process"` | Launch External Apps / Processes | `System.Diagnostics.Process` (launching/inspecting apps & URLs) | — |
| `"filesystem"` | File System Access | `Environment.SpecialFolder`, `Environment.GetFolderPath`, `Path.GetTempPath`, `Path.GetTempFileName` (writing outside `_context.DataDirectory`) | `"externalDataPaths": [...]` |
| `"bluetooth"` | Bluetooth Device Access | `Windows.Devices.Bluetooth`, `InTheHand.Net` | — |
| `"registry"` | Windows Registry Access | `Microsoft.Win32.Registry` | — |
| `"audio"` | Audio & Microphone Access | Audio output / microphone / sound capture capabilities | — |
| `"input"` | Keyboard / Mouse Input Simulation | Simulating keyboard hotkeys, keystrokes, or mouse input | — |
| `"browser"` | Browser Bridge Access | `BrowserBridgeService` (Chrome/Edge extension bridge) | `"requiresBrowserExtension": true`, `"browserDomains": [...]` |

Example in `plugin.json`:
```json
"permissions": ["network", "process"],
"permissionReasons": {
  "network": "Fetches live status updates from api.example.com.",
  "process": "Launches the companion desktop app when pressed."
},
"allowedDomains": ["api.example.com"]
```

### Partner Portal Categories
When uploading to **[DeckX Partner Portal](https://deckx.com.lk/partners)**, select the category matching your package:
- **Plugins** (`.deckxplugin` — 8-Button Grid & 480×272 Virtual Canvas)
- **Game Overlays** (`.deckxoverlay` — Real-time Telemetry HUDs)
- **Screensavers** (`.deckxclock` — Standby Clock & Weather Faces)
- **Profiles** (Multi-page Action Packs)
- **Icons** (Icon Packs)
- **Backgrounds** (Wallpapers & Themes)
- **Soundboards** (Audio Packs)

> **Note (ctions in plugin.json):** For C# DLL plugins (IDeckXPlugin / IDeckXCanvasPlugin), actions are provided by GetActions() in C#, so "actions" in plugin.json is **optional** (only required for manifest-only JSON plugins without a .dll). For Canvas plugins with "isCanvasPlugin": true and "hideActionItems": true, DeckX registers the sidebar category even if ctions is omitted or empty.


---

## Data Storage, User Isolation & Backup Rules

- **Always store all runtime data inside `_context.DataDirectory`** (`IDeckXPluginContext.DataDirectory`) — including settings JSON files, OAuth tokens, downloaded wallpapers/images, caches, and temporary files.
- **Never** hardcode `%AppData%\DeckX\...`, `Documents`, or `%Temp%` paths.
- Storing everything inside `_context.DataDirectory` guarantees:
  1. **Per-User Account Isolation** (switching DeckX accounts never leaks or mixes plugin data).
  2. **Automatic Backup & Restore** (everything inside `_context.DataDirectory` is included when the user runs **Export / Restore Backup**).
  3. **Clean Uninstall** (removing the plugin removes all of its stored assets and temp files).
- Use `_context.ResolveDataPath("settings.json")` to safely build paths inside `_context.DataDirectory` (prevents `..` path traversal).
- **Need to write outside `_context.DataDirectory`?** You **must** declare `"filesystem"` in `"permissions"` and list the user-scoped paths in `"externalDataPaths"` inside `plugin.json` (only `%APPDATA%`, `%LOCALAPPDATA%`, `%TEMP%`, `%DOCUMENTS%`, `%USERPROFILE%` + subfolder are allowed). Undeclared external filesystem calls (`GetFolderPath`, `GetTempPath`) are flagged by Marketplace security preprocessing and DeckX Control Studio. Declared `externalDataPaths` are automatically included in **Export/Restore Backup** and cleaned up on **Uninstall**.


---

## Out-of-Process Sandbox & OS-Level Security Rules

DeckX Control Studio runs **`BrowserBridgeService` Canvas plugins (`IDeckXCanvasPlugin`) inside the isolated `DeckX.PluginHost` sandbox** (Windows **AppContainer `CapabilityCount = 0`** when `"network"` is not granted, **Low Integrity `S-1-16-4096`** when `"network"` is granted, automatic **Job Object** fallback on `0xC0000142`; Linux `bubblewrap` namespaces; PNG frame-buffer IPC with `2s` render timeout and max `1920×1080`).

### How Browser Bridge IPC Works
- Calls to `BrowserBridgeService.Instance.SendCommandAsync(...)` inside the sandboxed worker are **forwarded over JSON IPC** to the live Chrome/Edge WebSocket bridge (`ws://127.0.0.1:48295/`) inside `DeckX.App`.
- Domain restrictions (`browserDomains`) are always enforced by the **host process using your trusted `manifest.Id`** — worker processes cannot spoof another plugin's ID.

### Developer Best Practices & Limits
- Always declare `"browser"` (and any `"network"` / `"process"` permissions you use) explicitly in `plugin.json` along with clear `permissionReasons` and `browserDomains`.
- Keep `RenderCanvas` fast, non-blocking, and within the standard `480×272` target resolution (never perform network/WebSocket awaits inside `RenderCanvas`).
- **Limits:** `512 MB` RAM cap, `BELOW_NORMAL` CPU priority, `10s` action timeout, `2s` render timeout (reuses last cached frame), `ACTIVE_PROCESS_LIMIT = 1` without `"process"` permission, and UI/clipboard/`ExitWindows` restrictions.
- Always store runtime data using **`_context.ResolveDataPath(...)`** inside `_context.DataDirectory`.
- **In-Process Exception:** Only plugins that provide custom Avalonia UI settings views (`Avalonia.Controls` / `CreateSettingsView`) currently run in-process.


---

## Project Templates (`DeckX.Templates`) & Image Icons

### Quick Start via `dotnet new` (No Visual Studio Required)
```bash
dotnet new install DeckX.Templates
dotnet new deckx-browser-canvas -n MyBrowserCanvas
dotnet build -c Release
```
- Automatically sets `"id": "com.deckx.mybrowsercanvas"` in `plugin.json` and outputs `releases/MyBrowserCanvas.deckxplugin`.
- Keep templates and docs synced with `dotnet new update` — see [GETTING_STARTED_TEMPLATES.md](../../GETTING_STARTED_TEMPLATES.md) for all 6 templates.

### Image Icons in `plugin.json` (`.png`, `.jpg`, `.jpeg`, `.webp`, `.bmp`)
In addition to SVG vector paths, you can use raster images in `plugin.json` (paths are restricted inside your plugin folder — `..` traversal is blocked):
```json
{
  "categoryIconPath": "assets/category.png",
  "actions": [
    {
      "id": "browser.canvas",
      "title": "My Browser Canvas",
      "iconPath": "assets/canvas.png"
    }
  ]
}
```
If an image path is provided (or placed in `categoryIcon` / `iconGeometry`), DeckX automatically displays the image instead of the default star vector.
