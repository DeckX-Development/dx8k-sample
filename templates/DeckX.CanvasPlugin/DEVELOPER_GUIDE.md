# DX8K Canvas Plugin Architecture & Developer Deep Dive

> **Target Platform:** DeckX Control Studio (.NET 8 / SkiaSharp 2D Graphics / DX8K Hardware Deck)  
> **Package / Library:** `DeckX.Core` (v1.1.1+)  
> **Template:** `DX8K.Plugin.CanvasSampleTemplate`  
> **Target Display:** 480x272 4.3" Capacitive Touch Display (DX8K Control Pad)

---

## ?? Table of Contents
1. [What is a DeckX Canvas Plugin?](#1-what-is-a-deckx-canvas-plugin)
2. [Architectural Comparison: Button Plugin vs. Canvas Plugin](#2-architectural-comparison-button-plugin-vs-canvas-plugin)
3. [Hardware & Screen Specifications](#3-hardware--screen-specifications)
4. [Communication & Rendering Pipeline](#4-communication--rendering-pipeline)
5. [Project Structure Anatomy](#5-project-structure-anatomy)
6. [Deep Dive: Project Configuration & Auto-Packer (`.csproj`)](#6-deep-dive-project-configuration--auto-packer-csproj)
7. [Deep Dive: The Canvas Manifest (`plugin.json`)](#7-deep-dive-the-canvas-manifest-pluginjson)
8. [Deep Dive: Implementation (`CanvasSamplePlugin.cs`)](#8-deep-dive-implementation-canvassampleplugincs)
   - [The `IDeckXCanvasPlugin` Interface Contract](#the-ideckxcanvasplugin-interface-contract)
   - [Event-Driven vs. Continuous Streaming Mode](#event-driven-vs-continuous-streaming-mode)
   - [Zero-Allocation Touch Hit-Testing (`SKRect`)](#zero-allocation-touch-hit-testing-skrect)
   - [The 6 Interactive Widgets Demonstrated](#the-6-interactive-widgets-demonstrated)
9. [Mastering SkiaSharp 2D Rendering for DX8K](#9-mastering-skiasharp-2d-rendering-for-dx8k)
   - [Anti-Aliasing & Color Management](#anti-aliasing--color-management)
   - [Cards & Rounded Rectangles](#cards--rounded-rectangles)
   - [Radial Arc Gauges with `DrawArc`](#radial-arc-gauges-with-drawarc)
   - [Real-Time Sparkline Waveforms with `SKPath`](#real-time-sparkline-waveforms-with-skpath)
   - [Crisp Typography & Alignments](#crisp-typography--alignments)
10. [Critical Performance & Serial USB Rules](#10-critical-performance--serial-usb-rules)
11. [Step-by-Step: Creating Your Own Canvas Dashboard](#11-step-by-step-creating-your-own-canvas-dashboard)
12. [Troubleshooting & Verification](#12-troubleshooting--verification)
13. [Embedded Custom Settings UI (Pure C# ? Zero XAML)](#13-embedded-custom-settings-ui-pure-c--zero-xaml)

---

## 1. What is a DeckX Canvas Plugin?

In **DeckX Control Studio**, a standard plugin binds individual actions into predefined 8-button grid layouts. 

A **Canvas Plugin**, however, takes complete ownership of the **entire 480x272 physical hardware screen**. Instead of fitting into individual button tiles, you receive a raw **SkiaSharp `SKCanvas`** drawing surface and real-time **Capacitive Touch Coordinates `(X, Y)`** directly from the hardware screen.

This allows developers to build:
- **Comprehensive Hardware HUDs & Telemetry Dashboards** (CPU/GPU temps, memory, network sparklines).
- **Audio Mixers & Equalizers** (vertical volume faders, VU meters, mute toggles).
- **Smart Home Controllers** (radial thermostat dials, RGB color pickers, room lighting switches).
- **Sim-Racing & Flight Sim Instrument Clusters** (speedometers, gear indicators, telemetry curves).

---

## 2. Architectural Comparison: Button Plugin vs. Canvas Plugin

| Feature | ?? Button Plugin (`IDeckXPlugin`) | ?? Canvas Plugin (`IDeckXCanvasPlugin`) |
| :--- | :--- | :--- |
| **Display Area** | 8 individual button tiles in a 4x2 grid | Full-screen continuous 480x272 canvas |
| **Rendering API** | High-level properties (`SetTitle`, `SetBackgroundColor`, `SetBorder`, `SetIcon`) | Direct 2D vector graphics via **SkiaSharp** (`SKCanvas`, `SKPaint`, `DrawArc`, `DrawPath`) |
| **Input Handling** | Key tap event per button index (`1` to `8`) | Precise **Capacitive Touch Coordinates** `(e.X, e.Y)` with bounding-box hit testing |
| **Visual Freedom** | Constrained to button boxes | Unconstrained; draw custom cards, circular dials, smooth graphs, sliders, or animations |
| **Update Mechanism**| Two-way key updaters (`UpdatePowerKey`) | `RenderCanvas(...)` and `RequestRedraw?.Invoke()` |
| **Manifest Flag** | Standard plugin manifest | `"isCanvasPlugin": true` in `plugin.json` |

---

## 3. Hardware & Screen Specifications

```
  0,0 ------------------------------------------ 480,0
   ?                                               ?
   ?      DECKX DX8K CAPACITIVE TOUCH SURFACE      ?
   ?                                               ?
   ?    ? Native Resolution: 480 x 272 pixels      ?
   ?    ? Display Ratio: ~16:9 Landscape           ?
   ?    ? Color Depth: 16-bit / 24-bit TrueColor   ?
   ?    ? Touch Controller: Capacitive (Raw X, Y)  ?
   ?                                               ?
  0,272 ---------------------------------------- 480,272
```

- **Screen Width:** `480` pixels
- **Screen Height:** `272` pixels
- **Touch Coordinate Space:** `X` spans `0` (left) to `480` (right); `Y` spans `0` (top) to `272` (bottom).

---

## 4. Communication & Rendering Pipeline

```mermaid
sequenceDiagram
    autonumber
    actor User as User Finger
    participant Screen as DX8K Touchscreen (480x272)
    participant Host as DeckX Control Studio
    participant Plugin as CanvasSamplePlugin
    participant Skia as SkiaSharp Engine

    User->>Screen: Taps on screen (X=85, Y=106)
    Screen->>Host: Serial Touch Packet (TOUCH_DOWN, X=85, Y=106)
    Host->>Plugin: OnCanvasTouchAsync(CanvasTouchEventArgs(X=85, Y=106))
    Note over Plugin: HitRectToggle.Contains(85, 106) == true<br/>_isToggleOn = !_isToggleOn
    Plugin->>Plugin: RequestRedraw?.Invoke()
    Plugin->>Host: Requests Frame Render
    Host->>Plugin: RenderCanvas(SKCanvas, width=480, height=272)
    Plugin->>Skia: Clears background, draws cards, text, and active switch
    Host->>Screen: Encodes Skia frame into binary display buffer over USB Serial
    Screen-->>User: Physical display reflects toggled switch state instantly
```

---

## 5. Project Structure Anatomy

```
DX8K.Plugin.CanvasSampleTemplate/
?
+-- DX8K.Plugin.CanvasSampleTemplate.csproj   # MSBuild SDK project with integrated auto-packer
+-- plugin.json                               # Manifest with "isCanvasPlugin": true
+-- CanvasSamplePlugin.cs                     # Core C# class implementing IDeckXCanvasPlugin
+-- README.md                                 # Quick-start summary
+-- DEVELOPER_GUIDE.md                        # This deep-dive architecture document
+-- DX8K_CanvasPlugin_Developer_Guide.pdf     # Graphical reference guide
+-- assets/                                   # (Optional) Bundled fonts, icons, or background PNGs
```

---

## 6. Deep Dive: Project Configuration & Auto-Packer (`.csproj`)

The project file uses the **Microsoft.NET.Sdk** targeting `.net8.0` and references `SkiaSharp` alongside `DeckX.Core`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <!-- Reference DeckX.Core for interfaces and SkiaSharp for 2D graphics -->
  <ItemGroup>
    <PackageReference Include="DeckX.Core" Version="1.3.4">
      <PrivateAssets>all</PrivateAssets>
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="SkiaSharp" Version="2.88.8" />
  </ItemGroup>
```

### Integrated Auto-Packer (`AutoPackageDeckXPlugin`)
When you build the project (`dotnet build -c Release`):
1. Compiles the plugin into `DX8K.Plugin.CanvasSampleTemplate.dll`.
2. Creates a `releases/` folder inside your project directory and packages `releases/DX8K.Plugin.CanvasSampleTemplate.deckxplugin` (containing `plugin.json`, `.dll`, `assets/`, `locales/`, and `license/`).
3. To test locally, enable **Developer Mode** in DeckX Settings and import the generated `.deckxplugin` file.

---

## 7. Deep Dive: The Canvas Manifest (`plugin.json`)

The manifest file explicitly informs DeckX that this is a **full-screen Canvas Plugin** using `"isCanvasPlugin": true`:

```json
{
  "id": "com.dx8k.canvas.sampletemplate",
  "name": "DX8K Canvas Plugin Template",
  "version": "1.0.0",
  "author": "DeckX Developer",
  "description": "Reference developer template for creating full-screen 480x272 interactive canvas dashboards.",
  "category": "Custom Dashboards",
  "categoryIcon": "M3 3h18v18H3V3zm16 16V5H5v14h14zM7 7h10v2H7V7zm0 4h10v2H7v-2zm0 4h7v2H7v-2z",
  "targetDevice": "DX8K",
  "supportedDevices": [ "DX8K" ],
  "assembly": "DX8K.Plugin.CanvasSampleTemplate.dll",
  "isCanvasPlugin": true,
  "actions": [
    {
      "id": "canvas_page:sample_dashboard",
      "actionType": "Plugin:CanvasPage",
      "title": "Sample Canvas Dashboard",
      "description": "Interactive reference canvas dashboard with widgets, dials, graphs, and buttons.",
      "iconGeometry": "M3 3h18v18H3V3zm16 16V5H5v14h14zM7 7h10v2H7V7zm0 4h10v2H7v-2zm0 4h7v2H7v-2z",
      "category": "Custom Dashboards"
    }
  ]
}
```

> [!IMPORTANT]
> The `"isCanvasPlugin": true` flag is mandatory. It tells the DeckX runtime engine to bypass the default 8-key button grid layout and render the plugin on the full hardware display buffer.

### Complete `plugin.json` Field Reference

| Field | Type | Description |
| :--- | :--- | :--- |
| `id` | `string` | Unique identifier. For **Marketplace / Partner Portal** submissions, you **must** use the package ID assigned by the **[DeckX Partner Portal](https://deckx.com.lk/partners)** (arbitrary custom IDs cannot be used for store releases). For **local development & sideloading**, you may use any custom reverse-DNS ID. Read automatically from manifest JSON (`DeckX.Core` `1.3.4+`). |
| `partnerId` | `string` | Optional Partner Portal publisher ID (verified when publishing to DeckX Marketplace). |
| `name` | `string` | Human-readable plugin name displayed in DeckX Control Studio. |
| `version` | `string` | Semantic version (`Major.Minor.Patch`, e.g. `1.0.0`). |
| `author` | `string` | Developer or organization name. |
| `description` | `string` | Short summary shown in the plugin catalog and Marketplace. |
| `category` | `string` | Sidebar category name (e.g. `Custom Dashboards`). |
| `categoryIcon` | `string` | SVG path geometry string for the category icon. |
| `pageShadeBgColorHex` | `string?` | Optional hex background color for the swipe-down Page Dropdown shade when this page is active. |
| `pageShadeBorderColorHex` | `string?` | Optional hex border color for the selected tile in the Page Dropdown shade. |
| `pageShadeTileBgColorHex` | `string?` | Optional hex tile background color for this page in the Page Dropdown shade. |
| `pageShadeIconFullFill` | `bool?` | Optional override for full-fill icon rendering in the Page Dropdown shade. |
| `pageShadeShowText` | `bool?` | Optional override for showing the page title in the Page Dropdown shade. |
| `targetDevice` | `string` | Primary hardware model (`DX8K`). |
| `supportedDevices` | `string[]` | List of supported hardware models (e.g. `["DX8K"]`). |
| `assembly` | `string` | Exact filename of the compiled `.dll` (e.g. `DX8K.Plugin.CanvasSampleTemplate.dll`). |
| `isCanvasPlugin` | `bool` | Must be `true` for 480x272 Virtual Canvas plugins (`IDeckXCanvasPlugin`). |
| `hideActionItems` | `bool` | When `true`, hides the sub-action item list under the category header in the left sidebar (recommended for Canvas plugins). |
| `settings` | `bool` | When `true`, enables the plugin's Settings UI button in DeckX Control Studio. |
| `actions` | `object[]` | Action entries (`id`, `actionType`: `"Plugin:CanvasPage"`, `title`, `description`, `iconGeometry`, `category`). |
| `targetOs` | `string` | Primary OS target (`"all"`, `"windows"`, `"linux"`, or `"macos"`). |
| `supportedOs` | `string[]` | Supported OS list (`["windows", "linux", "macos"]`). |
| `permissions` | `string[]` | Declared capabilities (e.g. `["network", "process", "filesystem"]`). Empty `[]` if none required. |
| `permissionReasons` | `object` | Justification string for each declared permission (shown to users on install). |
| `allowedDomains` | `string[]` | Network domains allowed when `"network"` permission is declared (e.g. `["api.example.com"]`). |

---

## 8. Deep Dive: Implementation (`CanvasSamplePlugin.cs`)

### The `IDeckXCanvasPlugin` Interface Contract

> **Note (DeckX.Core 1.3.4+):** Plugin metadata (id, 
ame, uthor, ersion, description, category, categoryIcon) is read automatically from plugin.json � you do not need to duplicate those properties in your C# class.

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

---

### Event-Driven vs. Continuous Streaming Mode

DeckX supports two rendering modes for Canvas plugins:

#### Mode 1: Event-Driven Rendering (`NeedsContinuousStream = false`) ? **Recommended**
```csharp
public int TargetFps => 1;
public bool NeedsContinuousStream => false;
```
- In this mode, DeckX redraws the screen **only when a state change occurs** (e.g., user touches a button, or a background clock timer fires).
- When your state mutates, invoke the event:
  ```csharp
  _isToggleOn = !_isToggleOn;
  RequestRedraw?.Invoke(); // Notifies DeckX to render a fresh frame immediately!
  ```
- **Why it matters:** Drastically reduces CPU/GPU overhead and eliminates USB Serial bandwidth saturation.

#### Mode 2: Continuous Streaming (`NeedsContinuousStream = true`)
```csharp
public int TargetFps => 15; // 15 frames per second
public bool NeedsContinuousStream => true;
```
- Useful for high-speed VU meters, particle effects, or 60 FPS animated waveforms.
- The engine will call `RenderCanvas(...)` continuously at `TargetFps`.

> [!NOTE]
> **Multi-Device Broadcasting:** Whether you use `RequestRedraw?.Invoke()` (event-driven) or `NeedsContinuousStream = true`, DeckX Control Studio automatically streams the rendered 480?272 frame to **all** connected devices currently displaying your Canvas plugin page simultaneously.

---

### Zero-Allocation Touch Hit-Testing (`SKRect`)

Handling touchscreen touches on embedded hardware must be fast. `CanvasSamplePlugin` uses **pre-calculated static bounding boxes** (`SKRect`):

```csharp
// Pre-calculated touch target bounds (Left, Top, Right, Bottom)
private static readonly SKRect HitRectToggle     = new(20, 56, 150, 150);
private static readonly SKRect HitRectMinus      = new(20, 164, 76, 224);
private static readonly SKRect HitRectPlus       = new(94, 164, 150, 224);
private static readonly SKRect HitRectDial       = new(166, 56, 314, 224);
private static readonly SKRect HitRectCycleTheme = new(330, 164, 460, 192);
private static readonly SKRect HitRectReset      = new(330, 196, 460, 224);
```

When a finger touches the screen, `OnCanvasTouchAsync` executes zero-allocation hit tests:
```csharp
public Task OnCanvasTouchAsync(CanvasTouchEventArgs e)
{
    int x = e.X;
    int y = e.Y;

    if (HitRectToggle.Contains(x, y))
    {
        _isToggleOn = !_isToggleOn;
        RequestRedraw?.Invoke();
        return Task.CompletedTask;
    }

    if (HitRectMinus.Contains(x, y))
    {
        _counterValue = Math.Max(0, _counterValue - 1);
        RequestRedraw?.Invoke();
        return Task.CompletedTask;
    }

    if (HitRectPlus.Contains(x, y))
    {
        _counterValue++;
        RequestRedraw?.Invoke();
        return Task.CompletedTask;
    }

    return Task.CompletedTask;
}
```

> [!TIP]
> **Finger Ergonomics:** Always make `HitRect` 4 to 8 pixels wider and taller than the visual graphics so users don't miss buttons on smaller 4.3" screens.

---

### The 6 Interactive Widgets Demonstrated

The sample template provides a reference layout demonstrating 6 essential UI paradigms:

![DECKX Canvas Studio ? 6 Interactive Widgets](docs/canvas_widgets_preview.png)

```
  +------------------------------------------------------------------------+
  ? DECKX CANVAS STUDIO      [DEV TEMPLATE]             ? 14:32:05 (Clock) ?
  +------------------------------------------------------------------------?
  ? +---------------+  +-------------------+  +--------------------------+ ?
  ? ? DEVICE POWER  ?  ?   RADIAL GAUGE    ?  ? LIVE TELEMETRY (Graph)   ? ?
  ? ?    ACTIVE     ?  ?        ?-?        ?  ?     ?-------?            ? ?
  ? ?  [====(O)]    ?  ?       ?68%?       ?  ? ---?         ?-------?   ? ?
  ? +---------------+  ?        ?-?        ?  +--------------------------+ ?
  ? +---------------+  ? Tap L/R to adjust ?  +--------------------------+ ?
  ? ? [-]   24  [+] ?  +-------------------+  ? [CYCLE THEME COLOR]      ? ?
  ? ?  (Counter)    ?                         ? [RESET TO DEFAULTS]      ? ?
  ? +---------------+                         +--------------------------+ ?
  +------------------------------------------------------------------------?
  ? Full-Screen 480x272 Touch Surface ? Tap any widget or button to interact?
  +------------------------------------------------------------------------+
```

1. **Top Header Bar:** Global application title, dynamic accent tag badge, live digital clock (`DateTime.Now:HH:mm:ss`), and live pulsing status dot.
2. **Interactive Toggle Switch Card:** Demonstrates binary state toggling with an animated pill graphic and glowing accent border.
3. **Interactive Step Counter:** Sub-divided hit areas for `[-]` and `[+]` buttons with centered numeric feedback.
4. **Radial Gauge Meter:** Demonstrates circular arc math, background track rendering, and foreground value percentage sweep.
5. **Real-Time Sparkline Telemetry Waveform:** Demonstrates vector path smoothing and time-series data shifting.
6. **Action Buttons & Theme Cycler:** Cycles through 6 vibrant brand accent palettes (`#10B981`, `#3B82F6`, `#A855F7`, `#F59E0B`, `#EF4444`, `#06B6D4`) and resets all states.

---

## 9. Mastering SkiaSharp 2D Rendering for DX8K

### Anti-Aliasing & Color Management
Always enable `IsAntialias = true` on your `SKPaint` objects to eliminate jagged pixel edges on text, circles, and borders:

```csharp
using var paint = new SKPaint
{
    IsAntialias = true,
    Color = new SKColor(24, 27, 36)
};
```

---

### Cards & Rounded Rectangles
To create modern, sleek glassmorphism or cyber cards:
```csharp
var cardRect = new SKRoundRect(new SKRect(20, 56, 150, 150), 12, 12);

// 1. Fill Card Body:
paint.Style = SKPaintStyle.Fill;
paint.Color = new SKColor(24, 27, 36);
canvas.DrawRoundRect(cardRect, paint);

// 2. Stroke Border:
paint.Style = SKPaintStyle.Stroke;
paint.StrokeWidth = 1.2f;
paint.Color = new SKColor(45, 52, 68);
canvas.DrawRoundRect(cardRect, paint);
```

---

### Radial Arc Gauges with `DrawArc`
To draw a circular gauge that sweeps smoothly from 0% to 100%:
```csharp
float cx = 240, cy = 142, radius = 48;
var arcBounds = new SKRect(cx - radius, cy - radius, cx + radius, cy + radius);

paint.Style = SKPaintStyle.Stroke;
paint.StrokeWidth = 8.0f;
paint.StrokeCap = SKStrokeCap.Round;

// Background Ring (270 degrees sweep starting from 135 deg)
paint.Color = new SKColor(40, 46, 60);
canvas.DrawArc(arcBounds, 135, 270, false, paint);

// Active Foreground Arc (Fraction of 270 degrees)
float pct = Math.Clamp(_dialPercentage / 100.0f, 0.0f, 1.0f);
paint.Color = ActiveAccentColor;
canvas.DrawArc(arcBounds, 135, 270 * pct, false, paint);
```

---

### Real-Time Sparkline Waveforms with `SKPath`
To render live telemetry or audio waveforms without memory spikes:
```csharp
using var path = new SKPath();
float stepX = (endX - startX) / (_waveformData.Length - 1);

for (int i = 0; i < _waveformData.Length; i++)
{
    float x = startX + (i * stepX);
    float y = baseY - (_waveformData[i] / 100.0f * maxHeight);
    if (i == 0) path.MoveTo(x, y);
    else path.LineTo(x, y);
}

paint.Style = SKPaintStyle.Stroke;
paint.StrokeWidth = 2.0f;
paint.StrokeCap = SKStrokeCap.Round;
paint.Color = ActiveAccentColor;
canvas.DrawPath(path, paint);
```

---

### Crisp Typography & Alignments
```csharp
paint.Color = SKColors.White;
paint.TextSize = 14;
paint.TextAlign = SKTextAlign.Center; // Left, Center, or Right
paint.Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
canvas.DrawText("MY LABEL", centerX, centerY, paint);
```

---

## 10. Critical Performance & Serial USB Rules

1. **Avoid Allocations in `RenderCanvas`:**
   Do not allocate large collections, arrays, or parse strings inside `RenderCanvas()`. Pre-allocate buffers and reuse `SKPaint` or static variables.
2. **Never Call Heavy External APIs on the Render Thread:**
   If your widget needs data from a REST API or hardware sensor, fetch it in a background `Task` or `System.Threading.Timer`, cache the resulting value in a private field, and call `RequestRedraw?.Invoke()`.
3. **Event-Driven Over Polling:**
   Keep `NeedsContinuousStream = false` unless you are animating at high frame rates. Triggering `RequestRedraw` on state change saves system resources.
4. **Dispose Timers Cleanly:**
   Always implement `IDisposable` to stop background timers when DeckX unloads the plugin:
   ```csharp
   public void Dispose()
   {
       _isDisposed = true;
       _clockTimer?.Dispose();
       _clockTimer = null;
   }
   ```

---

## 11. Step-by-Step: Creating Your Own Canvas Dashboard

### Step 1: Copy the Template
1. Duplicate the `DX8K.Plugin.CanvasSampleTemplate` directory and rename it (e.g., `DX8K.Plugin.AudioMixer`).
2. Rename `DX8K.Plugin.CanvasSampleTemplate.csproj` to `DX8K.Plugin.AudioMixer.csproj`.

### Step 2: Configure `plugin.json`
```json
{
  "id": "com.mycompany.audiomixer",
  "name": "DX8K Audio Mixer",
  "version": "1.0.0",
  "assembly": "DX8K.Plugin.AudioMixer.dll",
  "isCanvasPlugin": true,
  "actions": [
    {
      "id": "canvas_page:audio_mixer",
      "actionType": "Plugin:CanvasPage",
      "title": "Audio Mixer Dashboard"
    }
  ]
}
```

### Step 3: Implement Custom Drawing & Touch Logic
Open `CanvasSamplePlugin.cs` and rename the class to `AudioMixerPlugin`. Replace the widgets in `RenderCanvas` with your custom sliders, meters, or faders, and update `OnCanvasTouchAsync` with your hit regions.

### Step 4: Build and Deploy
```bash
dotnet build -c Release
```
Your plugin is automatically compiled and packaged into `releases/DX8K.Plugin.AudioMixer.deckxplugin` inside your project folder for testing or publishing!

---

## 12. Troubleshooting & Verification

| Issue | Cause | Solution |
| :--- | :--- | :--- |
| **Plugin appears as empty button grid instead of full screen** | Missing `"isCanvasPlugin": true` in `plugin.json`. | Ensure `"isCanvasPlugin": true` is present at the root of `plugin.json`. |
| **Canvas does not update when tapped** | Missing `RequestRedraw?.Invoke()`. | After changing internal fields in `OnCanvasTouchAsync`, always invoke `RequestRedraw?.Invoke()`. |
| **Touch targets don't match graphics** | Mismatched bounds in `SKRect`. | Verify that `HitRect.Contains(e.X, e.Y)` coordinates match the X, Y, Width, and Height used in `DrawRoundRect` or `DrawArc`. |
| **Text or shapes look blurry or pixelated** | Anti-aliasing is disabled. | Set `paint.IsAntialias = true` on all `SKPaint` instances. |
| **High CPU or USB latency** | Running continuous stream needlessly. | Set `NeedsContinuousStream = false` and rely on `RequestRedraw` for event-driven updates. |

---

## ?? Multi-Language Localization (i18n) & Anti-Clipping Guidelines

DeckX Control Studio includes built-in modular multi-language localization. Third-party developers can translate plugins, clock faces, and overlays without writing complex code.

### 1. Zero-Code JSON Language Packs (`locales/`)
Place your translation JSON dictionaries in a `locales/` directory inside your project:
```
YourPluginProject/
+-- locales/
?   +-- en.json      # English (Default)
?   +-- si.json      # Sinhala (?????)
?   +-- ja.json      # Japanese (???)
?   +-- de.json      # German (Deutsch)
?   +-- es.json      # Spanish (Espa?ol)
+-- plugin.json
+-- YourPlugin.cs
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
  "Plugin_Power_Title": "???? ?????",
  "Plugin_Power_Desc": "???????/??????? ??????? ???? ????."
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

## ??? Developer Mode & Interactive Diagnostic CLI Console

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
    _context?.Log("[MyPlugin] Debug: Verbose diagnostics executed.");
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

## 13. Embedded Custom Settings UI (Pure C# ? Zero XAML)

DeckX Studio allows Canvas Plugins to embed a live, interactive settings panel directly into the right sidebar of DeckX Studio when the canvas page is selected. This allows users to configure themes, live dashboard gauge values, refresh intervals, or API endpoints without opening any secondary popups.

### 1. Configure `plugin.json`
Add `"settings": true` to your canvas plugin manifest:
`json
{
  "id": "com.dx8k.canvassample",
  "name": "DX8K Canvas Dashboard Template",
  "settings": true
}
`

### 2. Implement `CreateSettingsView()` in Pure C#
In your plugin class implementing `IDeckXCanvasPlugin`:
`csharp
public class CanvasSamplePlugin : IDeckXCanvasPlugin
{
    public bool HasSettings => true;

    /// <summary>
    /// Creates the embedded settings view directly in pure C# (no XAML needed).
    /// Returns any Avalonia Control (e.g. StackPanel, Grid, Border).
    /// </summary>
    public object? CreateSettingsView()
    {
        return new CanvasSampleSettingsView(this);
    }
}
`

### 3. Build Your Settings Panel
You have full creative freedom to construct inputs using native Avalonia controls (StackPanel, Slider, ToggleSwitch, Button, Border, etc.) entirely in C#.

Whenever a user adjusts a setting (such as a theme palette or gauge value), invoke RequestRedraw?.Invoke() to re-render the physical DX8K screen and PC preview in real time:

`csharp
public class CanvasSampleSettingsView : StackPanel
{
    public CanvasSampleSettingsView(CanvasSamplePlugin plugin)
    {
        Spacing = 12;

        var slider = new Slider { Minimum = 0, Maximum = 100, Value = plugin.DialPercentage };
        slider.ValueChanged += (s, e) =>
        {
            plugin.DialPercentage = (float)slider.Value;
            plugin.TriggerRedraw(); // Triggers RequestRedraw?.Invoke()
        };
        Children.Add(slider);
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

- **`partnerId`**: Create an account at **[DeckX Partner Portal](https://deckx.com.lk/partners)** (`https://deckx.com.lk/partners`), copy your **Partner ID** from the Partner Portal header, and set it in `plugin.json`. Both new submissions and updates validate that `partnerId` matches your authenticated Partner account.
- **Update Version Before Publishing:** Always **increment `"version"`** in `plugin.json` (e.g., `"1.0.0"` ? `"1.0.1"`) before running `dotnet build -c Release` for a new publishable release.
- **Category & Partner Review:** Upload the `.deckxplugin` package from your project's `releases/` folder under the appropriate **category** on **https://deckx.com.lk/partners**. Every release goes through a **Partner Review** before it is published publicly on the DeckX Marketplace.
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


---

## Page Dropdown Shade Styling (`plugin.json`)

When your canvas plugin is applied to a page, you can pre-configure its **Swipe-Down Dropdown Shade** icon and colors in `plugin.json` (while applied, Page Settings lock to these values):

- `categoryIcon` / `categoryIconGeometry` ? SVG path data for the dropdown tile icon.
- `pageShadeBgColorHex` ? Dropdown panel background hex color (e.g. `"#08080A"`).
- `pageShadeBorderColorHex` ? Selected tile border hex color (e.g. `"#FFFFFF"`).
- `pageShadeTileBgColorHex` ? Tile button background hex color (e.g. `"#141416"`).
- `pageShadeIconFullFill` ? `true` to fill the tile with the icon (`false` by default).
- `pageShadeShowText` ? `true` to show the page name below the icon (`true` by default).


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
- **Plugins** (`.deckxplugin` � 8-Button Grid & 480�272 Virtual Canvas)
- **Game Overlays** (`.deckxoverlay` � Real-time Telemetry HUDs)
- **Screensavers** (`.deckxclock` � Standby Clock & Weather Faces)
- **Profiles** (Multi-page Action Packs)
- **Icons** (Icon Packs)
- **Backgrounds** (Wallpapers & Themes)
- **Soundboards** (Audio Packs)

> **Note (ctions in plugin.json):** For C# DLL plugins (IDeckXPlugin / IDeckXCanvasPlugin), actions are provided by GetActions() in C#, so "actions" in plugin.json is **optional** (only required for manifest-only JSON plugins without a .dll). For Canvas plugins with "isCanvasPlugin": true and "hideActionItems": true, DeckX registers the sidebar category even if ctions is omitted or empty.


---

## Data Storage, User Isolation & Backup Rules

- **Always store all runtime data inside `_context.DataDirectory`** (`IDeckXPluginContext.DataDirectory`) � including settings JSON files, OAuth tokens, downloaded wallpapers/images, caches, and temporary files.
- **Never** hardcode `%AppData%\DeckX\...`, `Documents`, or `%Temp%` paths.
- Storing everything inside `_context.DataDirectory` guarantees:
  1. **Per-User Account Isolation** (switching DeckX accounts never leaks or mixes plugin data).
  2. **Automatic Backup & Restore** (everything inside `_context.DataDirectory` is included when the user runs **Export / Restore Backup**).
  3. **Clean Uninstall** (removing the plugin removes all of its stored assets and temp files).
- Use `_context.ResolveDataPath("settings.json")` to safely build paths inside `_context.DataDirectory` (prevents `..` path traversal).
- **Need to write outside `_context.DataDirectory`?** You **must** declare `"filesystem"` in `"permissions"` and list the user-scoped paths in `"externalDataPaths"` inside `plugin.json` (only `%APPDATA%`, `%LOCALAPPDATA%`, `%TEMP%`, `%DOCUMENTS%`, `%USERPROFILE%` + subfolder are allowed). Undeclared external filesystem calls (`GetFolderPath`, `GetTempPath`) are flagged by Marketplace security preprocessing and DeckX Control Studio. Declared `externalDataPaths` are automatically included in **Export/Restore Backup** and cleaned up on **Uninstall**.


---

## Out-of-Process Sandbox & OS-Level Security Rules

User-installed `IDeckXCanvasPlugin` plugins (without custom Avalonia UI or `BrowserBridgeService`) run inside an isolated **`DeckX.PluginHost`** worker process. Frames are rendered onto an offscreen SkiaSharp bitmap (clamped to max `1920×1080`) and transferred to DeckX Studio as PNG frames over JSON IPC.

### 1. OS-Level Isolation
- **Windows (escalation order):**
  1. **AppContainer (`CapabilityCount = 0`):** Applied automatically when `"network"` permission is **not** declared/granted — kernel-blocks **all network access**, user profile folders, and `HKCU\Software\...` registry writes. Writable access is granted **only** to `_context.DataDirectory`.
  2. **Low Integrity Level (`S-1-16-4096`):** Applied when `"network"` is granted (or if AppContainer is unavailable).
  3. **Job Object Fallback:** Automatically falls back if the OS loader rejects restricted tokens (e.g. `0xC0000142`).
  - Enforced **Job Object** limits: **512 MB RAM cap**, `BELOW_NORMAL` CPU priority, `DIE_ON_UNHANDLED_EXCEPTION`, `KILL_ON_JOB_CLOSE`, and UI restrictions (clipboard, system parameters, display settings, global atoms, and `ExitWindows` blocked).
- **Linux:**
  - When `bubblewrap` (`bwrap`) is available (outside Flatpak), runs inside isolated namespaces (`--unshare-pid`, system and plugin folders mounted read-only, only `_context.DataDirectory` writable).

### 2. Permission-Enforced Capabilities (`plugin.json`)
Capabilities are **denied by default** inside the sandbox unless explicitly declared in `plugin.json` **and** approved by the user:
- **`"process"`:** Without this permission, spawning child processes (`cmd.exe`, `powershell.exe`, external `.exe`) is blocked at the kernel level (`ACTIVE_PROCESS_LIMIT = 1`).
- **`"network"`:** Without this permission, outbound networking is blocked at the kernel level on both **Windows (AppContainer)** and **Linux (`bwrap --unshare-net`)**.

### 3. Timeouts & Rendering Limits
| Limit | Value | Behavior |
| :--- | :--- | :--- |
| Memory (RAM) | `512 MB` per worker | Enforced by Windows Job Object |
| CPU Priority | `BELOW_NORMAL` | Prevents starving DeckX USB/serial threads |
| Action timeout | `10s` | Worker is killed and auto-restarts on the next click |
| Canvas render timeout | `2s` per frame | Reuses last cached frame so the display never flickers/freezes |
| Max canvas size | `1920 × 1080` | Enforced by `DeckX.PluginHost` |

### 4. Storage & In-Process Exceptions
- Always use **`_context.ResolveDataPath("file.json")`** — path traversal (`..`) outside `_context.DataDirectory` throws `UnauthorizedAccessException`.
- Keep `RenderCanvas` fast and non-blocking (never perform HTTP calls inside `RenderCanvas`).
- **In-Process Exception:** Only canvas plugins that include a custom Avalonia UI settings view (`CreateSettingsView` / `Avalonia.Controls`, like this template's `CanvasSampleSettingsView.cs`) currently run in-process. Plugins using `BrowserBridgeService` run **out-of-process** via IPC forwarding.


---

## Project Templates (`DeckX.Templates`) & Image Icons

### Quick Start via `dotnet new` (No Visual Studio Required)
```bash
dotnet new install DeckX.Templates
dotnet new deckx-canvas -n MyCanvas
dotnet build -c Release
```
- Automatically sets `"id": "com.deckx.mycanvas"` in `plugin.json` and outputs `releases/MyCanvas.deckxplugin`.
- Keep templates and docs synced with `dotnet new update` — see [GETTING_STARTED_TEMPLATES.md](../../GETTING_STARTED_TEMPLATES.md) for all 6 templates.

### Image Icons in `plugin.json` (`.png`, `.jpg`, `.jpeg`, `.webp`, `.bmp`)
In addition to SVG vector paths, you can use raster images in `plugin.json` (paths are restricted inside your plugin folder — `..` traversal is blocked):
```json
{
  "categoryIconPath": "assets/category.png",
  "actions": [
    {
      "id": "my.canvas",
      "title": "My Canvas",
      "iconPath": "assets/my_canvas.png"
    }
  ]
}
```
If an image path is provided (or placed in `categoryIcon` / `iconGeometry`), DeckX automatically displays the image instead of the default star vector.
