# DX8K Standby Clock Face Architecture & Developer Deep Dive

> **Target Platform:** DeckX Control Studio (.NET 8 / SkiaSharp 2D Graphics / DX8K Hardware Deck)  
> **Package / Library:** `DeckX.Core` (v1.1.1+)  
> **Template:** `DX8K.ClockFace.SampleTemplate`  
> **Target Display:** DX8K Screensaver / Standby Display Surface  
> **Distribution Format:** `.deckxclock`

---

## 📑 Table of Contents
1. [Overview: What is a DeckX Clock Face?](#1-overview-what-is-a-deckx-clock-face)
2. [Standby Lifecycle & State Machine](#2-standby-lifecycle--state-machine)
3. [Package Structure Anatomy (`.deckxclock`)](#3-package-structure-anatomy-deckxclock)
4. [Deep Dive: Project Configuration & Auto-Packer (`.csproj`)](#4-deep-dive-project-configuration--auto-packer-csproj)
5. [Deep Dive: The Clock Manifest (`clock.json`)](#5-deep-dive-the-clock-manifest-clockjson)
6. [Deep Dive: The `IDeckXClockFace` Interface](#6-deep-dive-the-ideckxclockface-interface)
7. [SkiaSharp Rendering Engine (`RenderPreview`)](#7-skiasharp-rendering-engine-renderpreview)
   - [OLED Deep-Dark Aesthetics & Corner Ticks](#oled-deep-dark-aesthetics--corner-ticks)
   - [Central Clock & Measured Text Positioning](#central-clock--measured-text-positioning)
   - [Dynamic Seconds Indicator & AM/PM Badges](#dynamic-seconds-indicator--ampm-badges)
   - [Top Capsule Weather Badge](#top-capsule-weather-badge)
8. [High-Performance Settings Caching](#8-high-performance-settings-caching)
   - [Why You Must Never Call `File.ReadAllText` in the Render Loop](#why-you-must-never-call-filereadalltext-in-the-render-loop)
   - [The 2-Second Throttle Cache Pattern](#the-2-second-throttle-cache-pattern)
9. [Integrated GUI Settings Dialog (`SettingsWindow.cs`)](#9-integrated-gui-settings-dialog-settingswindowcs)
   - [STA Thread Spawning](#sta-thread-spawning)
   - [Dark-Themed WinForms Architecture](#dark-themed-winforms-architecture)
   - [Atomic JSON Serialization](#atomic-json-serialization)
10. [Step-by-Step: Building Your Own Clock Face](#10-step-by-step-building-your-own-clock-face)
11. [Troubleshooting & Verification](#11-troubleshooting--verification)

---

## 1. Overview: What is a DeckX Clock Face?

When a DeckX hardware device (such as the **DX8K Control Pad**) is idle or placed into **Standby Mode**, the display switches from macro buttons to a full-screen screensaver known as a **Clock Face**.

A Clock Face plugin is a single C# DLL compiled into a self-contained `.deckxclock` package. It provides:
- **Real-Time Standby Rendering:** Vector graphics drawn using **SkiaSharp** at crisp resolutions.
- **Integrated Weather & Telemetry:** Displays current time, date, local weather status, temperature, and custom metrics.
- **Embedded Settings Window:** When a user clicks the Settings (⚙) gear icon on your card in the DeckX Control Studio Gallery, your DLL launches its own native configuration window.

```
   ┌────────────────────────────────────────────────────────┐
   │                  PHYSICAL DX8K DECK                    │
   │                                                        │
   │       ┌─ 28°C Clear  •  COLOMBO ─────────┐             │
   │                                                        │
   │                  14:32:05                              │
   │                                                        │
   │            Sunday, October 18, 2026                    │
   │                                                        │
   └───────────────────────────▲────────────────────────────┘
                               │ USB Serial Packet Stream
   ┌───────────────────────────▼────────────────────────────┐
   │                 DECKX CONTROL STUDIO                   │
   │              (Screensaver Standby Host)                │
   │                                                        │
   │   ┌────────────────────────────────────────────────┐   │
   │   │             Clock Face Plugin Host             │   │
   │   │  - Loads *.deckxclock DLLs                     │   │
   │   │  - Fires RenderPreview() once per second       │   │
   │   │  - Invokes OpenSettings() on gear icon click   │   │
   │   └───────────────────────▲────────────────────────┘   │
   └───────────────────────────┼────────────────────────────┘
                               │ In-Process Assembly Boundary
   ┌───────────────────────────▼────────────────────────────┐
   │            DX8K.ClockFace.SampleTemplate               │
   │                                                        │
   │  • SampleClockFace.cs      (IDeckXClockFace)           │
   │  • SettingsWindow.cs       (Dark Avalonia Dialog)      │
   │  • settings.json           (User Config State)         │
   │  • clock.json              (Package Manifest)          │
   └────────────────────────────────────────────────────────┘
```

---

## 2. Standby Lifecycle & State Machine

```mermaid
stateDiagram-v2
    [*] --> StandbyInactive: Deck in active use (Macro grid visible)
    StandbyInactive --> StandbyActive: Idle timeout reached / Standby button tapped
    StandbyActive --> RenderLoop: DeckX Host loads Clock Face -> OnInitialize(packageDir)
    
    state RenderLoop {
        [*] --> CheckSettingsCache
        CheckSettingsCache --> ExecuteSkiaSharp: Throttled cached read (2s)
        ExecuteSkiaSharp --> SendFrameToHardware: RenderPreview(canvas, width, height, time)
        SendFrameToHardware --> [*]: Wait next tick
    }

    StandbyActive --> SettingsOpened: User clicks ⚙ in DeckX Studio
    SettingsOpened --> SettingsSaved: SettingsWindow.Show() (Avalonia UI Thread)
    SettingsSaved --> StandbyActive: Writes settings.json -> Cache refreshed

    StandbyActive --> StandbyInactive: Physical touch / Button pressed / Wake deck
```

---

## 3. Package Structure Anatomy (`.deckxclock`)

A `.deckxclock` file is a ZIP archive containing everything required to render the clock face and manage its user settings:

```
DX8K.ClockFace.SampleTemplate/
│
├── DX8K.ClockFace.SampleTemplate.csproj   # MSBuild SDK project with auto-packager
├── clock.json                             # Package manifest (specifies DLL entry point & metadata)
├── settings.json                          # Default user configuration contract
├── preview.png                            # 16:9 thumbnail for the DeckX card gallery
├── SampleClockFace.cs                     # Main class implementing IDeckXClockFace & SkiaSharp HUD
├── SettingsWindow.cs                      # Cross-platform dark Avalonia GUI settings dialog
├── README.md                              # Quick-start summary
├── DEVELOPER_GUIDE.md                     # This deep-dive architecture document
├── DX8K_ClockFace_Developer_Guide.pdf     # Graphical reference guide
└── libs/
    └── DeckX.Core.dll                     # Standalone API contract reference
```

---

## 4. Deep Dive: Project Configuration & Auto-Packer (`.csproj`)

The project targets cross-platform **`net8.0`** (Windows, Linux, and macOS) using **Avalonia** (`PrivateAssets="all"`, provided at runtime by DeckX Control Studio):

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <UseWindowsForms>false</UseWindowsForms> <!-- Cross-platform Avalonia -->
    <!-- Cross-platform Avalonia UI -->
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <!-- Dual-Resolution: References project in solution if present, or official NuGet package -->
  <!-- Reference official DeckX.Core SDK NuGet package (check for latest updates before building) -->
  <ItemGroup>
    <PackageReference Include="DeckX.Core" Version="1.3.4">
      <PrivateAssets>all</PrivateAssets>
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
  </ItemGroup>
```

### Auto-Packer Target (`AutoPackageDeckXClock`)
Upon running `dotnet build -c Release` (or pressing `Ctrl + Shift + B` in VS Code):
1. Compiles the C# DLL: `DX8K.ClockFace.SampleTemplate.dll`.
2. Gathers `clock.json`, `settings.json`, `preview.png`, `locales/`, `license/`, and the DLL into `bin\staging\`.
3. Creates a `releases/` folder inside your project directory and packages:
   ```
   releases/DX8K.ClockFace.SampleTemplate.deckxclock
   ```
   To test locally, enable **Developer Mode** in DeckX Settings and import the `.deckxclock` file in DeckX Control Studio.

---

## 5. Deep Dive: The Clock Manifest (`clock.json`)

```json
{
  "$schema": "https://deckx.app/schemas/clock-face.schema.json",
  "id": "com.dx8k.sample.clockface",
  "name": "Sample Standby Clock & Weather",
  "author": "DeckX Developer Community",
  "version": "1.0.0",
  "description": "Standalone clock & weather standby face implemented as a single C# DLL plugin with integrated Settings UI window.",
  "assembly": "DX8K.ClockFace.SampleTemplate.dll",
  "preview": "preview.png",
  "settings": true,
  "layout": "custom",
  "targetDevice": "DX8K",
  "resolution": {
    "width": 800,
    "height": 480
  },
  "tags": [ "clock", "weather", "plugin", "dll", "standby" ]
}
```

### Complete `clock.json` Field Reference

| Field | Type | Description |
| :--- | :--- | :--- |
| `$schema` | `string` | JSON schema URI (`https://deckx.app/schemas/clock-face.schema.json`) for IDE validation & autocomplete. |
| `id` | `string` | Unique identifier. For **Marketplace / Partner Portal** submissions, you **must** use the package ID assigned by the **[DeckX Partner Portal](https://deckx.com.lk/partners)** (arbitrary custom IDs cannot be used for store releases). For **local development & sideloading**, you may use any custom reverse-DNS ID. Read automatically from manifest JSON (`DeckX.Core` `1.3.4+`). |
| `partnerId` | `string` | Optional Partner Portal publisher ID (verified when publishing to DeckX Marketplace). |
| `name` | `string` | Display name shown in the Screen Saver / Standby Clock gallery. |
| `author` | `string` | Developer or organization name. |
| `version` | `string` | Semantic version (`Major.Minor.Patch`, e.g. `1.0.0`). |
| `description` | `string` | Short summary of the clock face features. |
| `assembly` | `string` | Exact filename of the compiled `.dll` (e.g. `DX8K.ClockFace.SampleTemplate.dll`). |
| `preview` | `string` | Relative path to the preview thumbnail image (`preview.png`). |
| `settings` | `bool` | When `true`, DeckX displays the ⚙ gear button on the gallery card to call `OpenSettings()`. |
| `layout` | `string` | Layout mode (`"custom"` for C# SkiaSharp-rendered clock faces). |
| `targetDevice` | `string` | Intended hardware deck model (`DX8K`). |
| `resolution` | `object` | Target canvas dimensions (`width`, `height`, e.g. `800` × `480`). |
| `tags` | `string[]` | Search/filter keywords for the gallery and Marketplace (e.g. `["clock", "weather", "standby"]`). |
| `targetOs` | `string` | Primary OS target (`"windows"`, `"linux"`, `"macos"`, or `"all"`). |
| `supportedOs` | `string[]` | Supported OS list (e.g. `["windows"]`). |
| `permissions` | `string[]` | Declared capabilities (e.g. `["network"]` to fetch weather data). |
| `permissionReasons` | `object` | Justification string for each declared permission (shown to users on install). |
| `allowedDomains` | `string[]` | Network domains allowed when `"network"` permission is declared (e.g. `["api.open-meteo.com"]`). |

---

## 6. Deep Dive: The `IDeckXClockFace` Interface

Every Standby Clock Face must implement `IDeckXClockFace` from `DeckX.Core.Plugins`:

```csharp
public interface IDeckXClockFace
{
    string Id { get; }
    string Name { get; }
    string Author { get; }
    string Version { get; }
    string Description { get; }

    bool HasSettings { get; }

    void OnInitialize(string packageDirectory);
    void RenderPreview(SKCanvas canvas, int width, int height, DateTime currentTime);
    void OpenSettings();
    void OnShutdown();
}
```

### Method Responsibilities:
1. **`OnInitialize(string packageDirectory)`**:
   Called when DeckX loads the clock face. Stores the path to `settings.json` and loads initial user settings into memory.
2. **`RenderPreview(SKCanvas canvas, int width, int height, DateTime currentTime)`**:
   The heartbeat of the screensaver. Called once per second with the active display resolution and current local time.
3. **`OpenSettings()`**:
   Invoked when the user clicks the ⚙ Settings button in DeckX Control Studio. Spawns the custom settings dialog.
4. **`OnShutdown()`**:
   Fired when the user switches to a different clock face or closes DeckX. Use for disposing unmanaged resources or stopping timers.

---

## 7. SkiaSharp Rendering Engine (`RenderPreview`)

`RenderPreview` provides an empty `SKCanvas` with the specified `width` and `height`. 

### OLED Deep-Dark Aesthetics & Corner Ticks
To maximize contrast on physical LCD and OLED panels, start with deep blacks and subtle cyber accents:

```csharp
// 1. Deep OLED Background
canvas.Clear(new SKColor(8, 10, 16));

// 2. Corner Decorative Accent Ticks
using var tickPaint = new SKPaint
{
    Color = accentColor.WithAlpha(140),
    StrokeWidth = 2.0f,
    Style = SKPaintStyle.Stroke,
    IsAntialias = true
};
const float tickLen = 14f;
// Top-Left corner:
canvas.DrawLine(16, 16, 16 + tickLen, 16, tickPaint);
canvas.DrawLine(16, 16, 16, 16 + tickLen, tickPaint);
```

---

### Central Clock & Measured Text Positioning
Rather than hardcoding arbitrary coordinates, measure string dimensions using `paint.MeasureText(text)` to ensure perfect horizontal centering:

```csharp
bool is12H = _cachedClockFormat.Equals("12h", StringComparison.OrdinalIgnoreCase);
string timeFormat = is12H ? "hh:mm" : "HH:mm";
string timeStr = currentTime.ToString(timeFormat);

using var timePaint = new SKPaint
{
    Color = SKColors.White,
    TextSize = 92f,
    IsAntialias = true,
    FakeBoldText = true,
    TextAlign = SKTextAlign.Center
};

float centerY = height / 2.0f + 20f;
canvas.DrawText(timeStr, width / 2.0f, centerY, timePaint);
```

---

### Dynamic Seconds Indicator & AM/PM Badges
To place the seconds indicator `:ss` immediately to the right of the hour:minute text without overlapping:

```csharp
if (_cachedShowSeconds)
{
    using var secPaint = new SKPaint
    {
        Color = accentColor,
        TextSize = 22f,
        IsAntialias = true,
        FakeBoldText = true,
        TextAlign = SKTextAlign.Left
    };
    
    // Calculate the right edge of the centered time text:
    float textHalfWidth = timePaint.MeasureText(timeStr) / 2.0f;
    float secX = width / 2.0f + textHalfWidth + 6;
    float secY = centerY - 28;

    canvas.DrawText(currentTime.ToString(":ss"), secX, secY, secPaint);
}
```

---

### Top Capsule Weather Badge
To render a floating pill badge at the top:
```csharp
float badgeW = 260, badgeH = 28;
var badgeRect = new SKRoundRect(
    new SKRect(width / 2.0f - badgeW / 2.0f, 22, width / 2.0f + badgeW / 2.0f, 22 + badgeH), 
    14, 14
);

// Draw Background Pill
using var badgeBg = new SKPaint { Color = new SKColor(16, 20, 30), IsAntialias = true };
canvas.DrawRoundRect(badgeRect, badgeBg);

// Draw Subtle Accent Border
using var badgeBorder = new SKPaint 
{ 
    Color = accentColor.WithAlpha(100), 
    Style = SKPaintStyle.Stroke, 
    StrokeWidth = 1.2f, 
    IsAntialias = true 
};
canvas.DrawRoundRect(badgeRect, badgeBorder);

// Draw Centered Weather String
string weatherStr = $"28°C Clear  •  {_cachedCity.ToUpperInvariant()}";
canvas.DrawText(weatherStr, width / 2.0f, 40.5f, badgeTextPaint);
```

---

## 8. High-Performance Settings Caching

### Why You Must Never Call `File.ReadAllText` in the Render Loop
`RenderPreview` executes continuously (typically once per second or faster). If you read `settings.json` from the hard drive or SSD on every single tick:
- High disk I/O and battery drain on laptops.
- File lock contention if the Settings dialog attempts to save while the render loop is reading.
- Dropped frames and micro-stutters.

---

### The 2-Second Throttle Cache Pattern
`SampleClockFace.cs` implements an in-memory cache with a 2-second timestamp gate:

```csharp
private DateTime _lastSettingsCheck = DateTime.MinValue;

private void RefreshSettingsCache()
{
    if (string.IsNullOrEmpty(_packageDirectory)) return;

    // Check disk at most once every 2 seconds:
    if ((DateTime.UtcNow - _lastSettingsCheck).TotalSeconds < 2) return;
    _lastSettingsCheck = DateTime.UtcNow;

    try
    {
        string path = Path.Combine(_packageDirectory, "settings.json");
        if (File.Exists(path))
        {
            string json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            
            if (root.TryGetProperty("city", out var c)) _cachedCity = c.GetString()!;
            if (root.TryGetProperty("accentColor", out var a)) _cachedAccentColor = a.GetString()!;
            // ... cached in private memory fields!
        }
    }
    catch { /* Ignore momentary file lock collisions */ }
}
```

---

## 9. Integrated GUI Settings Dialog (`SettingsWindow.cs`)

DeckX does not force developers into rigid, XML-based settings schemas. You can build any user interface you want inside `SettingsWindow.cs`.

### STA Thread Spawning
Because DeckX Control Studio runs on its own UI thread (Avalonia UI), any WinForms window must be spawned on a dedicated background thread initialized with the **Single-Threaded Apartment (STA)** model:

```csharp
public void OpenSettings()
{
    var thread = new Thread(() =>
    {
        try
        {
            SettingsWindow.ShowDialog(_packageDirectory);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ClockFace] Error showing settings: {ex.Message}");
        }
    });

    thread.SetApartmentState(ApartmentState.STA); // MANDATORY for WinForms!
    thread.IsBackground = true;
    thread.Start();
}
```

---

### Dark-Themed WinForms Architecture
`SettingsWindow.cs` configures a dark palette matching DeckX Studio:
- **Form Background:** `#101118` (Deep Charcoal)
- **Header Panel:** `#161822` (Dark Slate)
- **Inputs & Dropdowns:** `#1E202E` with white text
- **Accent Button:** `#00FFCC` (Neon Cyan) or customizable preset buttons

---

### Atomic JSON Serialization
When the user clicks **Save & Apply Changes**, the dialog serializes the updated fields back into `settings.json` using `System.Text.Json`:

```csharp
var jsonObject = new JsonObject
{
    ["city"] = cityBox.Text.Trim(),
    ["temperatureUnit"] = unitCombo.SelectedItem?.ToString() ?? "C",
    ["clockFormat"] = formatCombo.SelectedItem?.ToString() ?? "24h",
    ["showSeconds"] = secondsCheck.Checked,
    ["accentColor"] = activeAccentHex
};

string updatedJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
File.WriteAllText(settingsPath, updatedJson);

form.Close();
```
Within 2 seconds, the `RefreshSettingsCache()` pattern picks up the new colors and parameters automatically!

---

## 10. Step-by-Step: Building Your Own Clock Face

### Step 1: Copy and Rename the Project
1. Copy the `DX8K.ClockFace.SampleTemplate` folder and rename it (e.g., `DX8K.ClockFace.RetroFlip`).
2. Rename `DX8K.ClockFace.SampleTemplate.csproj` to `DX8K.ClockFace.RetroFlip.csproj`.

### Step 2: Configure `clock.json`
Update:
- `"id"`: `"com.myusername.retroflip"`
- `"name"`: `"Retro Split-Flap Standby Clock"`
- `"assembly"`: `"DX8K.ClockFace.RetroFlip.dll"`

### Step 3: Implement Custom SkiaSharp Visuals
Open `SampleClockFace.cs` and rename the class to `RetroFlipClockFace`. In `RenderPreview`:
- Draw retro split-flap cards with horizontal center score lines.
- Or draw an analog dial with hour, minute, and second sweep needles using trigonometric angles (`Math.Cos`, `Math.Sin`).

### Step 4: Build and Verify
Run in your terminal:
```bash
dotnet build -c Release
```
The auto-packer generates:
```
releases/DX8K.ClockFace.RetroFlip.deckxclock
```
Open **DeckX Control Studio** (with Developer Mode enabled for unsigned local builds), import the `.deckxclock` package, go to **Standby Screensaver Gallery**, and select your new clock face!

---

## 11. Troubleshooting & Verification

| Issue | Cause | Solution |
| :--- | :--- | :--- |
| **Settings (⚙) button is missing in DeckX Gallery** | `HasSettings` is false or `"settings": false` in `clock.json`. | Ensure `public bool HasSettings => true;` in C# and `"settings": true` in `clock.json`. |
| **Settings dialog crashes on launch** | Thread apartment state is not STA. | Ensure `thread.SetApartmentState(ApartmentState.STA)` is called before `thread.Start()`. |
| **Settings changes don't take effect immediately** | File cache throttle or wrong directory. | Verify `packageDirectory` passed to `OnInitialize` matches the path where `settings.json` was saved. |
| **Clock text overflows on smaller displays** | Hardcoded text positions instead of proportional coordinates. | Use `timePaint.MeasureText(...)` and relative coordinate calculations (`width / 2.0f`, `height / 2.0f`). |
| **High disk activity during standby** | Reading `settings.json` on every frame tick. | Implement the 2-second throttle cache pattern shown in Section 8. |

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
    System.Diagnostics.Debug.WriteLine("[Plugin:MyClock] Debug: Verbose diagnostics executed.");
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

- **`partnerId`**: Create an account at **[DeckX Partner Portal](https://deckx.com.lk/partners)** (`https://deckx.com.lk/partners`), copy your **Partner ID** from the Partner Portal header, and set it in `clock.json`. Both new submissions and updates validate that `partnerId` matches your authenticated Partner account.
- **Update Version Before Publishing:** Always **increment `"version"`** in `clock.json` (e.g., `"1.0.0"` → `"1.0.1"`) before running `dotnet build -c Release` for a new publishable release.
- **Category & Partner Review:** Upload the `.deckxclock` package from your project's `releases/` folder under the appropriate **category** on **https://deckx.com.lk/partners**. Every release goes through a **Partner Review** before it is published publicly on the DeckX Marketplace.
- **Auto-Detected Fields**: When you upload `.deckxplugin` / `.deckxclock` / `.deckxoverlay`, the Partner Portal automatically extracts `version` (locked/read-only), `targetDevice`, `targetOs` / `supportedOs`, `permissions`, `permissionReasons`, `allowedDomains`, and computes the SHA-256 digest.
- **Organization Support Channel**: Configure your default Support Contact URL/Email and Button Label once in **Organization Profile** on the Partner Portal to auto-fill all submissions and updates.

### 2. Permissions & Pre-Load Binary Scanning
- `permissions` is a dynamic string array (`List<string>`) with no fixed limit. Standard recognized capabilities are `"network"`, `"process"`, `"filesystem"`, `"bluetooth"`, `"registry"`, `"audio"`, `"input"`, and `"browser"`.
- Every permission declared in `permissions` **must** have a justification in `permissionReasons`. Declaring `"network"` also enables `allowedDomains`.
- DeckX Control Studio scans your compiled `.dll` metadata **before** `Assembly.Load()`. Any undeclared sensitive capability blocks loading.

### 3. Bundled `license/` Folder & Scroll-to-Agree Consent
- Include a `license/` folder (e.g., `license/LICENSE.txt`, `license/LICENSE.en.txt`, `license/LICENSE.si.txt`) in your `.csproj` staging output.
- During installation or import, DeckX Control Studio loads the license into the consent dialog and requires scrolling to the bottom and checking **"I have read and agree to the license terms"** before installing. Consent records are persisted in `%APPDATA%\DeckX\plugin_licenses.json`.

### 4. Offline ECDSA Signing & Developer Mode Sideloading
- Approved Marketplace downloads include an embedded PKZIP `DECKXSIG` ECDSA P-256 signature verified **100% offline** by DeckX Control Studio.
- Unsigned local builds (e.g. direct Visual Studio builds) are **blocked** when Developer Mode is OFF. Enable **Developer Mode** in DeckX Settings to sideload unsigned local builds (displayed with an unofficial package warning).


---

## DeckX.Core NuGet SDK & Local Testing (Developer Mode)

- **Build Against Official `DeckX.Core` NuGet Package:** Every template builds against the official **[DeckX.Core NuGet package](https://www.nuget.org/packages/DeckX.Core/)** (`https://www.nuget.org/packages/DeckX.Core/`). Before building, **check for `DeckX.Core` NuGet updates** and update to the latest version (`dotnet add package DeckX.Core`) so your clock face uses the latest SDK APIs.
- **Testing Local Builds Without `partnerId`:** Normal mode only imports signed releases published through the Partner Portal. To test unsigned local builds (without `partnerId` / Marketplace signing), open **Settings** in **DeckX Control Studio**, turn ON **Developer Mode** (and **Developer CLI** if you want real-time diagnostic logs), and then import your `.deckxclock` from the project's `releases/` folder.

---

### Supported Permissions & Security Scanning
Every sensitive capability detected in your compiled `.dll` by DeckX's pre-load binary scanner **must** be declared in `"permissions"` with a clear justification in `"permissionReasons"`:

| Permission | Display Title | Detected APIs / Usage | Companion Manifest Field |
| :--- | :--- | :--- | :--- |
| `"network"` | Network & Internet Access | `HttpClient`, `HttpMessageInvoker`, `System.Net.Sockets`, `System.Net.WebSockets`, `WebClient`, `HttpWebRequest`, `WebRequest` | `"allowedDomains": [...]` |
| `"process"` | Launch External Apps / Processes | `System.Diagnostics.Process` (launching/inspecting apps & URLs) | — |
| `"filesystem"` | File System Access | `Environment.SpecialFolder`, `Environment.GetFolderPath`, `Path.GetTempPath`, `Path.GetTempFileName` (writing outside your package directory) | `"externalDataPaths": [...]` |
| `"bluetooth"` | Bluetooth Device Access | `Windows.Devices.Bluetooth`, `InTheHand.Net` | — |
| `"registry"` | Windows Registry Access | `Microsoft.Win32.Registry` | — |
| `"audio"` | Audio & Microphone Access | Audio output / microphone / sound capture capabilities | — |
| `"input"` | Keyboard / Mouse Input Simulation | Simulating keyboard hotkeys, keystrokes, or mouse input | — |
| `"browser"` | Browser Bridge Access | `BrowserBridgeService` (Chrome/Edge extension bridge) | `"requiresBrowserExtension": true`, `"browserDomains": [...]` |

Example in manifest JSON:
```json
"permissions": ["network", "process"],
"permissionReasons": {
  "network": "Fetches live data from api.example.com.",
  "process": "Inspects or launches a companion desktop process."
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


---

## Data Storage, User Isolation & Backup Rules

- **Always store all runtime data, settings, cached images, and temp files inside your clock face's own package directory** (e.g., `Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!, "data")`).
- **Never** hardcode `%AppData%\DeckX\...`, `Documents`, or `%Temp%` paths.
- Storing everything inside the package's own directory guarantees **per-user account isolation**, **automatic Export/Restore Backup**, and **clean uninstall**.


---

## Out-of-Process Sandbox & OS-Level Security Rules

Pure SkiaSharp **`IDeckXClockFace`** packages (DLLs that do **not** reference `Avalonia.Controls`) run inside an isolated **`DeckX.PluginHost`** worker process. `RenderPreview` draws to an offscreen bitmap (clamped to max `1920×1080`) and sends PNG frames back to DeckX Studio over JSON IPC.

### 1. OS-Level Isolation
- **Windows (escalation order):**
  1. **AppContainer (`CapabilityCount = 0`):** Kernel-blocks **all network access**, user profile folders, and `HKCU\Software\...` registry writes. Writable access is granted **only** to the clock face's own `packageDirectory`.
  2. **Low Integrity Level (`S-1-16-4096`):** Fallback if AppContainer is unavailable.
  3. **Job Object Fallback:** Automatic fallback if the OS loader rejects restricted tokens (e.g. `0xC0000142`).
  - Enforced **Job Object** limits: **512 MB RAM cap**, `BELOW_NORMAL` CPU priority, `DIE_ON_UNHANDLED_EXCEPTION`, `KILL_ON_JOB_CLOSE`, `ACTIVE_PROCESS_LIMIT = 1` (no spawning child processes), and UI restrictions (clipboard, system parameters, display settings, global atoms, `ExitWindows` blocked).
- **Linux:**
  - When `bubblewrap` (`bwrap`) is available (outside Flatpak), runs with `--unshare-pid`, `--unshare-net`, read-only system/plugin dirs, and writable access only to the package directory.
- **Worker Caching:** Each clock face DLL runs in **one cached worker process** (reused across re-scans).

### 2. Timeouts & Limits
- **Render timeout:** `2s` per `RenderPreview` frame (falls back to last cached frame if exceeded).
- **Max render size:** `1920 × 1080`.
- **Memory (RAM):** `512 MB` max per worker process.

### 3. In-Process Exception
- Clock face packages that open a custom Avalonia UI `SettingsWindow` (`Avalonia.Controls`, such as this template's `SettingsWindow.cs`) currently run **in-process** so the settings window can be displayed directly.
- Always store settings, caches, and assets inside your clock face's own `packageDirectory` (`OnInitialize(string packageDirectory)`).


---

## Project Templates (`DeckX.Templates`)

### Quick Start via `dotnet new` (No Visual Studio Required)
```bash
dotnet new install DeckX.Templates
dotnet new deckx-clock -n MyClock
dotnet build -c Release
```
- Automatically sets `"id": "com.deckx.myclock"` in `clock.json` and outputs `releases/MyClock.deckxclock`.
- Keep templates and docs synced with `dotnet new update` — see [GETTING_STARTED_TEMPLATES.md](../../GETTING_STARTED_TEMPLATES.md) for all 6 templates.
