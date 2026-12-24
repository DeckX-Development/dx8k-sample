# DX8K Browser Bridge Sample Plugin — Developer Guide

Build **8-Button Grid** plugins for **DeckX Control Studio** that control any website in Chrome or Edge using the official **DeckX Browser Bridge** extension — without building or publishing your own browser extension.

---

## 1. Install DeckX Browser Bridge Extension (Developer Setup)

Before developing and testing this template, install the official **DeckX Browser Bridge** extension:

- **Microsoft Edge Add-ons:** [DeckX Browser Bridge - Microsoft Edge Addons](https://microsoftedge.microsoft.com/addons/detail/deckx-browser-bridge/cemkjmbiioglbmcepoaiibmdaejefnho)

Once installed:
1. Launch **DeckX Control Studio** (it starts the local bridge WebSocket server at `ws://127.0.0.1:48295/`).
2. Open any website you want to control in Edge/Chrome.
3. Click the **DeckX Browser Bridge** extension icon and click **Allow DeckX on This Site** to grant per-site permission.

> **Automatic UI Indicator:** Because `plugin.json` declares `"requiresBrowserExtension": true`, DeckX Control Studio automatically displays an **Install Extension** button or **Extension Connected** badge below the Live Preview when any action from this plugin is placed on a page.

---

## 2. Architecture Overview

```text
[BrowserSamplePlugin (.dll)]  (IDeckXPlugin, 8-Button Actions)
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
  "id": "com.dx8k.browser.sampletemplate",
  "partnerId": "",
  "name": "Browser Bridge Sample Plugin",
  "version": "1.0.0",
  "author": "DeckX Developer",
  "entryPoint": "DX8K.Plugin.BrowserSampleTemplate.dll",
  "category": "Browser",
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

### Complete `plugin.json` Field Reference

| Field | Type | Description |
| :--- | :--- | :--- |
| `id` | `string` | Unique identifier. For **Marketplace / Partner Portal** submissions, you **must** use the package ID assigned by the **[DeckX Partner Portal](https://deckx.com.lk/partners)** (arbitrary custom IDs cannot be used for store releases). For **local development & sideloading**, you may use any custom reverse-DNS ID. Read automatically from manifest JSON (`DeckX.Core` `1.3.4+`). |
| `partnerId` | `string` | Optional Partner Portal publisher ID (auto-populated/verified when uploading to the DeckX Marketplace). |
| `name` | `string` | Human-readable plugin name displayed in DeckX Control Studio and Marketplace. |
| `version` | `string` | Semantic version (`Major.Minor.Patch`, e.g. `1.0.0`). |
| `author` | `string` | Developer or organization name. |
| `description` | `string` | Short summary of what the plugin does. |
| `entryPoint` / `assembly` | `string` | Exact filename of the compiled `.dll` (e.g. `DX8K.Plugin.BrowserSampleTemplate.dll`). |
| `category` | `string` | Sidebar category name (e.g. `Browser`). |
| `pageShadeBgColorHex` | `string?` | Optional hex background color for the swipe-down Page Dropdown shade when this page is active (e.g. `"#08080A"`). |
| `pageShadeBorderColorHex` | `string?` | Optional hex border color for the selected tile in the Page Dropdown shade (e.g. `"#FFFFFF"`). |
| `pageShadeTileBgColorHex` | `string?` | Optional hex tile background color for this page in the Page Dropdown shade (e.g. `"#141416"`). |
| `pageShadeIconFullFill` | `bool?` | Optional override for full-fill icon rendering in the Page Dropdown shade (`false` by default). |
| `pageShadeShowText` | `bool?` | Optional override for showing the page title below the icon in the Page Dropdown shade (`true` by default). |
| `targetDevices` | `string[]` | List of supported hardware models (e.g. `["dx8k"]`). |
| `targetOs` | `string` | Primary OS target (`"all"`, `"windows"`, `"linux"`, or `"macos"`). |
| `supportedOs` | `string[]` | Array of supported OS identifiers (`["windows", "linux", "macos"]`). |
| `requiresBrowserExtension` | `bool` | When `true`, displays the **Install Extension / Extension Connected** status pill under the Live Preview. |
| `browserDomains` | `string[]` | Optional website domain allowlist (e.g. `["youtube.com"]`). Leave `[]` to allow any user-permitted site. |
| `permissions` | `string[]` | Required capabilities — must include `"browser"` to use `BrowserBridgeService`. |
| `permissionReasons` | `object` | Map explaining why each declared permission is needed (shown to users during install/review). |
| `allowedDomains` | `string[]` | Network domains allowed when `"network"` permission is declared for direct C# HTTP calls (not used by Browser Bridge). |
| `actions` | `object[]` | List of 8-button actions exposed in the sidebar (`id`, `title`, `description`). |

---

## 4. Implementing `IDeckXPlugin` (`BrowserSamplePlugin.cs`)

### A. Initialize & Subscribe to Bridge Events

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

### B. Execute Commands on Key Press (`ExecuteActionAsync`)

Pass `pluginId: _context?.PluginId` so `BrowserBridgeService` can enforce `browserDomains` if configured:

```csharp
if (!BrowserBridgeService.Instance.IsExtensionConnected)
{
    _context?.ShowAlert("Install/connect DeckX Browser Bridge in Chrome or Edge.");
    return;
}

var res = await BrowserBridgeService.Instance.SendCommandAsync(
    "media.playPause",
    pluginId: Id);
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
        _context?.ShowAlert("Open DeckX Browser Bridge in Edge/Chrome and click Allow DeckX on This Site!");
    }
    else if (msg.StartsWith("DOMAIN_BLOCKED:", StringComparison.Ordinal))
    {
        _context?.ShowAlert("Active tab is outside this plugin's allowed browserDomains.");
    }
}
```

---

## 7. Building, Versioning & Publishing (`https://deckx.com.lk/partners`)

```bash
dotnet build -c Release
```

- **Local Output Folder:** Every build automatically creates a `releases/` folder inside your project directory and packages `releases/DX8K.Plugin.BrowserSampleTemplate.deckxplugin` (containing `plugin.json`, `.dll`, `README.md`, `CHANGELOG.md`, `locales/`, and `license/`). No files are auto-copied to `%APPDATA%`.
- **Update Version Before Publishing:** Whenever you build a new release to publish, remember to **increment `"version"`** in `plugin.json` (e.g. `"1.0.0"` → `"1.0.1"`).
- **Publish via DeckX Partner Portal:**
  1. Create a Partner account at **[DeckX Partner Portal](https://deckx.com.lk/partners)** (`https://deckx.com.lk/partners`) and copy your **Partner ID** (`partnerId`).
  2. Set `"partnerId"` and your updated `"version"` in `plugin.json`, update `README.md` (Marketplace Overview) and `CHANGELOG.md` (Release Notes), then run `dotnet build -c Release`.
  3. Upload the `.deckxplugin` file from your project's `releases/` folder and select the matching **category** on the Partner Portal. The portal automatically extracts `version`, `description`, `README.md`, `CHANGELOG.md`, `permissions`, `browserDomains`, and SHA-256 hash.
  4. Your submission will be **reviewed by the DeckX Partner team** before it is published publicly on the DeckX Marketplace.

---

## 8. Project Structure Anatomy & Auto-Packaging (`.csproj`)

```text
DX8K.Plugin.BrowserSampleTemplate/
├── DX8K.Plugin.BrowserSampleTemplate.csproj   # Auto-packages .deckxplugin on build
├── BrowserSamplePlugin.cs                     # IDeckXPlugin implementation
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

## 9. Hardware LCD Rendering API (`DeckKeyActionContext`) & Performance Rules

### A. Updating Button Visuals in C#
```csharp
context.SetTitle("PLAY / PAUSE");
context.SetBackgroundColor("#111827");
context.SetTextColor("#FFFFFF");
context.SetBorder(true, "#3B82F6", 1.5);
context.SetIcon(svgPathData);
context.SetIconSize(48.0);
```
> **Automatic Hardware LCD Sync:** Every visual update on `DeckKeyActionContext` is automatically rasterized by DeckX into an RGB565 binary frame and streamed over USB Serial to the physical DX8K ESP32 LCD screen.

### B. Never Block the UI Thread
Always use `async`/`await` or `Task.Run()` when calling `BrowserBridgeService.Instance.SendCommandAsync(...)` or polling `media.getState`.

### C. Serial Flooding Prevention & Multi-Device Render Cache
DeckX Control Studio supports **multiple simultaneous hardware controllers**. Because plugins are loaded as singletons shared across all connected devices:
- **Never key your render cache solely by `ctx.KeyIndex`!**
- **Always scope your cache key by `ctx.DeviceSerial` + `ctx.KeyIndex`** so updating Device 1 does not skip redrawing Device 2:

```csharp
private readonly ConcurrentDictionary<string, string> _renderCache = new();

private static string GetCacheKey(DeckKeyActionContext ctx)
{
    string devId = !string.IsNullOrEmpty(ctx.DeviceSerial) ? ctx.DeviceSerial : "default";
    return $"{devId}_{ctx.KeyIndex}";
}

private void UpdateMediaKey(DeckKeyActionContext ctx, bool isPlaying)
{
    string expectedTitle = isPlaying ? "PAUSE" : "PLAY";
    string fingerprint = $"media_{isPlaying}";
    string cacheKey = GetCacheKey(ctx);

    if (_renderCache.TryGetValue(cacheKey, out var last)
        && last == fingerprint
        && ctx.CurrentTitle == expectedTitle)
    {
        return; // Skip redundant USB serial frame
    }

    _renderCache[cacheKey] = fingerprint;
    ctx.SetTitle(expectedTitle);
    ctx.SetBackgroundColor(isPlaying ? "#10B981" : "#1F2937");
}
```

---

## 10. Multi-Language Localization (i18n) & Anti-Clipping Guidelines

Place translation JSON dictionaries inside `locales/` (e.g. `locales/en.json`, `locales/si.json`, `locales/ja.json`, `locales/de.json`, `locales/es.json`):

```json
{
  "Action_PlayPause_Title": "Play / Pause",
  "Action_PlayPause_Desc": "Toggles playback on the active browser tab."
}
```

Read localized strings anywhere in C#:
```csharp
using DeckX.Core.Services;

string title = LocalizationService.Instance.GetString("Action_PlayPause_Title", "Play / Pause");
```

- **Keep Key Titles Short (1–2 words):** Physical LCD keys have compact dimensions; avoid long sentences on key labels.
- **Dynamic Skia Measuring:** When drawing custom SkiaSharp graphics, measure text width with `paint.MeasureText(text)` and scale `paint.TextSize` down if it exceeds `maxAllowedWidth`.

---

## 11. Developer Mode, Interactive Diagnostic CLI & Popups

Open **DeckX Control Studio → Settings → Developer Options & Diagnostics** and turn **Developer Mode** ON, then click **Launch Developer CLI** to inspect real-time Bridge logs, WebSocket events, hardware serial frames, and plugin exceptions.

```csharp
if (context.IsDeveloperMode)
{
    DeckX.Core.Services.DeveloperConsoleService.Log("Browser command dispatched.", ConsoleLogLevel.Debug, "BrowserPlugin");
}

// Show a native OS toast / alert popup from any plugin action:
context.ShowPopup("Browser Bridge", "Command executed on active tab!");
```

---

## 12. Embedded Custom Settings UI (Pure C# — Zero XAML)

Set `"settings": true` in `plugin.json` and implement `HasSettings` / `CreateSettingsView()` on your `IDeckXPlugin` class to render a native Avalonia settings panel directly inside the DeckX Studio sidebar:

```csharp
public bool HasSettings => true;

public object? CreateSettingsView()
{
    var panel = new Avalonia.Controls.StackPanel { Spacing = 12 };
    panel.Children.Add(new Avalonia.Controls.TextBlock
    {
        Text = "Browser Plugin Settings",
        FontWeight = Avalonia.Media.FontWeight.Bold
    });
    panel.Children.Add(new Avalonia.Controls.TextBox
    {
        Watermark = "Target URL match (e.g. youtube.com)"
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
| **`PERMISSION_REQUIRED` error on action** | Site not allowed in extension popup. | Click the **DeckX Browser Bridge** extension icon and click **Allow DeckX on This Site**. |
| **`TypeLoadException` on plugin load** | `DeckX.Core.dll` was packaged inside `.deckxplugin`. | Ensure `<Private>false</Private>` and `<ExcludeAssets>runtime</ExcludeAssets>` are set on `DeckX.Core`. |
| **Plugin not appearing in sidebar** | Manifest ID or `"entryPoint"` / `"assembly"` mismatch. | Verify `plugin.json` is valid JSON and matches the compiled `.dll` filename. |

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

DeckX Control Studio runs **`BrowserBridgeService` plugins inside the isolated `DeckX.PluginHost` sandbox** (Windows **AppContainer `CapabilityCount = 0`** when `"network"` is not granted, **Low Integrity `S-1-16-4096`** when `"network"` is granted, automatic **Job Object** fallback on `0xC0000142`; Linux `bubblewrap` namespaces).

### How Browser Bridge IPC Works
- Calls to `BrowserBridgeService.Instance.SendCommandAsync(...)` inside the sandboxed worker are **forwarded over JSON IPC** to the live Chrome/Edge WebSocket bridge (`ws://127.0.0.1:48295/`) inside `DeckX.App`.
- Domain restrictions (`browserDomains`) are always enforced by the **host process using your trusted `manifest.Id`** — worker processes cannot spoof another plugin's ID.

### Developer Best Practices & Limits
- Always declare `"browser"` (and any `"network"` / `"process"` permissions you use) explicitly in `plugin.json` along with clear `permissionReasons` and `browserDomains`.
- **Limits:** `512 MB` RAM cap, `BELOW_NORMAL` CPU priority, `10s` action timeout, `ACTIVE_PROCESS_LIMIT = 1` without `"process"` permission, and UI/clipboard/`ExitWindows` restrictions.
- Always store runtime data using **`_context.ResolveDataPath(...)`** inside `_context.DataDirectory` — path traversal (`..`) outside `_context.DataDirectory` throws `UnauthorizedAccessException`.
- **In-Process Exception:** Only plugins that provide custom Avalonia UI settings views (`Avalonia.Controls` / `CreateSettingsView`) currently run in-process.


---

## Project Templates (`DeckX.Templates`) & Image Icons

### Quick Start via `dotnet new` (No Visual Studio Required)
```bash
dotnet new install DeckX.Templates
dotnet new deckx-browser -n MyBrowserPlugin
dotnet build -c Release
```
- Automatically sets `"id": "com.deckx.mybrowserplugin"` in `plugin.json` and outputs `releases/MyBrowserPlugin.deckxplugin`.
- Keep templates and docs synced with `dotnet new update` — see [GETTING_STARTED_TEMPLATES.md](../../GETTING_STARTED_TEMPLATES.md) for all 6 templates.

### Image Icons in `plugin.json` (`.png`, `.jpg`, `.jpeg`, `.webp`, `.bmp`)
In addition to SVG vector paths, you can use raster images in `plugin.json` (paths are restricted inside your plugin folder — `..` traversal is blocked):
```json
{
  "categoryIconPath": "assets/category.png",
  "actions": [
    {
      "id": "browser.action",
      "title": "My Browser Action",
      "iconPath": "assets/action.png"
    }
  ]
}
```
If an image path is provided (or placed in `categoryIcon` / `iconGeometry`), DeckX automatically displays the image instead of the default star vector.
