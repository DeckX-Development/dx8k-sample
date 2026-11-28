# DeckX Button Plugin Architecture & Developer Deep Dive

> **Target Platform:** DeckX Control Studio (.NET 8 / Avalonia UI / DX8K Hardware Deck)  
> **Package / Library:** `DeckX.Core` (v1.1.1+)  
> **Template:** `DX8K.Plugin.SampleTemplate`  
> **Target Device:** DX8K (8-Key Physical Macro Deck with LCD & Rotary Encoders)

---

## 📑 Table of Contents
1. [Overview & Architectural Philosophy](#1-overview--architectural-philosophy)
2. [High-Level Architecture & Communication Flow](#2-high-level-architecture--communication-flow)
3. [Project Structure Anatomy](#3-project-structure-anatomy)
4. [Deep Dive: Project Configuration & Auto-Packaging (`.csproj`)](#4-deep-dive-project-configuration--auto-packaging-csproj)
5. [Deep Dive: The Manifest File (`plugin.json`)](#5-deep-dive-the-manifest-file-pluginjson)
6. [Deep Dive: Plugin Implementation (`SamplePlugin.cs`)](#6-deep-dive-plugin-implementation-sampleplugincs)
   - [Interface Contract (`IDeckXPlugin`)](#interface-contract-ideckxplugin)
   - [Vector SVG Icon System](#vector-svg-icon-system)
   - [Plugin Lifecycle](#plugin-lifecycle)
   - [Action Execution & Asynchronous Non-Blocking Flow](#action-execution--asynchronous-non-blocking-flow)
   - [Two-Way State Synchronization & Multi-Key Updates](#two-way-state-synchronization--multi-key-updates)
   - [The 8 Sample Reference Implementations](#the-8-sample-reference-implementations)
7. [Hardware LCD Rendering API (`DeckKeyActionContext`)](#7-hardware-lcd-rendering-api-deckkeyactioncontext)
8. [Critical Performance Rules](#8-critical-performance-rules)
   - [Rule 1: Never Block the UI Thread](#rule-1-never-block-the-ui-thread)
   - [Rule 2: Serial Flooding Prevention & Render Cache](#rule-2-serial-flooding-prevention--render-cache)
9. [Step-by-Step: Building Your Own Custom Plugin](#9-step-by-step-building-your-own-custom-plugin)
10. [Troubleshooting & Verification](#10-troubleshooting--verification)

---

## 1. Overview & Architectural Philosophy

The **DeckX Control Studio** is a modular desktop application designed to communicate with external hardware decks (such as the DX8K Macro Deck). 

Plugins in DeckX are **dynamically loaded .NET 8 assemblies** that allow third-party developers to extend the deck's capabilities. A button plugin can:
- Listen for physical key presses from the hardware deck.
- Execute desktop automations, trigger macros, or call external REST/WebSocket APIs.
- Dynamically alter physical key visuals (titles, colors, icons, borders) in real time.
- Display live PC telemetry (CPU/GPU stats, clocks, notifications, media metadata).

```
   ┌────────────────────────────────────────────────────────┐
   │                  PHYSICAL DX8K DECK                    │
   │  ┌───────┐  ┌───────┐  ┌───────┐  ┌───────┐            │
   │  │ KEY 1 │  │ KEY 2 │  │ KEY 3 │  │ KEY 4 │  (LCD/TFT) │
   │  └───────┘  └───────┘  └───────┘  └───────┘            │
   │  ┌───────┐  ┌───────┐  ┌───────┐  ┌───────┐            │
   │  │ KEY 5 │  │ KEY 6 │  │ KEY 7 │  │ KEY 8 │            │
   │  └───────┘  └───────┘  └───────┘  └───────┘            │
   └───────────────────────────▲────────────────────────────┘
                               │ USB Serial Packet Stream
                               │ (Hardware Key Events & LCD Frame Buffers)
   ┌───────────────────────────▼────────────────────────────┐
   │                 DECKX CONTROL STUDIO                   │
   │               (Host Application / Core)                │
   │                                                        │
   │   ┌────────────────────────────────────────────────┐   │
   │   │               Plugin Loader Host               │   │
   │   └───────────────────────▲────────────────────────┘   │
   └───────────────────────────┼────────────────────────────┘
                               │ In-Process Assembly Boundary
   ┌───────────────────────────▼────────────────────────────┐
   │              DX8K.Plugin.SampleTemplate                │
   │            (Your Custom Plugin Assembly)               │
   │                                                        │
   │  • OnInitialize()          • OnActionTriggeredAsync()  │
   │  • Render State Cache      • Background Task Workers   │
   │  • Two-way Live Keys       • OnShutdown()              │
   └────────────────────────────────────────────────────────┘
```

---

## 2. High-Level Architecture & Communication Flow

When an action occurs, the communication traverses several layers:

```mermaid
sequenceDiagram
    autonumber
    actor User as User (Physical Deck)
    participant HW as DX8K Hardware Deck
    participant Host as DeckX Control Studio
    participant Plugin as SamplePlugin
    participant OS as OS / External Service

    User->>HW: Taps Physical Key (e.g., Key #1)
    HW->>Host: Serial Packet (KEY_PRESS, index=1)
    Host->>Plugin: OnActionTriggeredAsync("sample.toggle_power", context)
    Note over Plugin: Changes internal state (_isPowerActive = false)
    Plugin->>OS: Task.Run(() => ...) [Heavy Async Work]
    Plugin->>Host: context.SetBackgroundColor("#EF4444")
    Plugin->>Host: context.SetTitle("STATE: OFF")
    Plugin->>Host: context.SetBorder(true, "#FFFFFF", 1.5)
    Host->>HW: Sends updated binary LCD frame over Serial
    HW-->>User: Key #1 display immediately turns Red
```

---

## 3. Project Structure Anatomy

```
DX8K.Plugin.SampleTemplate/
│
├── DX8K.Plugin.SampleTemplate.csproj    # MSBuild SDK project with integrated auto-packer
├── plugin.json                          # Plugin manifest, action declarations, and default layout
├── SamplePlugin.cs                      # Core C# logic implementing IDeckXPlugin
├── README.md                            # Quick-start summary
├── DEVELOPER_GUIDE.md                   # This deep-dive architecture document
├── DX8K_Plugin_Developer_Guide.pdf      # Graphical reference guide
└── assets/                              # (Optional) External assets, images, or bundled dependencies
```

---

## 4. Deep Dive: Project Configuration & Auto-Packaging (`.csproj`)

The project file uses the **Microsoft.NET.Sdk** targeting `.net8.0`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <!-- Dual-Resolution: References project in solution if present, or official NuGet package -->
  <ItemGroup Condition="Exists('..\..\DeckX.Core\DeckX.Core.csproj')">
    <ProjectReference Include="..\..\DeckX.Core\DeckX.Core.csproj">
      <Private>false</Private>
      <ExcludeAssets>runtime</ExcludeAssets>
      <PrivateAssets>all</PrivateAssets>
    </ProjectReference>
  </ItemGroup>

  <ItemGroup Condition="!Exists('..\..\DeckX.Core\DeckX.Core.csproj')">
    <PackageReference Include="DeckX.Core" Version="1.1.1">
      <PrivateAssets>all</PrivateAssets>
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
  </ItemGroup>
```

### Why `<ExcludeAssets>runtime</ExcludeAssets>`?
`DeckX.Core.dll` is already loaded in memory by the host application (DeckX Control Studio). If your plugin bundles a duplicate copy of `DeckX.Core.dll` in its zip package, the .NET CLR assembly loader will encounter type mismatch collisions or `FileLoadException`. Therefore, `DeckX.Core` is strictly marked as a compile-time reference.

### Integrated Auto-Packer (`AutoPackageDeckXPlugin`)
The `.csproj` contains a custom MSBuild Target that triggers automatically after `dotnet build` or pressing Build in Visual Studio:
1. **Creates a clean staging directory** (`bin\staging\`).
2. **Copies** `plugin.json`, the compiled plugin `.dll`, and debug `.pdb`.
3. **Zips** the staging directory into a distribution package with the `.deckxplugin` extension:
   ```
   releases/DX8K.Plugin.SampleTemplate.deckxplugin
   ```
4. **Installs for Live Testing:** It copies the plugin directly into:
   ```
   %APPDATA%\DeckX\Plugins\com.dx8k.sampletemplate\
   ```
   This means whenever you compile in your IDE, the latest version of your plugin is immediately ready for DeckX Control Studio without manual copying.

---

## 5. Deep Dive: The Manifest File (`plugin.json`)

The manifest file is the entry point that DeckX Control Studio parses to register the plugin before loading any C# assembly.

```json
{
  "id": "com.dx8k.sampletemplate",
  "name": "DX8K Button Plugin Template",
  "version": "1.0.0",
  "author": "DeckX Developer",
  "description": "Sample reference template for creating custom C# button plugins...",
  "category": "Button Plugin Template",
  "targetDevice": "DX8K",
  "supportedDevices": [ "DX8K" ],
  "assembly": "DX8K.Plugin.SampleTemplate.dll",
  "actions": [ ... ],
  "defaultPage": { ... }
}
```

### Key Properties:
- **`id`**: Unique reverse-DNS identifier (e.g., `com.mycompany.myplugin`). Must match `IDeckXPlugin.Id`.
- **`assembly`**: The filename of the `.dll` produced by the C# compiler.
- **`targetDevice`**: Hardware model targeted (`DX8K` for 8-key decks).
- **`actions`**: The catalog of action buttons that appear in the DeckX Control Studio left sidebar for drag-and-drop customization.
- **`defaultPage`**: Defines an out-of-the-box 8-key page layout created automatically when a user imports your `.deckxplugin`. You can specify `"wallpaperPath": "assets/wallpaper.png"` (480x272 px) to automatically bundle and apply a custom hardware LCD background.

#### Custom Borders & Modern Styling in `defaultPage`:
```json
{
  "index": 1,
  "title": "STATE: ON",
  "actionType": "Plugin: Power Toggle",
  "pluginActionId": "sample.toggle_power",
  "pluginId": "com.dx8k.sampletemplate",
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

## 6. Deep Dive: Plugin Implementation (`SamplePlugin.cs`)

### Interface Contract (`IDeckXPlugin`)
Every button plugin must implement `IDeckXPlugin` from `DeckX.Core.Plugins`:

```csharp
public interface IDeckXPlugin
{
    string Id { get; }
    string Name { get; }
    string Description { get; }
    string Version { get; }
    string Author { get; }
    string Category { get; }
    string CategoryIconGeometry { get; }
    string? IconGeometry { get; }

    void OnInitialize(IDeckXPluginContext context);
    IEnumerable<ActionItemModel> GetActions();
    Task OnActionTriggeredAsync(string actionId, DeckKeyActionContext context);
    void OnShutdown();
}
```

---

### Vector SVG Icon System
DeckX uses standard SVG path data strings (`M... Z`) rather than rasterized PNG/BMP files. This ensures icons render crisply at any resolution, scale, and color on both the PC monitor and the deck's LCD:

```csharp
private const string PowerIcon = "M13 3h-2v10h2V3zm4.83 2.17l-1.42 1.42A6.92 6.92 0 0 1 19 12...";
```
> **Tip:** You can grab geometry strings from Lucide Icons, Material Design Icons, or Feather Icons SVG paths.

---

### Plugin Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Unloaded
    Unloaded --> Initialized: DeckX Loads Plugin -> OnInitialize(context)
    Initialized --> Running: RegisterLiveKey() / GetActions()
    Running --> ActionTriggered: Hardware Key Press -> OnActionTriggeredAsync()
    ActionTriggered --> Running: Key Updated / Async Handled
    Running --> Shutdown: Plugin Unloaded / App Closes -> OnShutdown()
    Shutdown --> [*]
```

1. **`OnInitialize(IDeckXPluginContext context)`**:
   Called once upon plugin load. Store the `_context` reference and register live key handlers.
2. **`GetActions()`**:
   Supplies the catalog of actions shown in the UI sidebar.
3. **`OnActionTriggeredAsync(string actionId, DeckKeyActionContext context)`**:
   Executed whenever a user taps a hardware key or clicks the software preview button.
4. **`OnShutdown()`**:
   Called when the plugin is disabled or DeckX closes. Unregister live keys and clear memory caches.

---

### Action Execution & Asynchronous Non-Blocking Flow

When a user taps a key, DeckX calls:
```csharp
public async Task OnActionTriggeredAsync(string actionId, DeckKeyActionContext context)
```

> [!WARNING]
> The host calling thread must **NEVER** be blocked with synchronous calls like `Thread.Sleep()`, synchronous `HttpClient.Get()`, or `Process.WaitForExit()`. Doing so will freeze the entire Avalonia UI and introduce hardware latency.

**Correct Pattern for Long-Running Operations:**
```csharp
case "sample.open_url":
    _ = Task.Run(() =>
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://github.com",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Plugin] Error: {ex.Message}");
        }
    });
    context.ShowAlert("Opening Browser...");
    break;
```

---

### Two-Way State Synchronization & Multi-Key Updates

What if pressing **Key #1** needs to update **Key #1** AND also update a status display on **Key #8**?

In `SamplePlugin`, this is achieved using `_context.TriggerKeyUpdate(...)`:
```csharp
case "sample.toggle_power":
    _isPowerActive = !_isPowerActive;
    
    // 1. Update the button that was pressed:
    UpdatePowerKey(context);
    
    // 2. Broadcast updates to any OTHER button on the page bound to this action:
    _context?.TriggerKeyUpdate("sample.toggle_power", UpdatePowerKey);
    
    // 3. Atomically update the Status Badge button (Key #8):
    _context?.TriggerKeyUpdate("sample.status_badge", UpdateStatusKey);
    break;
```

---

### The 8 Sample Reference Implementations

The template includes 8 distinct buttons demonstrating essential patterns:

| Action ID | Action Title | Pattern Demonstrated |
| :--- | :--- | :--- |
| `sample.toggle_power` | **Power Toggle** | Dynamic ON/OFF state with real-time background color swapping (`#10B981` Emerald ↔ `#EF4444` Crimson) and white border sync. |
| `sample.live_counter` | **Tap Counter** | High-frequency tap registration with immediate numeric LCD title update (`CLICKS: N`). |
| `sample.color_cycle` | **Color Cycler** | Iterating through an array of brand hex colors on each hardware tap. |
| `sample.live_clock` | **Live Clock Ticker** | Telemetry listener receiving 1-second ticks without user interaction (`DateTime.Now:HH:mm:ss`). |
| `sample.open_url` | **Open Web Link** | Asynchronous, non-blocking process launcher with toast feedback (`context.ShowAlert`). |
| `sample.hotkey_macro` | **Hotkey Macro** | Automation trigger demonstration without UI thread contention. |
| `sample.reset_state` | **Reset All** | Multi-key atomic reset using `TriggerKeyUpdate` across multiple action targets. |
| `sample.status_badge` | **Status Badge** | Passive telemetry indicator responding to system state changes. |

---

## 7. Hardware LCD Rendering API (`DeckKeyActionContext`)

The `DeckKeyActionContext` object passed into action triggers and live key delegates provides direct control over the button's visual representation:

```csharp
// Change button title text
ctx.SetTitle("LIVE STATUS");

// Toggle title label visibility (hide title for clean icon/image-only buttons)
ctx.SetShowTitle(false);

// Change title text color (HEX)
ctx.SetTitleColor("#00FF66");

// Change button background color (HEX)
ctx.SetBackgroundColor("#1E293B");

// Set or update custom button border (enabled, hexColor, thickness)
ctx.SetBorder(true, "#FFFFFF", 1.5);

// Set SVG vector icon
ctx.SetIcon(PowerIconSvgString);

// Set custom bitmap image (PNG/JPG)
ctx.SetIcon(null, @"assets\banner.png");

// Adjust icon scale (e.g., 50.0)
ctx.SetIconSize(50.0);

// Enable edge-to-edge full button image mode (92x96 pixels on DX8K hardware, frameless)
ctx.SetFullImageFill(true);

// Show a native toast alert on the desktop screen
ctx.ShowAlert("State changed successfully!");

// Show a modal system popup
ctx.ShowPopup("Alert", "Critical status update");
```

### Edge-to-Edge Full Button Image Mode (92x96 on DX8K)

For rich graphics (such as media album art, weather radar, camera previews, game stats, or custom themed button skins), plugins can activate **Full Image Fill**:

```csharp
// 1. Enable full bleed fill
ctx.SetFullImageFill(true);

// 2. Supply image path (PNG, JPG, BMP)
ctx.SetIcon(null, Path.Combine(pluginFolder, "assets", "album_art.png"));

// 3. Hide text title so graphic is completely uninhibited
ctx.SetShowTitle(false);

// 4. Disable border for seamless edge-to-edge aesthetics
ctx.SetBorder(false);
```

> **Hardware Memory & PSRAM Management:**  
> When `SetFullImageFill(true)` is invoked, the host DeckX engine center-crops and optimizes the image to the exact hardware button dimensions (92x96 pixels in RGB565 format). In firmware v2.1.4+, dynamic icon buffers are allocated directly in ESP32-S3 external PSRAM (SPIRAM) ensuring zero DRAM exhaustion even across unlimited profile pages!


### Dynamic SkiaSharp Canvas & Rich Status Cards (New in DeckX 1.3)

Beyond static icons and single-line labels, DeckX allows plugins to turn any button into a **programmable 92x96 mini-display** rendered via high-performance SkiaSharp graphics!

#### Option 1: Built-in Agent Status Cards (`SetStatusCard`)
Ideal for AI agent status, chat activity previews, build notifications, and GitHub commit trackers:

```csharp
ctx.SetStatusCard(new DeckKeyCardOptions
{
    IconGeometry = ChatIconSvgPath,    // Top-left vector icon
    IconColorHex = "#A1A1AA",          // Icon tint color
    IconSize = 18.0,                   // Icon size in pixels
    BadgeText = "+40 -8",              // Top-right status pill (e.g., diff, time, count)
    BadgeColorHex = "#4ADE80",         // Badge font color
    BadgeBackgroundHex = null,         // Optional badge background pill color
    BodyText = "Add more features from the PRD I have", // Multi-line auto-wrapping text
    BodyTextColorHex = "#F0FDF4",      // Body text color
    BodyFontSize = 10.5,               // Body font size
    MaxBodyLines = 3,                  // Maximum lines before ellipsis (default: 3)
    BackgroundColorHex = "#14532D",    // Card background fill
    BorderColorHex = "#16A34A",        // Card border color
    BorderWidth = 1.0,                 // Border thickness
    CornerRadius = 12.0f               // Modern rounded corner radius
});
```

#### Option 2: Custom SkiaSharp Canvas Rendering (`SetCanvasRenderer`)
For custom data visualizations, graphs, charts, circular progress rings, or audio visualizers directly on a single button:

```csharp
ctx.SetCanvasRenderer((SKCanvas canvas, SKRect bounds) =>
{
    // bounds is (0, 0, 92, 96) for standard DX8K buttons
    using var paint = new SKPaint
    {
        Color = SKColors.Cyan,
        StrokeWidth = 3,
        IsAntialias = true,
        Style = SKPaintStyle.Stroke
    };
    // Draw custom graphics, live audio bars, circular gauges, etc.
    canvas.DrawRoundRect(bounds, 10, 10, paint);
});

// Force immediate repaint on virtual canvas and hardware deck LCD
ctx.RequestRedraw();
```

> **Automatic Hardware LCD Sync:**  
> When a plugin sets a `CanvasRenderer` or `StatusCard`, DeckX automatically renders the SkiaSharp drawing directly into an RGB565 binary frame and streams it over the high-speed binary serial protocol to the physical DX8K ESP32 LCD screen! Single-line title collision is automatically suppressed.
---

## 8. Critical Performance Rules

### Rule 1: Never Block the UI Thread
Always offload disk I/O, database calls, network requests, and external process spawning to `Task.Run()` or `async/await`.

### Rule 2: Serial Flooding Prevention & Multi-Device Render Cache
The DX8K connects via USB Serial (typically 115200 or higher baud rate). If your plugin fires 60 visual updates per second when values haven't changed, the USB serial buffer will choke, leading to hardware latency and dropped packets.

#### ⚠️ Multi-Device Support Requirement
DeckX Control Studio supports **multiple simultaneous hardware controllers** (e.g. Device 1 on `COM8` and Device 2 on `COM6`). Because DeckX plugins are loaded as singletons shared across all connected devices:
- **Never key your render cache solely by `ctx.KeyIndex`!**
- If you index only by `ctx.KeyIndex`, updating a button on Device 1 will populate `_renderCache[0]`. When Device 2 attempts to render its button at index 0, it will find the state already in the cache and skip redrawing—leaving Device 2 out of sync!
- **Always scope your cache key by `ctx.DeviceSerial` + `ctx.KeyIndex`**.

`SamplePlugin.cs` implements a **Multi-Device Safe State Fingerprint Render Cache**:
```csharp
// Keyed by composite "{DeviceSerial}_{KeyIndex}" string:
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

    // If this specific device and button index already has this state and title, SKIP REDRAW!
    if (_renderCache.TryGetValue(cacheKey, out var last) 
        && last == fingerprint 
        && ctx.CurrentTitle == expectedTitle)
    {
        return;
    }

    _renderCache[cacheKey] = fingerprint;

    // Apply visual updates only when state actually changed:
    ctx.SetTitle(expectedTitle);
    ctx.SetBackgroundColor(_isPowerActive ? "#10B981" : "#EF4444");
    ctx.SetBorder(true, "#FFFFFF", 1.5);
    ctx.SetIcon(PowerIcon);
}
```
---

## 9. Step-by-Step: Building Your Own Custom Plugin

### Step 1: Copy and Rename the Project
1. Copy the `DX8K.Plugin.SampleTemplate` directory to `DX8K.Plugin.MyFeature`.
2. Rename `DX8K.Plugin.SampleTemplate.csproj` to `DX8K.Plugin.MyFeature.csproj`.

### Step 2: Configure `plugin.json`
Update:
- `"id"`: `"com.myusername.myfeature"`
- `"name"`: `"My Custom Feature"`
- `"assembly"`: `"DX8K.Plugin.MyFeature.dll"`
- Define your custom actions under `"actions"`.

### Step 3: Implement Your Actions in C#
1. Rename the class to `MyFeaturePlugin` and assign your metadata properties:
   ```csharp
   public string Id => "com.myusername.myfeature";
   public string Name => "My Custom Feature";
   ```
2. Implement your business logic in `OnActionTriggeredAsync`:
   ```csharp
   public async Task OnActionTriggeredAsync(string actionId, DeckKeyActionContext context)
   {
       if (actionId == "myfeature.mute_mic")
       {
           await ToggleMicrophoneMuteAsync();
           context.SetBackgroundColor("#EF4444");
           context.SetTitle("MUTED");
       }
   }
   ```

### Step 4: Build and Deploy
Run in your terminal:
```bash
dotnet build -c Release
```
Your package is automatically compiled and packaged into:
```
releases/DeckX.Plugin.MyFeature.deckxplugin
```
And copied to `%APPDATA%\DeckX\Plugins\com.myusername.myfeature\` for instant use in DeckX Control Studio!

---

## 10. Troubleshooting & Verification

| Issue | Cause | Solution |
| :--- | :--- | :--- |
| **Plugin does not appear in DeckX sidebar** | Manifest ID mismatch or invalid JSON. | Verify `plugin.json` has valid syntax and the `"assembly"` field matches the compiled `.dll` name. |
| **`TypeLoadException` or `FileLoadException` on launch** | `DeckX.Core.dll` was packaged into the `.deckxplugin` zip. | Ensure `<Private>false</Private>` and `<ExcludeAssets>runtime</ExcludeAssets>` are set on the `DeckX.Core` reference. |
| **Key updates lag or feel sluggish** | Redundant redraws or blocking synchronous calls. | Verify `Task.Run` is used for I/O and verify that `_renderCache` is bypassing identical frames. |
| **Icons look blurry or distorted** | Using raster PNG instead of SVG path. | Use standard vector geometry strings in `SetIcon(svgPath)` and specify `SetIconSize(50.0)`. |

---

## 🌐 Multi-Language Localization (i18n) & Anti-Clipping Guidelines

DeckX Control Studio includes built-in modular multi-language localization. Third-party developers can translate plugins, clock faces, and overlays without writing complex code.

### 1. Zero-Code JSON Language Packs (`locales/`)
Place your translation JSON dictionaries in a `locales/` directory inside your project:
```
YourPluginProject/
├── locales/
│   ├── en.json      # English (Default)
│   ├── si.json      # Sinhala (සිංහල)
│   ├── ja.json      # Japanese (日本語)
│   ├── de.json      # German (Deutsch)
│   └── es.json      # Spanish (Español)
├── plugin.json
└── YourPlugin.cs
```

**Sample `locales/en.json`:**
```json
{
  "Plugin_Power_Title": "Power Toggle",
  "Plugin_Power_Desc": "Toggles an ON/OFF state dynamically."
}
```

**Sample `locales/si.json`:**
```json
{
  "Plugin_Power_Title": "පවර් ටොගල්",
  "Plugin_Power_Desc": "සක්‍රිය/අක්‍රිය තත්ත්වය මාරු කරයි."
}
```

### 2. Accessing Localized Strings in C#
Call `LocalizationService.Instance.GetString(key, fallbackText)` anywhere in your plugin:
```csharp
using DeckX.Core.Services;

string title = LocalizationService.Instance.GetString("Plugin_Power_Title", "Power Toggle");
string desc  = LocalizationService.Instance.GetString("Plugin_Power_Desc", "Toggles an ON/OFF state dynamically.");
```
- **Automatic Fallback:** If a key or language file is not provided, DeckX automatically returns the fallback text.

### 3. Anti-Clipping & Text Truncation Guidelines
Different languages have varying word lengths (for example, German words are typically longer, while Sinhala script has distinct diacritics):
1. **Concise Action Titles:** Keep physical button titles short (1-2 words).
2. **Dynamic Skia Measuring:** When rendering custom canvas graphics with SkiaSharp, measure the text bounds before rendering:
   ```csharp
   float textWidth = paint.MeasureText(text);
   if (textWidth > maxAllowedWidth)
   {
       paint.TextSize *= (maxAllowedWidth / textWidth); // dynamically scale down to fit
   }
   ```
3. **Ellipsis & Wrapping:** Use text wrapping or ellipsis (`...`) for secondary descriptions so text never overlaps neighbouring UI elements.


### Operating System Compatibility Validation (`targetOs` / `supportedOs`)
DeckX Control Studio verifies the target operating system before importing or loading any package.
- **`targetOs`**: `"all"`, `"windows"`, `"linux"`, or `"macos"`.
- **`supportedOs`**: Array of supported platforms, e.g. `[ "windows", "linux", "macos" ]` or `[ "windows" ]`.

```json
{
  "targetDevice": "DX8K",
  "supportedDevices": [ "DX8K" ],
  "targetOs": "all",
  "supportedOs": [ "windows", "linux", "macos" ]
}
```

> [!IMPORTANT]
> If a plugin or extension relies on platform-specific APIs (such as Windows WinForms, COM, or Linux D-Bus), set `"targetOs": "windows"` or `"targetOs": "linux"`. DeckX will automatically prevent users on incompatible operating systems from installing it.


---

## 🛠️ Developer Mode & Interactive Diagnostic CLI Console

DeckX Control Studio includes a dedicated **Developer Mode** accessible via **Settings -> Developer Options**.

### 1. Enabling Developer Mode & CLI
1. Open **DeckX Control Studio Settings**.
2. Scroll to **Developer Options & Diagnostics**.
3. Toggle **Developer Mode** to **ON**.
4. Click **Launch Developer CLI** to open the real-time diagnostic terminal.

The Developer CLI displays real-time execution logs, serial device frames, exceptions, and allows you to run commands such as `help`, `status`, `plugins`, `devices`, `ping`, and `clear`.

### 2. Checking Developer Mode in Your Extension (C#)
Third-party extensions can verify whether Developer Mode is active to safely run test diagnostics, enable verbose logging, or restrict unfinished features:

```csharp
// Inside IDeckXPlugin.OnActionTriggeredAsync:
if (context.IsDeveloperMode)
{
    // Developer Mode is ON: Execute diagnostic routines or verbose logging
    context.ShowPopup("Debug Info", "Running in Developer Mode.");
    DeckX.Core.Services.DeveloperConsoleService.Log("Verbose diagnostics executed.", ConsoleLogLevel.Debug, "MyPlugin");
}
else
{
    // Developer Mode is OFF: Restrict debug features or notify the user
    context.ShowPopup("Developer Restriction", "Please enable Developer Mode in DeckX Settings to access this feature.");
}
```

### 3. Displaying Popup Alerts / Toasts from Plugins
Call `context.ShowPopup(title, message)` to show a native OS toast notification or modal alert directly from your plugin actions:
```csharp
_context?.ShowPopup("Plugin Alert", "Action executed successfully!");
```


---

## ⚙️ Embedded Custom Settings UI (Pure C# — Zero XAML)

DeckX Studio allows plugins to embed a rich, native settings view directly into the right sidebar panel when the plugin's dedicated page is active on the Control Pad.

### 1. Configure `plugin.json`
Set ""settings"": true in your manifest:
`json
{
  "id": "com.dx8k.sampletemplate",
  "name": "DX8K Button Plugin Template",
  "settings": true
}
`

### 2. Implement `CreateSettingsView()` in Pure C#
In your plugin class implementing IDeckXPlugin:
`csharp
public class MyPlugin : IDeckXPlugin
{
    public bool HasSettings => true;

    /// <summary>
    /// Creates the embedded settings view directly in pure C# (no XAML needed).
    /// Returns any Avalonia Control (e.g. StackPanel, Grid, UserControl).
    /// </summary>
    public object? CreateSettingsView()
    {
        return new SamplePluginSettingsView(_context);
    }
}
`

### 3. Build Your Settings Panel
You have full creative freedom to construct inputs using native Avalonia controls (StackPanel, TextBox, Slider, ToggleSwitch, Button, Border, etc.) entirely in C#:
`csharp
public class MyPluginSettingsView : StackPanel
{
    public MyPluginSettingsView(IDeckXPluginContext? context)
    {
        Spacing = 12;

        Children.Add(new TextBlock { Text = "Configuration", FontWeight = FontWeight.Bold });

        var apiKeyBox = new TextBox { Watermark = "Enter API Key..." };
        Children.Add(apiKeyBox);

        var soundToggle = new ToggleSwitch { Content = "Audio Feedback" };
        Children.Add(soundToggle);

        var saveBtn = new Button { Content = "Save Settings" };
        saveBtn.Click += (s, e) => { /* Persist configuration */ };
        Children.Add(saveBtn);
    }
}
`
No separate popup windows are needed. Everything renders seamlessly and natively inside DeckX Studio!


---

## Security, Permissions, Partner Verification, Licensing & Publishing

### 1. Partner ID & Auto-Detected Manifest Fields
When publishing to the **DeckX Partner Portal**, include these fields in your root manifest (`plugin.json` / `clock.json` / `overlay.json`):

```json
{
  "partnerId": "YOUR_PARTNER_ID",
  "targetDevice": "DX8K",
  "supportedDevices": ["DX8K"],
  "targetOs": "windows",
  "supportedOs": ["windows"],
  "permissions": ["network", "process", "filesystem"],
  "permissionReasons": {
    "network": "Communicates with the service API.",
    "process": "Detects or launches the companion desktop application.",
    "filesystem": "Reads local configuration or asset files."
  },
  "allowedDomains": ["api.example.com"]
}
```

- **`partnerId`**: Copy your **Partner ID** from the Partner Portal header. Both new submissions and updates validate that `partnerId` matches your authenticated Partner account.
- **Auto-Detected Fields**: When you upload `.deckxplugin` / `.deckxclock` / `.deckxoverlay`, the Partner Portal automatically extracts `version` (locked/read-only), `targetDevice`, `targetOs` / `supportedOs`, `permissions`, `permissionReasons`, `allowedDomains`, and computes the SHA-256 digest.
- **Organization Support Channel**: Configure your default Support Contact URL/Email and Button Label once in **Organization Profile** on the Partner Portal to auto-fill all submissions and updates.

### 2. Permissions & Pre-Load Binary Scanning
- `permissions` is a dynamic string array (`List<string>`) with no fixed limit. Standard capabilities are `"network"`, `"process"`, `"filesystem"`, `"bluetooth"`, and `"registry"` (custom names such as `"audio"`, `"usb"`, `"clipboard"` are also supported).
- Every permission declared in `permissions` **must** have a justification in `permissionReasons`. Declaring `"network"` also enables `allowedDomains`.
- DeckX Control Studio scans your compiled `.dll` metadata **before** `Assembly.Load()`. Any undeclared sensitive capability blocks loading.

### 3. Bundled `license/` Folder & Scroll-to-Agree Consent
- Include a `license/` folder (e.g., `license/LICENSE.txt`, `license/LICENSE.en.txt`, `license/LICENSE.si.txt`) in your `.csproj` staging output.
- During installation or import, DeckX Control Studio loads the license into the consent dialog and requires scrolling to the bottom and checking **"I have read and agree to the license terms"** before installing. Consent records are persisted in `%APPDATA%\DeckX\plugin_licenses.json`.

### 4. Offline ECDSA Signing & Developer Mode Sideloading
- Approved Marketplace downloads include an embedded PKZIP `DECKXSIG` ECDSA P-256 signature verified **100% offline** by DeckX Control Studio.
- Unsigned local builds (e.g. direct Visual Studio builds) are **blocked** when Developer Mode is OFF. Enable **Developer Mode** in DeckX Settings to sideload unsigned local builds (displayed with an unofficial package warning).
