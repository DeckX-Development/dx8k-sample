using System;

using System.Collections.Concurrent;

using System.Collections.Generic;

using System.Diagnostics;

using System.Threading.Tasks;

using DeckX.Core.Models;

using DeckX.Core.Plugins;



namespace DX8K.Plugin.SampleTemplate;



/// <summary>

/// Reference-grade sample button plugin for DeckX Control Studio.

/// Designed for third-party developers to quickly build and customize custom button plugins.

/// Demonstrates:

///  1. Two-way dynamic toggle buttons (ON/OFF with live color & title sync)

///  2. Interactive tap counters with live hardware LCD updates

///  3. Color cycler button

///  4. 1-second live telemetry ticker (live clock)

///  5. Asynchronous URL launcher (non-blocking)

///  6. Custom border styling (hasCustomBorder, customBorderColorHex, customBorderWidth)

///  7. Smart rendering cache to prevent USB serial port flooding

/// </summary>

public class SamplePlugin : IDeckXPlugin

{

    // =========================================================================

    // 1. Vector SVG Icons (Geometry Path Data)

    // Developers can obtain SVG path strings from any standard SVG icon library

    // =========================================================================

    private const string PluginCategoryIcon = "M12 2L2 7l10 5 10-5-10-5zM2 17l10 5 10-5M2 12l10 5 10-5";

    private const string PowerIcon = "M13 3h-2v10h2V3zm4.83 2.17l-1.42 1.42A6.92 6.92 0 0 1 19 12c0 3.87-3.13 7-7 7s-7-3.13-7-7c0-2.12.95-4.02 2.46-5.3L6.04 5.17A8.932 8.932 0 0 0 3 12c0 4.97 4.03 9 9 9s9-4.03 9-9c0-2.61-1.12-4.96-2.92-6.68z";

    private const string CounterIcon = "M19 3H5c-1.1 0-2 .9-2 2v14c0 1.1.9 2 2 2h14c1.1 0 2-.9 2-2V5c0-1.1-.9-2-2-2zm-2 10h-4v4h-2v-4H7v-2h4V7h2v4h4v2z";

    private const string PaletteIcon = "M12 3c-4.97 0-9 4.03-9 9 0 2.12.74 4.07 1.97 5.61L4.35 19.4c-.39.39-.39 1.02 0 1.41.39.39 1.02.39 1.41 0l1.9-1.9C9.18 19.64 10.55 20 12 20c4.97 0 9-4.03 9-9s-4.03-9-9-9zm-5 8c-.55 0-1-.45-1-1s.45-1 1-1 1 .45 1 1-.45 1-1 1zm3-3c-.55 0-1-.45-1-1s.45-1 1-1 1 .45 1 1-.45 1-1 1zm4 0c-.55 0-1-.45-1-1s.45-1 1-1 1 .45 1 1-.45 1-1 1zm3 3c-.55 0-1-.45-1-1s.45-1 1-1 1 .45 1 1-.45 1-1 1z";

    private const string ClockIcon = "M11.99 2C6.47 2 2 6.48 2 12s4.47 10 9.99 10C17.52 22 22 17.52 22 12S17.52 2 11.99 2zM12 20c-4.42 0-8-3.58-8-8s3.58-8 8-8 8 3.58 8 8-3.58 8-8 8zm.5-13H11v6l5.25 3.15.75-1.23-4.5-2.67z";

    private const string LinkIcon = "M3.9 12c0-1.71 1.39-3.1 3.1-3.1h4V7H7c-2.76 0-5 2.24-5 5s2.24 5 5 5h4v-1.9H7c-1.71 0-3.1-1.39-3.1-3.1zM8 13h8v-2H8v2zm9-6h-4v1.9h4c1.71 0 3.1 1.39 3.1 3.1s-1.39 3.1-3.1 3.1h-4V17h4c2.76 0 5-2.24 5-5s-2.24-5-5-5z";

    private const string MacroIcon = "M20 5H4c-1.1 0-1.99.9-1.99 2L2 17c0 1.1.9 2 2 2h16c1.1 0 2-.9 2-2V7c0-1.1-.9-2-2-2zm-9 3h2v2h-2V8zm0 3h2v2h-2v-2zM8 8h2v2H8V8zm0 3h2v2H8v-2zm-1 2H5v-2h2v2zm0-3H5V8h2v2zm9 7H8v-2h8v2zm0-4h-2v-2h2v2zm0-3h-2V8h2v2zm3 3h-2v-2h2v2zm0-3h-2V8h2v2z";

    private const string ResetIcon = "M17.65 6.35C16.2 4.9 14.21 4 12 4c-4.42 0-7.99 3.58-7.99 8s3.57 8 7.99 8c3.73 0 6.84-2.55 7.73-6h-2.08c-.82 2.33-3.04 4-5.65 4-3.31 0-6-2.69-6-6s2.69-6 6-6c1.66 0 3.14.69 4.22 1.78L13 11h7V4l-2.35 2.35z";

    private const string StatusIcon = "M12 2C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm1 15h-2v-6h2v6zm0-8h-2V7h2v2z";

private const string FullImageIcon = "M21 19V5c0-1.1-.9-2-2-2H5c-1.1 0-2 .9-2 2v14c0 1.1.9 2 2 2h14c1.1 0 2-.9 2-2zM8.5 13.5l2.5 3.01L14.5 12l4.5 6H5l3.5-4.5z";
    private const string GifIcon = "M11.5 9H13v6h-1.5zM9 9H6c-.6 0-1 .4-1 1v4c0 .6.4 1 1 1h3c.6 0 1-.4 1-1v-2H8.5v1.5h-2v-3H9V9zm10 1.5V9h-4.5v6H16v-2h2v-1.5h-2v-1h3z";
    private const string ChatIcon = "M20 2H4c-1.1 0-2 .9-2 2v18l4-4h14c1.1 0 2-.9 2-2V4c0-1.1-.9-2-2-2zm0 14H6l-2 2V4h16v12z";
    private const string CheckmarkIcon = "M9 16.17L4.83 12l-1.42 1.41L9 19 21 7l-1.41-1.41z";



    // =========================================================================

    // 2. Plugin Identification & Metadata

    // Must match the ID and Category in plugin.json

    // =========================================================================

    // Helper method to resolve localized strings with zero-code fallback

    private static string T(string key, string fallback) =>

        DeckX.Core.Services.LocalizationService.Instance.GetString(key, fallback);

    public string? IconGeometry => PluginCategoryIcon;

    /// <summary>
    /// Indicates this plugin provides a custom embedded settings view.
    /// </summary>
    public bool HasSettings => true;

    /// <summary>
    /// Creates the embedded custom settings view created entirely in pure C# (Zero XAML needed).
    /// Hosted directly inside the DeckX Studio right sidebar panel when this plugin page is active.
    /// </summary>
    public object? CreateSettingsView() => new SamplePluginSettingsView(_context);



    // =========================================================================

    // 3. Internal Plugin State & Visual Configurations

    // =========================================================================

    private IDeckXPluginContext? _context;

    private bool _isPowerActive = true;

    private int _counterValue = 0;

    private int _colorIndex = 0;

private bool _isFullImageActive = true;
    private bool _isGifAnimationActive = true;
    private bool _isCounterHolding = false;
    private int _cardStateIndex = 0;



    // Preset brand colors for Color Cycler

    private static readonly string[] VibrantColors =

    {

        "#8B5CF6", // Purple

        "#3B82F6", // Blue

        "#10B981", // Emerald

        "#F59E0B", // Amber

        "#EF4444", // Red

        "#06B6D4"  // Cyan

    };



    // Visual Standards

    private readonly bool _bordersEnabled = true;

    private readonly string _defaultBorderColor = "#FFFFFF";

    private readonly double _borderThickness = 1.5;

    private readonly double _iconSize = 50.0;



    // Smart Caching to prevent redundant redraws and avoid serial flooding.
    // Multi-Device Safe: Keyed by string combining DeviceSerial and KeyIndex (e.g. "DX8K-001_1")
    // so multiple controllers connected simultaneously update independently without cache collisions!
    private readonly ConcurrentDictionary<string, string> _renderCache = new();

    private static string GetCacheKey(DeckKeyActionContext ctx)
    {
        string devId = !string.IsNullOrEmpty(ctx.DeviceSerial) ? ctx.DeviceSerial : "default";
        return $"{devId}_{ctx.KeyIndex}";
    }

    private static string GetCacheKey(string prefix, DeckKeyActionContext ctx)
    {
        string devId = !string.IsNullOrEmpty(ctx.DeviceSerial) ? ctx.DeviceSerial : "default";
        return $"{prefix}_{devId}_{ctx.KeyIndex}";
    }



    // =========================================================================

    // 4. Lifecycle: Initialize

    // Called when DeckX loads or imports the plugin

    // =========================================================================

    public void OnInitialize(IDeckXPluginContext context)
    {
        _context = context;

        // IMPORTANT: Always store all plugin settings, tokens, cached images, wallpapers,
        // and temp files inside context.DataDirectory so they are isolated per user account
        // and automatically preserved during Export/Restore Backup.
        try { System.IO.Directory.CreateDirectory(context.DataDirectory); } catch { }



        // Register action handlers for live tickers and runtime updates

        RegisterKeyHandler("sample.toggle_power", "Plugin: Power Toggle", UpdatePowerKey);

        RegisterKeyHandler("sample.live_counter", "Plugin: Tap Counter", UpdateCounterKey);

        RegisterKeyHandler("sample.color_cycle", "Plugin: Color Cycler", UpdateColorKey);

        RegisterKeyHandler("sample.live_clock", "Plugin: Live Clock", UpdateClockKey);

        RegisterKeyHandler("sample.open_url", "Plugin: Open Web Link", UpdateUrlKey);

        RegisterKeyHandler("sample.hotkey_macro", "Plugin: Hotkey Macro", UpdateMacroKey);

        RegisterKeyHandler("sample.reset_state", "Plugin: Reset All", UpdateResetKey);

        RegisterKeyHandler("sample.status_badge", "Plugin: Status Badge", UpdateStatusKey);

RegisterKeyHandler("sample.full_image_mode", "Plugin: Full Button Image", UpdateFullImageKey);
        RegisterKeyHandler("sample.animated_gif", "Plugin: Animated GIF", UpdateAnimatedGifKey);
        RegisterKeyHandler("sample.dynamic_card", "Plugin: Agent Status Card", UpdateDynamicCardKey);

    }



    private void RegisterKeyHandler(string actionId, string actionType, Action<DeckKeyActionContext> handler)

    {

        _context?.RegisterLiveKey(actionId, handler);

        _context?.RegisterLiveKey(actionType, handler);

    }



    // =========================================================================

    // 5. Actions Registry

    // Supplies the left sidebar action items in DeckX Control Studio

    // =========================================================================

    public IEnumerable<ActionItemModel> GetActions()

    {

        return new List<ActionItemModel>

        {

            new()

            {

                Id = "sample.toggle_power",

                Title = T("Plugin_Sample_Power", "Sample: Power Toggle"),

                ActionType = "Plugin: Power Toggle",

                IconGeometry = PowerIcon,

                Description = T("Plugin_Sample_Power_Desc", "Toggles an ON/OFF state with dynamic color, title, and border synchronization."),

            },

            new()

            {

                Id = "sample.live_counter",

                Title = T("Plugin_Sample_Counter", "Sample: Tap Counter"),

                ActionType = "Plugin: Tap Counter",

                IconGeometry = CounterIcon,

                Description = T("Plugin_Sample_Counter_Desc", "Counts taps and updates the button label in real-time."),

            },

            new()

            {

                Id = "sample.color_cycle",

                Title = T("Plugin_Sample_ColorCycle", "Sample: Color Cycler"),

                ActionType = "Plugin: Color Cycler",

                IconGeometry = PaletteIcon,

                Description = T("Plugin_Sample_ColorCycle_Desc", "Cycles through vibrant button colors on every press."),

            },

            new()

            {

                Id = "sample.live_clock",

                Title = T("Plugin_Sample_Clock", "Sample: Live Clock Ticker"),

                ActionType = "Plugin: Live Clock",

                IconGeometry = ClockIcon,

                Description = T("Plugin_Sample_Clock_Desc", "Demonstrates 1-second live telemetry updates directly on the hardware button."),

            },

            new()

            {

                Id = "sample.open_url",

                Title = T("Plugin_Sample_OpenUrl", "Sample: Open Web Link"),

                ActionType = "Plugin: Open Web Link",

                IconGeometry = LinkIcon,

                Description = T("Plugin_Sample_OpenUrl_Desc", "Opens a web link in the default browser asynchronously without freezing the UI."),

            },

            new()

            {

                Id = "sample.hotkey_macro",

                Title = T("Plugin_Sample_Hotkey", "Sample: Hotkey Macro"),

                ActionType = "Plugin: Hotkey Macro",

                IconGeometry = MacroIcon,

                Description = T("Plugin_Sample_Hotkey_Desc", "Simulates a keyboard shortcut sequence safely in the background."),

            },

            new()

            {

                Id = "sample.reset_state",

                Title = T("Plugin_Sample_Reset", "Sample: Reset All"),

                ActionType = "Plugin: Reset All",

                IconGeometry = ResetIcon,

                Description = T("Plugin_Sample_Reset_Desc", "Resets all sample button states back to default."),

            },

            new()

            {

                Id = "sample.status_badge",

                Title = T("Plugin_Sample_Status", "Sample: Status Badge"),

                ActionType = "Plugin: Status Badge",

                IconGeometry = StatusIcon,

                Description = T("Plugin_Sample_Status_Desc", "Displays live system/plugin status on the physical deck."),

            },
            new()
            {
                Id = "sample.developer_check",
                Title = T("Plugin_Sample_DevCheck", "Sample: Dev Mode Check"),
                ActionType = "Plugin: Dev Mode Check",
                IconGeometry = StatusIcon,
                Description = T("Plugin_Sample_DevCheck_Desc", "Demonstrates how an extension checks Developer Mode and pops up an alert or restriction."),
            },
            new()
            {
                Id = "sample.full_image_mode",
                Title = T("Plugin_Sample_FullImage", "Sample: Full Button Image"),
                ActionType = "Plugin: Full Button Image",
                IconGeometry = FullImageIcon,
                Description = T("Plugin_Sample_FullImage_Desc", "Demonstrates edge-to-edge full button image mode (92x96 frameless fill)."),
            },
            new()
            {
                Id = "sample.animated_gif",
                Title = T("Plugin_Sample_AnimatedGif", "Sample: Animated GIF Button"),
                ActionType = "Plugin: Animated GIF",
                IconGeometry = GifIcon,
                Description = T("Plugin_Sample_AnimatedGif_Desc", "Demonstrates 1 FPS hardware-synced animated GIF icons (tap to toggle full-bleed vs framed mode)."),
            },
            new()
            {
                Id = "sample.dynamic_card",
                Title = T("Plugin_Sample_Card", "Sample: Agent Status Card"),
                ActionType = "Plugin: Agent Status Card",
                IconGeometry = ChatIcon,
                Description = T("Plugin_Sample_Card_Desc", "Demonstrates dynamic SkiaSharp mini-display card with top icon, live badge, and multi-line text wrapping."),
            }

        };

    }



    // =========================================================================

    // 6. Action Execution Handler

    // Triggered when a physical key on the hardware deck or software button is pressed

    // CRITICAL: Heavy tasks (processes, web calls, hotkeys) must run via Task.Run

    // so the Avalonia UI Thread is NEVER blocked!

    // =========================================================================

    public async Task OnActionTriggeredAsync(string actionId, DeckKeyActionContext context)

    {

        switch (actionId)

        {

            case "sample.toggle_power":

            case "Plugin: Power Toggle":

                _isPowerActive = !_isPowerActive;

                UpdatePowerKey(context);

                _context?.TriggerKeyUpdate("sample.toggle_power", UpdatePowerKey);

                _context?.TriggerKeyUpdate("sample.status_badge", UpdateStatusKey);

                break;



            case "sample.live_counter":

            case "Plugin: Tap Counter":

                _counterValue++;

                UpdateCounterKey(context);

                _context?.TriggerKeyUpdate("sample.live_counter", UpdateCounterKey);

                break;



            case "sample.color_cycle":

            case "Plugin: Color Cycler":

                _colorIndex = (_colorIndex + 1) % VibrantColors.Length;

                UpdateColorKey(context);

                _context?.TriggerKeyUpdate("sample.color_cycle", UpdateColorKey);

                break;



            case "sample.live_clock":

            case "Plugin: Live Clock":

                // Tapping clock can show an instant alert toast

                context.ShowAlert($"Current Time: {DateTime.Now:HH:mm:ss}");

                break;



            case "sample.open_url":

            case "Plugin: Open Web Link":

                // Run process launch asynchronously so UI thread never pauses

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

                        Debug.WriteLine($"[SamplePlugin] Error opening URL: {ex.Message}");

                    }

                });

                context.ShowAlert("Opening Web Page...");

                break;



            case "sample.hotkey_macro":

            case "Plugin: Hotkey Macro":

                context.ShowAlert("Macro Triggered!");

                break;



            case "sample.reset_state":

            case "Plugin: Reset All":

_isPowerActive = true;
                _isFullImageActive = true;
                _isGifAnimationActive = true;
                _isCounterHolding = false;

                _counterValue = 0;

                _colorIndex = 0;

                _renderCache.Clear();

                context.ShowAlert("Reset All States!");

                // Trigger targeted updates for all keys

                _context?.TriggerKeyUpdate("sample.toggle_power", UpdatePowerKey);

                _context?.TriggerKeyUpdate("sample.live_counter", UpdateCounterKey);

                _context?.TriggerKeyUpdate("sample.color_cycle", UpdateColorKey);

                _context?.TriggerKeyUpdate("sample.status_badge", UpdateStatusKey);

                _context?.TriggerKeyUpdate("sample.full_image_mode", UpdateFullImageKey);

                _context?.TriggerKeyUpdate("sample.animated_gif", UpdateAnimatedGifKey);

                break;



            case "sample.status_badge":

            case "Plugin: Status Badge":

                context.ShowAlert("Status: All systems operational.");

                break;

            case "sample.developer_check":
            case "Plugin: Dev Mode Check":
                if (_context != null && _context.IsDeveloperMode)
                {
                    _context.ShowPopup("DeckX Developer Mode", "Developer Mode is ACTIVE! Diagnostic APIs unlocked.");
                    _context.Log("[SamplePlugin] Developer Mode Check: ACTIVE");
                    context.SetBackgroundColor("#10B981");
                    context.SetTitle("DEV: ON");
                }
                else
                {
                    _context?.ShowPopup("DeckX Developer Mode", "Developer Mode is INACTIVE. Please enable Developer Mode in DeckX Settings to run this feature.");
                    _context?.Log("[SamplePlugin] Warning: Developer Mode Check: INACTIVE - restricted.");
                    context.SetBackgroundColor("#EF4444");
                    context.SetTitle("DEV: OFF");
                }
                break;

            case "sample.full_image_mode":
            case "Plugin: Full Button Image":
                _isFullImageActive = !_isFullImageActive;
                UpdateFullImageKey(context);
                _context?.TriggerKeyUpdate("sample.full_image_mode", UpdateFullImageKey);
                context.ShowAlert(_isFullImageActive ? "Full Button Image Fill: ON (92x96)" : "Full Button Image Fill: OFF");
                break;

            case "sample.animated_gif":
            case "Plugin: Animated GIF":
                _isGifAnimationActive = !_isGifAnimationActive;
                UpdateAnimatedGifKey(context);
                _context?.TriggerKeyUpdate("sample.animated_gif", UpdateAnimatedGifKey);
                context.ShowAlert(_isGifAnimationActive ? "Animated GIF: Full Fill (92x96, 1 FPS)" : "Animated GIF: Framed Mode (1 FPS)");
                break;

            case "sample.dynamic_card":
            case "Plugin: Agent Status Card":
                _cardStateIndex = (_cardStateIndex + 1) % 3;
                UpdateDynamicCardKey(context);
                _context?.TriggerKeyUpdate("sample.dynamic_card", UpdateDynamicCardKey);
                break;

        }



        await Task.CompletedTask;

    }

    /// <summary>
    /// Invoked once when the user holds a physical key (~450ms firmware hold event).
    /// Legacy plugins only implement this method and are never spammed on hold_repeat.
    /// </summary>
    public Task OnActionHeldAsync(string actionId, DeckKeyActionContext context)
    {
        if (actionId == "sample.live_counter" || actionId == "Plugin: Tap Counter")
        {
            _isCounterHolding = true;
            _counterValue++;
            UpdateCounterKey(context);
            _context?.TriggerKeyUpdate("sample.live_counter", UpdateCounterKey);
            _context?.Log("[SamplePlugin] Debug: Counter initial hold started.");
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Opt-in continuous hold callback (DeckX.Core v1.3.5+).
    /// Invoked repeatedly (~110ms) while the physical key stays held down.
    /// Demonstrates accelerating the counter using context.HoldRepeatCount.
    /// </summary>
    public Task OnActionHoldRepeatAsync(string actionId, DeckKeyActionContext context)
    {
        if (actionId == "sample.live_counter" || actionId == "Plugin: Tap Counter")
        {
            _isCounterHolding = true;
            int step = context.HoldRepeatCount >= 10 ? 5 : 1;
            _counterValue += step;
            UpdateCounterKey(context);
            _context?.TriggerKeyUpdate("sample.live_counter", UpdateCounterKey);
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Opt-in release callback (DeckX.Core v1.3.5+).
    /// Invoked when the user lifts their finger after a hold gesture.
    /// </summary>
    public Task OnActionReleasedAsync(string actionId, DeckKeyActionContext context)
    {
        if (actionId == "sample.live_counter" || actionId == "Plugin: Tap Counter")
        {
            _isCounterHolding = false;
            UpdateCounterKey(context);
            _context?.TriggerKeyUpdate("sample.live_counter", UpdateCounterKey);
            _context?.Log($"[SamplePlugin] Debug: Counter released after {context.HoldRepeatCount} repeats (value={_counterValue}).");
            context.ShowAlert($"Hold Released (Total: {_counterValue})");
        }
        return Task.CompletedTask;
    }



    // =========================================================================

    // 7. Key Updaters & Visual Render Methods

    // Demonstrates setting Title, TitleColor, BackgroundColor, Border, and Icon

    // =========================================================================



    private void UpdatePowerKey(DeckKeyActionContext ctx)
    {
        string expectedTitle = _isPowerActive ? "STATE: ON" : "STATE: OFF";
        string fp = $"power_{_isPowerActive}";
        string cacheKey = GetCacheKey(ctx);

        if (_renderCache.TryGetValue(cacheKey, out var last) && last == fp && ctx.CurrentTitle == expectedTitle)
            return;

        _renderCache[cacheKey] = fp;

        ctx.SetTitle(expectedTitle);
        ctx.SetTitleColor("#FFFFFF");
        ctx.SetBackgroundColor(_isPowerActive ? "#10B981" : "#EF4444"); // Emerald Green / Crimson Red
        ctx.SetBorder(_bordersEnabled, _defaultBorderColor, _borderThickness);
        ctx.SetIcon(PowerIcon);
        ctx.SetIconSize(_iconSize);
    }

    private void UpdateCounterKey(DeckKeyActionContext ctx)
    {
        string expectedTitle = _isCounterHolding ? $"HOLD: {_counterValue}" : $"CLICKS: {_counterValue}";
        string fp = $"counter_{_counterValue}_{_isCounterHolding}";
        string cacheKey = GetCacheKey(ctx);

        if (_renderCache.TryGetValue(cacheKey, out var last) && last == fp && ctx.CurrentTitle == expectedTitle)
            return;

        _renderCache[cacheKey] = fp;

        ctx.SetTitle(expectedTitle);
        ctx.SetTitleColor("#FFFFFF");
        ctx.SetBackgroundColor(_isCounterHolding ? "#2563EB" : "#3B82F6"); // Deeper Blue while held
        ctx.SetBorder(_bordersEnabled, _isCounterHolding ? "#60A5FA" : _defaultBorderColor, _isCounterHolding ? 2.5 : _borderThickness);
        ctx.SetIcon(CounterIcon);
        ctx.SetIconSize(_iconSize);
    }

    private void UpdateColorKey(DeckKeyActionContext ctx)
    {
        string activeColor = VibrantColors[_colorIndex];
        string fp = $"color_{_colorIndex}";
        string cacheKey = GetCacheKey(ctx);

        if (_renderCache.TryGetValue(cacheKey, out var last) && last == fp)
            return;

        _renderCache[cacheKey] = fp;

        ctx.SetTitle("COLOR CYCLE");
        ctx.SetTitleColor("#FFFFFF");
        ctx.SetBackgroundColor(activeColor);
        ctx.SetBorder(_bordersEnabled, _defaultBorderColor, _borderThickness);
        ctx.SetIcon(PaletteIcon);
        ctx.SetIconSize(_iconSize);
    }



    private void UpdateClockKey(DeckKeyActionContext ctx)

    {

        // Updates once per second from 1-second live telemetry ticker

        string nowTime = DateTime.Now.ToString("HH:mm:ss");
        if (ctx.CurrentTitle == nowTime) return;

        ctx.SetTitle(nowTime);

        string cacheKey = GetCacheKey("clock_style", ctx);
        if (!_renderCache.ContainsKey(cacheKey))
        {
            _renderCache[cacheKey] = "1";
            ctx.SetTitleColor("#00FFAA");
            ctx.SetBackgroundColor("#06B6D4"); // Teal Cyan
            ctx.SetBorder(_bordersEnabled, _defaultBorderColor, _borderThickness);
            ctx.SetIcon(ClockIcon);
            ctx.SetIconSize(_iconSize);
        }

    }



    private void UpdateUrlKey(DeckKeyActionContext ctx)
    {
        string fp = "url_static";
        string cacheKey = GetCacheKey(ctx);

        if (_renderCache.TryGetValue(cacheKey, out var last) && last == fp && ctx.CurrentTitle == "WEBSITE")
            return;

        _renderCache[cacheKey] = fp;

        ctx.SetTitle("WEBSITE");
        ctx.SetTitleColor("#FFFFFF");
        ctx.SetBackgroundColor("#F59E0B"); // Cyber Amber
        ctx.SetBorder(_bordersEnabled, _defaultBorderColor, _borderThickness);
        ctx.SetIcon(LinkIcon);
        ctx.SetIconSize(_iconSize);
    }

    private void UpdateMacroKey(DeckKeyActionContext ctx)
    {
        string fp = "macro_static";
        string cacheKey = GetCacheKey(ctx);

        if (_renderCache.TryGetValue(cacheKey, out var last) && last == fp && ctx.CurrentTitle == "HOTKEY")
            return;

        _renderCache[cacheKey] = fp;

        ctx.SetTitle("HOTKEY");
        ctx.SetTitleColor("#FFFFFF");
        ctx.SetBackgroundColor("#EC4899"); // Neon Pink
        ctx.SetBorder(_bordersEnabled, _defaultBorderColor, _borderThickness);
        ctx.SetIcon(MacroIcon);
        ctx.SetIconSize(_iconSize);
    }

    private void UpdateResetKey(DeckKeyActionContext ctx)
    {
        string fp = "reset_static";
        string cacheKey = GetCacheKey(ctx);

        if (_renderCache.TryGetValue(cacheKey, out var last) && last == fp && ctx.CurrentTitle == "RESET ALL")
            return;

        _renderCache[cacheKey] = fp;

        ctx.SetTitle("RESET ALL");
        ctx.SetTitleColor("#FFFFFF");
        ctx.SetBackgroundColor("#EF4444"); // Red
        ctx.SetBorder(_bordersEnabled, _defaultBorderColor, _borderThickness);
        ctx.SetIcon(ResetIcon);
        ctx.SetIconSize(_iconSize);
    }

    private void UpdateStatusKey(DeckKeyActionContext ctx)
    {
        string stateText = _isPowerActive ? "STATUS: ON" : "STATUS: OFF";
        string stateColor = _isPowerActive ? "#00FF66" : "#FFAA00";
        string fp = $"status_{_isPowerActive}";
        string cacheKey = GetCacheKey(ctx);

        if (_renderCache.TryGetValue(cacheKey, out var last) && last == fp && ctx.CurrentTitle == stateText)
            return;

        _renderCache[cacheKey] = fp;

        ctx.SetTitle(stateText);
        ctx.SetTitleColor(stateColor);
        ctx.SetBackgroundColor("#1F2937"); // Dark Slate
        ctx.SetBorder(_bordersEnabled, _defaultBorderColor, _borderThickness);
        ctx.SetIcon(StatusIcon);
        ctx.SetIconSize(_iconSize);
    }

    private void UpdateFullImageKey(DeckKeyActionContext ctx)
    {
        string fp = $"fullimage_{_isFullImageActive}";
        string cacheKey = GetCacheKey(ctx);
        if (_renderCache.TryGetValue(cacheKey, out var last) && last == fp)
            return;
        _renderCache[cacheKey] = fp;

        ctx.SetFullImageFill(_isFullImageActive);
        if (_isFullImageActive)
        {
            // Edge-to-edge full button image mode (92x96 pixels on DX8K hardware, frameless)
            // Developers can also supply custom bitmap images via ctx.SetIcon(null, @"assets\banner.png")
            ctx.SetShowTitle(false);
            ctx.SetBorder(false);
            ctx.SetIcon(FullImageIcon);
            ctx.SetIconSize(92.0);
            ctx.SetBackgroundColor("#6366F1"); // Indigo
        }
        else
        {
            // Standard framed button with title
            ctx.SetShowTitle(true);
            ctx.SetTitle("FULL FILL");
            ctx.SetTitleColor("#FFFFFF");
            ctx.SetBackgroundColor("#4F46E5");
            ctx.SetBorder(_bordersEnabled, _defaultBorderColor, _borderThickness);
            ctx.SetIcon(FullImageIcon);
            ctx.SetIconSize(_iconSize);
        }
    }

    private void UpdateAnimatedGifKey(DeckKeyActionContext ctx)
    {
        string fp = $"gif_{_isGifAnimationActive}";
        string cacheKey = GetCacheKey(ctx);
        if (_renderCache.TryGetValue(cacheKey, out var last) && last == fp)
            return;
        _renderCache[cacheKey] = fp;

        string gifPath = !string.IsNullOrWhiteSpace(_context?.PluginDirectory)
            ? System.IO.Path.Combine(_context.PluginDirectory, "assets", "sample_animation.gif")
            : "assets/sample_animation.gif";

        if (_isGifAnimationActive)
        {
            // Edge-to-edge full button animated GIF (92x96 pixels on DX8K hardware, synced at 1 FPS)
            ctx.SetFullImageFill(true);
            ctx.SetShowTitle(false);
            ctx.SetBorder(false);
            ctx.SetIcon(null, gifPath);
            ctx.SetIconSize(92.0);
            ctx.SetBackgroundColor("#18181B");
        }
        else
        {
            // Standard framed button with title and animated GIF icon (synced at 1 FPS)
            ctx.SetFullImageFill(false);
            ctx.SetShowTitle(true);
            ctx.SetTitle("ANIM GIF");
            ctx.SetTitleColor("#FFFFFF");
            ctx.SetBackgroundColor("#1E1B4B");
            ctx.SetBorder(_bordersEnabled, "#818CF8", _borderThickness);
            ctx.SetIcon(null, gifPath);
            ctx.SetIconSize(50.0);
        }
    }

    // =========================================================================
    // 8. Lifecycle: Shutdown
    // Unregisters handlers and cleans up memory when DeckX unloads the plugin
    // =========================================================================

    private void UpdateDynamicCardKey(DeckKeyActionContext ctx)
    {
        ctx.SetShowTitle(false);
        string fp = $"card_{_cardStateIndex}";
        string cacheKey = GetCacheKey(ctx);
        if (_renderCache.TryGetValue(cacheKey, out var last) && last == fp)
            return;
        _renderCache[cacheKey] = fp;

        switch (_cardStateIndex)
        {
            case 0:
                ctx.SetStatusCard(new DeckKeyCardOptions
                {
                    IconGeometry = ChatIcon,
                    IconColorHex = "#A1A1AA",
                    IconSize = 18.0,
                    BadgeText = "1m",
                    BadgeColorHex = "#71717A",
                    BodyText = "Refactor feature and review our recommendations",
                    BodyTextColorHex = "#F4F4F5",
                    BodyFontSize = 10.5,
                    BackgroundColorHex = "#18181B",
                    BorderColorHex = "#27272A",
                    BorderWidth = 1.0
                });
                break;
            case 1:
                ctx.SetStatusCard(new DeckKeyCardOptions
                {
                    IconGeometry = CheckmarkIcon,
                    IconColorHex = "#4ADE80",
                    IconSize = 18.0,
                    BadgeText = "+40 -8",
                    BadgeColorHex = "#4ADE80",
                    BodyText = "Add more features from the PRD I have",
                    BodyTextColorHex = "#F0FDF4",
                    BodyFontSize = 10.5,
                    BackgroundColorHex = "#14532D",
                    BorderColorHex = "#16A34A",
                    BorderWidth = 1.0
                });
                break;
            default:
                ctx.SetStatusCard(new DeckKeyCardOptions
                {
                    IconGeometry = ClockIcon,
                    IconColorHex = "#FB923C",
                    IconSize = 18.0,
                    BadgeText = "2m",
                    BadgeColorHex = "#FB923C",
                    BodyText = "Explore how our approach could be improved",
                    BodyTextColorHex = "#FFF7ED",
                    BodyFontSize = 10.5,
                    BackgroundColorHex = "#431407",
                    BorderColorHex = "#EA580C",
                    BorderWidth = 1.0
                });
                break;
        }
    }

    public void OnShutdown()

    {

        _context?.UnregisterLiveKey("sample.toggle_power");

        _context?.UnregisterLiveKey("Plugin: Power Toggle");

        _context?.UnregisterLiveKey("sample.live_counter");

        _context?.UnregisterLiveKey("Plugin: Tap Counter");

        _context?.UnregisterLiveKey("sample.color_cycle");

        _context?.UnregisterLiveKey("Plugin: Color Cycler");

        _context?.UnregisterLiveKey("sample.live_clock");

        _context?.UnregisterLiveKey("Plugin: Live Clock");

        _context?.UnregisterLiveKey("sample.open_url");

        _context?.UnregisterLiveKey("Plugin: Open Web Link");

        _context?.UnregisterLiveKey("sample.hotkey_macro");

        _context?.UnregisterLiveKey("Plugin: Hotkey Macro");

        _context?.UnregisterLiveKey("sample.reset_state");

        _context?.UnregisterLiveKey("Plugin: Reset All");

        _context?.UnregisterLiveKey("sample.status_badge");

        _context?.UnregisterLiveKey("Plugin: Status Badge");

        _context?.UnregisterLiveKey("sample.full_image_mode");
_context?.UnregisterLiveKey("Plugin: Full Button Image");
        _context?.UnregisterLiveKey("sample.animated_gif");
        _context?.UnregisterLiveKey("Plugin: Animated GIF");
        _context?.UnregisterLiveKey("sample.dynamic_card");
        _context?.UnregisterLiveKey("Plugin: Agent Status Card");



        _renderCache.Clear();

    }

}

