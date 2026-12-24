# DeckX Button Plugin — Developer Guide

> **Target Platform:** DeckX Control Studio (.NET 8 / Avalonia UI / Windows & Linux)  
> **SDK Package:** `DeckX.Core` (v1.3.5+)  
> **Template:** `DeckX.ButtonPlugin` (`dotnet new deckx-button`)  
> **Target Device:** DX8K (8-Key Physical Macro Deck with LCD & Rotary Encoders)

---

## Table of Contents
1. [Quick Start (`DeckX.Templates`)](#1-quick-start-deckxtemplates)
2. [Overview & Architecture](#2-overview--architecture)
3. [Project Structure & `.csproj` Configuration](#3-project-structure--csproj-configuration)
4. [Manifest Setup (`plugin.json`)](#4-manifest-setup-pluginjson)
5. [Core Implementation (`SamplePlugin.cs`)](#5-core-implementation-sampleplugincs)
6. [Hardware LCD Rendering API & Performance Rules](#6-hardware-lcd-rendering-api--performance-rules)
7. [Embedded Settings UI & Data Storage](#7-embedded-settings-ui--data-storage)
8. [Localization (`locales/`) & Licensing (`license/`)](#8-localization-locales--licensing-license)
9. [Out-of-Process Sandbox & Security Rules](#9-out-of-process-sandbox--security-rules)
10. [Build, Local Testing & Troubleshooting](#10-build-local-testing--troubleshooting)
11. [Publishing to the DeckX Store](#11-publishing-to-the-deckx-store)

---

## 1. Quick Start (`DeckX.Templates`)

Install the official `DeckX.Templates` NuGet pack once and scaffold a new button plugin with your own project name (no Visual Studio required):

```bash
# 1. Install DeckX templates
dotnet new install DeckX.Templates

# 2. Create your button plugin project
dotnet new deckx-button -n MyButtonPlugin
cd MyButtonPlugin

# 3. Build & auto-package
dotnet build -c Release
```

- Automatically sets `"id": "com.deckx.mybuttonplugin"` in `plugin.json` and `"assembly": "MyButtonPlugin.dll"`.
- Automatically packages `releases/MyButtonPlugin.deckxplugin` inside your project folder.
- Keep templates and docs synced anytime with `dotnet new update` — see [GETTING_STARTED_TEMPLATES.md](../../GETTING_STARTED_TEMPLATES.md) for Visual Studio and all 6 templates.

---

## 2. Overview & Architecture

Plugins in DeckX are **dynamically loaded .NET 8 assemblies** that extend the DX8K hardware deck. A button plugin can:
- Listen for physical key taps, long-presses, continuous hold-repeats, and releases.
- Execute desktop automations, hotkeys, or external REST/WebSocket APIs.
- Dynamically update physical LCD key visuals (titles, colors, SVG/image icons, animated GIFs, borders, and SkiaSharp status cards).

```
   +--------------------------------------------------------+
   |                  PHYSICAL DX8K DECK                    |
   |  +-------+  +-------+  +-------+  +-------+            |
   |  | KEY 1 |  | KEY 2 |  | KEY 3 |  | KEY 4 |  (LCD/TFT) |
   |  +-------+  +-------+  +-------+  +-------+            |
   |  +-------+  +-------+  +-------+  +-------+            |
   |  | KEY 5 |  | KEY 6 |  | KEY 7 |  | KEY 8 |            |
   |  +-------+  +-------+  +-------+  +-------+            |
   +---------------------------+----------------------------+
                               | USB Serial Packet Stream
   +---------------------------v----------------------------+
   |                 DECKX CONTROL STUDIO                   |
   |              (Host Application / Core)                 |
   |   +------------------------------------------------+   |
   |   |  DeckX.PluginHost (Out-of-Process Sandbox)     |   |
   |   +-----------------------+------------------------+   |
   +---------------------------+----------------------------+
                               | IPC Boundary
   +---------------------------v----------------------------+
   |                    Your Button Plugin                  |
   |  * OnInitialize()          * OnActionTriggeredAsync()  |
   |  * Render State Cache      * Background Task Workers   |
   |  * Two-way Live Keys       * OnShutdown()              |
   +--------------------------------------------------------+
```

```mermaid
sequenceDiagram
    autonumber
    actor User as User (Physical Deck)
    participant HW as DX8K Hardware Deck
    participant Host as DeckX Control Studio
    participant Plugin as MyButtonPlugin
    participant OS as OS / External Service

    User->>HW: Taps Physical Key (e.g., Key #1)
    HW->>Host: Serial Packet (KEY_PRESS, index=1)
    Host->>Plugin: OnActionTriggeredAsync("sample.toggle_power", context)
    Note over Plugin: Updates internal state (_isPowerActive = false)
    Plugin->>OS: Task.Run(() => ...) [Non-Blocking Async Work]
    Plugin->>Host: context.SetBackgroundColor("#EF4444")
    Plugin->>Host: context.SetTitle("STATE: OFF")
    Plugin->>Host: context.SetBorder(true, "#FFFFFF", 1.5)
    Host->>HW: Sends updated binary LCD frame over Serial
    HW-->>User: Key #1 display immediately turns Red
```

---

## 3. Project Structure & `.csproj` Configuration

```text
MyButtonPlugin/
├── MyButtonPlugin.csproj              # .NET 8 project with integrated auto-packer
├── plugin.json                        # Manifest, metadata, icons, permissions, defaultPage
├── SamplePlugin.cs                    # Core C# logic implementing IDeckXPlugin
├── SamplePluginSettingsView.cs        # Optional pure-C# Avalonia settings UI
├── assets/                            # Images, animated GIFs, wallpapers (480x272)
├── locales/                           # Zero-code JSON translations (en.json, si.json, etc.)
├── license/                           # Scroll-to-agree license consent files
└── releases/                          # Auto-generated MyButtonPlugin.deckxplugin
```

### Critical `.csproj` Configuration
Every template references the official **[DeckX.Core NuGet package](https://www.nuget.org/packages/DeckX.Core/)**. Before building, check for `DeckX.Core` updates (`dotnet add package DeckX.Core`) so you have the latest SDK APIs.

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
  </ItemGroup>
</Project>
```

- **Why `<ExcludeAssets>runtime</ExcludeAssets>`?** `DeckX.Core.dll` is already loaded by DeckX Control Studio. Bundling a duplicate copy inside your `.deckxplugin` zip causes CLR type mismatch collisions or `FileLoadException`.
- **Integrated Auto-Packer (`AutoPackageDeckXPlugin`):** Running `dotnet build -c Release` automatically stages `plugin.json`, your compiled `.dll`, `.pdb`, `assets/`, `locales/`, and `license/` into `bin\staging\` and creates `releases/<ProjectName>.deckxplugin`.

---

## 4. Manifest Setup (`plugin.json`)

DeckX parses `plugin.json` to register metadata, icons, permissions, and default layouts before loading your `.dll`.

```json
{
  "id": "com.deckx.mybuttonplugin",
  "partnerId": "",
  "name": "My Button Plugin",
  "version": "1.0.0",
  "author": "DeckX Developer",
  "description": "Custom button plugin for DX8K.",
  "category": "My Plugin",
  "categoryIconPath": "assets/category.png",
  "targetDevice": "DX8K",
  "supportedDevices": [ "DX8K" ],
  "targetOs": "all",
  "supportedOs": [ "windows", "linux", "macos" ],
  "assembly": "MyButtonPlugin.dll",
  "settings": true,
  "permissions": [],
  "permissionReasons": {},
  "allowedDomains": []
}
```

### Complete `plugin.json` Field Reference

| Field | Type | Description |
| :--- | :--- | :--- |
| `id` | `string` | Unique reverse-DNS ID (auto-generated as `com.deckx.<lowercase-name>`). For **Marketplace / Partner Portal** submissions, use the package ID assigned by **[DeckX Partner Portal](https://deckx.com.lk/partners)**. |
| `partnerId` | `string` | Partner Portal publisher ID (required for store submissions; leave empty for local Developer Mode testing). |
| `name` | `string` | Human-readable plugin name displayed in DeckX Control Studio. |
| `version` | `string` | Semantic version (`Major.Minor.Patch`, e.g. `1.0.0`). Increment before every new release. |
| `author` | `string` | Developer or organization name. |
| `description` | `string` | Short summary shown in the plugin catalog and Marketplace. |
| `category` | `string` | Sidebar category name for this plugin's actions. |
| `categoryIcon` / `categoryIconPath` | `string` | SVG path geometry (`M... Z`) or relative image path (`assets/category.png`). |
| `targetDevice` / `supportedDevices` | `string` / `string[]` | Primary hardware (`"DX8K"`) and supported models (`["DX8K"]`). |
| `targetOs` / `supportedOs` | `string` / `string[]` | `"all"`, `"windows"`, `"linux"`, or `"macos"`. Prevents incompatible OS installs. |
| `assembly` | `string` | Exact filename of the compiled `.dll` (e.g. `MyButtonPlugin.dll`). |
| `settings` | `bool` | Set `true` to enable the embedded Settings UI panel in DeckX Studio. |
| `actions` | `object[]` | Optional for C# DLL plugins (actions come from `GetActions()`). Required only for manifest-only JSON packs. |
| `defaultPage` | `object` | Optional out-of-the-box 8-key page layout created on import (`pageName`, `wallpaperPath` 480x272, `backgroundColorHex`, `keys[]`). |
| `permissions` | `string[]` | Declared capabilities (`"network"`, `"process"`, `"filesystem"`, `"bluetooth"`, `"registry"`, `"audio"`, `"input"`, `"browser"`). |
| `permissionReasons` | `object` | Justification string for each declared permission (shown to users on install). |
| `allowedDomains` | `string[]` | Network domains allowed when `"network"` permission is declared (e.g. `["api.example.com"]`). |

### Image Icons & Vector SVG Icons
In addition to SVG path geometry (`M... Z`), you can use raster images (`.png`, `.jpg`, `.jpeg`, `.webp`, `.bmp`) in `plugin.json` (paths are restricted inside your plugin folder; `..` traversal is blocked):
```json
{
  "categoryIconPath": "assets/category.png",
  "actions": [
    {
      "id": "my.action",
      "title": "My Action",
      "iconPath": "assets/my_action.png"
    }
  ]
}
```

### Page Dropdown Shade Styling (`plugin.json`)
Pre-configure your plugin's **Swipe-Down Dropdown Shade** tile icon and colors (locked while the plugin page is active):
- `pageShadeBgColorHex`: Dropdown panel background hex (e.g. `"#08080A"`).
- `pageShadeBorderColorHex`: Selected tile border hex (e.g. `"#FFFFFF"`).
- `pageShadeTileBgColorHex`: Tile button background hex (e.g. `"#141416"`).
- `pageShadeIconFullFill`: `true` to fill the tile with the icon (`false` by default).
- `pageShadeShowText`: `true` to show the page name below the icon (`true` by default).

### Custom Borders & Styling in `defaultPage.keys`
```json
{
  "index": 1,
  "title": "STATE: ON",
  "actionType": "Plugin: Power Toggle",
  "pluginActionId": "sample.toggle_power",
  "pluginId": "com.deckx.mybuttonplugin",
  "hasAction": true,
  "showTitle": true,
  "iconSize": 50,
  "useCustomColor": true,
  "customColorHex": "#10B981",
  "hasCustomBorder": true,
  "customBorderColorHex": "#FFFFFF",
  "customBorderWidth": 1.5
}
```

---

## 5. Core Implementation (`SamplePlugin.cs`)

### Interface Contract (`IDeckXPlugin`)
> **Note (`DeckX.Core` 1.3.4+):** Plugin metadata (`id`, `name`, `author`, `version`, `description`, `category`, `categoryIcon`) is read automatically from `plugin.json` — you do not need to duplicate those properties in C# unless overriding.

```csharp
public interface IDeckXPlugin
{
    void OnInitialize(IDeckXPluginContext context);
    IEnumerable<ActionItemModel> GetActions();
    Task OnActionTriggeredAsync(string actionId, DeckKeyActionContext context);
    Task OnActionHeldAsync(string actionId, DeckKeyActionContext context) => Task.CompletedTask;
    Task OnActionHoldRepeatAsync(string actionId, DeckKeyActionContext context) => Task.CompletedTask;
    Task OnActionReleasedAsync(string actionId, DeckKeyActionContext context) => Task.CompletedTask;
    void OnShutdown();
}
```

### Plugin Lifecycle
```mermaid
stateDiagram-v2
    [*] --> Unloaded
    Unloaded --> Initialized: OnInitialize(context)
    Initialized --> Running: RegisterLiveKey() / GetActions()
    Running --> ActionTriggered: Tap / Hold / HoldRepeat / Release
    ActionTriggered --> Running: Key Updated / Async Handled
    Running --> Shutdown: OnShutdown()
    Shutdown --> [*]
```

1. **`OnInitialize(IDeckXPluginContext context)`**: Store `_context`, load saved state from `_context.DataDirectory`, and register live key updaters (`RegisterLiveKey`).
2. **`GetActions()`**: Return the list of actions displayed in the left sidebar.
3. **`OnActionTriggeredAsync` / Hold Lifecycle**: Handle button taps, long presses, continuous hold-repeats, and releases.
4. **`OnShutdown()`**: Dispose timers and clear caches cleanly.

### Asynchronous Non-Blocking Pattern
> [!WARNING]
> Never block the calling thread with `Thread.Sleep()`, synchronous `HttpClient` calls, or `Process.WaitForExit()`. Always use `async`/`await` or `Task.Run(...)`.

```csharp
case "sample.open_url":
    _ = Task.Run(() =>
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = "https://github.com", UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Plugin] Error: {ex.Message}");
        }
    });
    context.ShowAlert("Opening Browser...");
    break;
```

### Long-Press, Continuous Hold-Repeat & Release (`DeckX.Core` v1.3.5+)
| Hook | When It Fires | Recommended Use Case |
| :--- | :--- | :--- |
| `OnActionTriggeredAsync` | Short tap (`< 450ms`) | Normal button clicks & toggles. |
| `OnActionHeldAsync` | Once at `~450ms` (`IsHold = true`, `IsHoldRepeat = false`) | One-shot long-press actions or entering a hold state. |
| `OnActionHoldRepeatAsync` | Every `~110ms` while held (`IsHoldRepeat = true`, `HoldRepeatCount = 1, 2, 3...`) | Continuous volume, brightness, timeline seek, or accelerated counters. |
| `OnActionReleasedAsync` | Once on lift after hold (`IsRelease = true`, `HoldRepeatCount = total`) | Committing final state or showing completion feedback. |

```csharp
public Task OnActionHoldRepeatAsync(string actionId, DeckKeyActionContext context)
{
    if (actionId == "sample.live_counter")
    {
        int step = context.HoldRepeatCount >= 10 ? 5 : 1;
        _counterValue += step;
        UpdateCounterKey(context);
    }
    return Task.CompletedTask;
}
```
*(Continuous `hold_repeat` and `release` events require DX8K firmware **v2.3.3+**.)*

### Two-Way Multi-Key Synchronization
Update both the pressed key and other keys on the page via `_context.TriggerKeyUpdate(...)`:
```csharp
case "sample.toggle_power":
    _isPowerActive = !_isPowerActive;
    UpdatePowerKey(context);
    _context?.TriggerKeyUpdate("sample.toggle_power", UpdatePowerKey);
    _context?.TriggerKeyUpdate("sample.status_badge", UpdateStatusKey);
    break;
```

### Sample Reference Actions Included
| Action ID | Title | Pattern Demonstrated |
| :--- | :--- | :--- |
| `sample.toggle_power` | **Power Toggle** | Two-way ON/OFF state with color & border sync. |
| `sample.live_counter` | **Tap Counter** | Tap + continuous `OnActionHoldRepeatAsync` acceleration + `OnActionReleasedAsync`. |
| `sample.color_cycle` | **Color Cycler** | Cycling brand hex colors per tap. |
| `sample.live_clock` | **Live Clock Ticker** | 1-second background ticker (`DateTime.Now:HH:mm:ss`). |
| `sample.open_url` | **Open Web Link** | Non-blocking process launch + `ShowAlert`. |
| `sample.hotkey_macro` | **Hotkey Macro** | Automation trigger without UI contention. |
| `sample.reset_state` | **Reset All** | Multi-key atomic reset via `TriggerKeyUpdate`. |
| `sample.status_badge` | **Status Badge** | Passive telemetry indicator. |
| `sample.developer_check` | **Dev Mode Check** | Checks `context.IsDeveloperMode` and shows diagnostic popup. |
| `sample.full_image_mode` | **Full Button Image** | Edge-to-edge 92x96 static image (`SetFullImageFill(true)`). |
| `sample.animated_gif` | **Animated GIF Button** | Hardware-synced **1 FPS** animated `.gif` icon (`assets/sample_animation.gif`). |
| `sample.dynamic_card` | **Agent Status Card** | Dynamic SkiaSharp mini-card (`SetStatusCard`). |

---

## 6. Hardware LCD Rendering API & Performance Rules

### Visual Control Methods (`DeckKeyActionContext`)
```csharp
ctx.SetTitle("LIVE STATUS");
ctx.SetShowTitle(false);                     // Hide text for image-only buttons
ctx.SetTitleColor("#00FF66");
ctx.SetBackgroundColor("#1E293B");
ctx.SetBorder(true, "#FFFFFF", 1.5);
ctx.SetIcon(PowerIconSvgString);             // SVG vector path
ctx.SetIcon(null, @"assets\banner.png");     // PNG, JPG, BMP, ICO, WEBP, or GIF (1 FPS)
ctx.SetIconSize(50.0);
ctx.SetFullImageFill(true);                  // Edge-to-edge 92x96 RGB565 on DX8K
ctx.ShowAlert("State changed!");             // Native toast
ctx.ShowPopup("Alert", "Critical update");   // Modal popup
```

### Animated GIF Icons (1 FPS Hardware Sync)
Keep animated `.gif` / `.webp` icons lightweight (~`92x96` px). DeckX syncs animated button icons at **1 FPS** (`AnimatedButtonsTargetFps = 1`) and stores frames in ESP32-S3 PSRAM to prevent USB serial saturation:
```csharp
string gifPath = Path.Combine(_context.PluginDirectory, "assets", "sample_animation.gif");
ctx.SetFullImageFill(true);
ctx.SetShowTitle(false);
ctx.SetBorder(false);
ctx.SetIcon(null, gifPath);
ctx.SetIconSize(92.0);
```

### Dynamic Status Cards (`SetStatusCard`) & Custom SkiaSharp (`SetCanvasRenderer`)
Turn any 92x96 button into a programmable mini-display:
```csharp
ctx.SetStatusCard(new DeckKeyCardOptions
{
    IconGeometry = ChatIconSvgPath,
    IconColorHex = "#A1A1AA",
    IconSize = 18.0,
    BadgeText = "+40 -8",
    BadgeColorHex = "#4ADE80",
    BodyText = "Add more features from the PRD",
    BodyTextColorHex = "#F0FDF4",
    BodyFontSize = 10.5,
    MaxBodyLines = 3,
    BackgroundColorHex = "#14532D",
    BorderColorHex = "#16A34A",
    BorderWidth = 1.0,
    CornerRadius = 12.0f
});
```
Or draw directly with SkiaSharp via `ctx.SetCanvasRenderer((SKCanvas canvas, SKRect bounds) => { ... }); ctx.RequestRedraw();`.

### Multi-Device Safe Render Cache (Prevent Serial Flooding)
DeckX supports multiple simultaneous hardware controllers (e.g., `COM6` and `COM8`). **Always key your render cache by `ctx.DeviceSerial` + `ctx.KeyIndex`** — never by `ctx.KeyIndex` alone:
```csharp
private readonly ConcurrentDictionary<string, string> _renderCache = new();

private static string GetCacheKey(DeckKeyActionContext ctx)
{
    string devId = !string.IsNullOrEmpty(ctx.DeviceSerial) ? ctx.DeviceSerial : "default";
    return $"{devId}_{ctx.KeyIndex}";
}

private void UpdatePowerKey(DeckKeyActionContext ctx)
{
    string expectedTitle = _isPowerActive ? "STATE: ON" : "STATE: OFF";
    string fingerprint = $"power_{_isPowerActive}";
    string cacheKey = GetCacheKey(ctx);

    if (_renderCache.TryGetValue(cacheKey, out var last) && last == fingerprint && ctx.CurrentTitle == expectedTitle)
        return;

    _renderCache[cacheKey] = fingerprint;
    ctx.SetTitle(expectedTitle);
    ctx.SetBackgroundColor(_isPowerActive ? "#10B981" : "#EF4444");
    ctx.SetBorder(true, "#FFFFFF", 1.5);
    ctx.SetIcon(PowerIcon);
}
```

---

## 7. Embedded Settings UI & Data Storage

### Embedded Custom Settings UI (Pure C# — Zero XAML)
Set `"settings": true` in `plugin.json`, then implement `HasSettings => true` and `CreateSettingsView()` returning an Avalonia control (see `SamplePluginSettingsView.cs`):
```csharp
public bool HasSettings => true;

public object? CreateSettingsView() => new SamplePluginSettingsView(_context);
```
> **Note:** Plugins returning a custom Avalonia UI settings view currently run in-process; plugins without custom Avalonia UI run in the out-of-process `DeckX.PluginHost` sandbox.

### Data Storage, User Isolation & Backup Rules
- **Always store runtime data inside `_context.DataDirectory`** using `_context.ResolveDataPath("settings.json")` (prevents `..` path traversal).
- **Never** hardcode `%AppData%\DeckX\...`, `Documents`, or `%Temp%`. Using `_context.DataDirectory` guarantees per-user account isolation, automatic **Export / Restore Backup**, and clean uninstall.
- If you must write outside `_context.DataDirectory`, declare `"filesystem"` in `"permissions"` and list user-scoped paths in `"externalDataPaths"` in `plugin.json`.

---

## 8. Localization (`locales/`) & Licensing (`license/`)

### Multi-Language JSON Packs (`locales/`)
Place JSON dictionaries in `locales/` (`en.json`, `si.json`, `de.json`, `es.json`, `ja.json`) and read them via `LocalizationService.Instance.GetString(key, fallback)`:
```csharp
string title = LocalizationService.Instance.GetString("Plugin_Power_Title", "Power Toggle");
```
- **Anti-Clipping:** Keep physical button titles concise (1–2 words) and measure custom SkiaSharp text with `paint.MeasureText(text)` before drawing.

### Bundled `license/` Folder & Scroll-to-Agree Consent
Include `license/LICENSE.txt` (and optional localized files like `LICENSE.en.txt`, `LICENSE.si.txt`) in your project. DeckX requires users to scroll and agree before installing; consent records are stored in `%APPDATA%\DeckX\plugin_licenses.json`.

---

## 9. Out-of-Process Sandbox & Security Rules

DeckX runs user-installed plugins inside an isolated **`DeckX.PluginHost`** worker process so crashes or misbehaving code cannot affect the host app or user PC.

### OS-Level Isolation & Resource Limits
- **Windows:**
  1. **AppContainer (`CapabilityCount = 0`):** Applied when `"network"` is not declared — kernel-blocks all networking, user profile folders (`Documents`, `Desktop`, `%AppData%`), and `HKCU` registry writes. Writable access is restricted to `_context.DataDirectory`.
  2. **Low Integrity (`S-1-16-4096`) / Job Object Fallback:** Applied when `"network"` is granted or if AppContainer is unavailable.
  - Enforced **Job Object** limits: **512 MB RAM**, `BELOW_NORMAL` CPU priority, `ACTIVE_PROCESS_LIMIT = 1` (unless `"process"` permission is declared), `10s` action timeout, `2s` canvas render timeout, and blocked clipboard/display/power UI APIs.
- **Linux:** Isolated via `bubblewrap` (`bwrap`) namespaces (`--unshare-pid`, `--unshare-net` unless `"network"` is declared, read-only system/plugin dirs, writable `_context.DataDirectory` only).

### Supported Permissions & Pre-Load Binary Scanning
DeckX scans your `.dll` metadata **before** `Assembly.Load()`. Any undeclared sensitive API blocks loading:

| Permission | Detected APIs / Usage | Companion Field |
| :--- | :--- | :--- |
| `"network"` | `HttpClient`, `Sockets`, `WebSockets`, `WebClient` | `"allowedDomains": [...]` |
| `"process"` | `System.Diagnostics.Process` | — |
| `"filesystem"` | `SpecialFolder`, `GetFolderPath`, `GetTempPath` outside `DataDirectory` | `"externalDataPaths": [...]` |
| `"bluetooth"` | `Windows.Devices.Bluetooth`, `InTheHand.Net` | — |
| `"registry"` | `Microsoft.Win32.Registry` | — |
| `"audio"` | Audio output / microphone capture | — |
| `"input"` | Keyboard / mouse input simulation | — |
| `"browser"` | `BrowserBridgeService` | `"requiresBrowserExtension": true`, `"browserDomains": [...]` |

---

## 10. Build, Local Testing & Troubleshooting

1. **Build Release Package:**
   ```bash
   dotnet build -c Release
   ```
   Outputs `releases/MyButtonPlugin.deckxplugin`.
2. **Enable Developer Mode & CLI:**
   In DeckX Control Studio **Settings → Developer Options**, turn ON **Developer Mode** (required to sideload unsigned local builds) and click **Launch Developer CLI** for real-time logs and commands (`help`, `status`, `plugins`, `devices`, `ping`, `clear`).
   ```csharp
   if (context.IsDeveloperMode) _context?.Log("[MyButtonPlugin] Verbose diagnostics active.");
   ```
3. **Import / Sideload Locally:**
   Import `releases/MyButtonPlugin.deckxplugin` in DeckX Control Studio, or inspect your user plugin folder:
   - **Windows:** `%AppData%\DeckX\users\<userId>\devices\control_pad\dx8k\plugins\`
   - **Linux (native):** `~/.config/DeckX/users/<userId>/devices/control_pad/dx8k/plugins/`
   - **Linux (Flatpak):** `~/.var/app/lk.com.deckx.ControlStudio/config/DeckX/users/<userId>/devices/control_pad/dx8k/plugins/`

### Troubleshooting
| Issue | Cause | Solution |
| :--- | :--- | :--- |
| **Plugin missing from sidebar** | Invalid JSON or mismatched `assembly` name. | Verify `plugin.json` syntax and ensure `"assembly"` matches `<ProjectName>.dll`. |
| **`TypeLoadException` / `FileLoadException`** | `DeckX.Core.dll` bundled in `.deckxplugin`. | Ensure `<ExcludeAssets>runtime</ExcludeAssets>` is set on `DeckX.Core`. |
| **Key updates lag or drop** | Blocking UI thread or missing render cache. | Use `Task.Run` for I/O and key `_renderCache` by `DeviceSerial + KeyIndex`. |
| **Blocked on load** | Undeclared sensitive API or missing `partnerId` with Dev Mode OFF. | Declare required `permissions` + `permissionReasons` or enable **Developer Mode**. |

---

## 11. Publishing to the DeckX Store

1. Create a Partner account at **[DeckX Partner Portal](https://deckx.com.lk/partners)** (`https://deckx.com.lk/partners`) and copy your **Partner ID**.
2. Set `"partnerId"` and your Partner Portal `"id"` in `plugin.json`, and increment `"version"` (e.g., `"1.0.0"` → `"1.0.1"`).
3. Run `dotnet build -c Release` and upload `releases/MyButtonPlugin.deckxplugin` under the **Plugins** category.
4. Once approved, Marketplace downloads include an embedded PKZIP `DECKXSIG` ECDSA P-256 signature verified 100% offline by DeckX Control Studio.
