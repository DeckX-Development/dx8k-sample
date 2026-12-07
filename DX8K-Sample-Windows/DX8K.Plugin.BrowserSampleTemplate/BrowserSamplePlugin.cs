using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using DeckX.Core.Models;
using DeckX.Core.Plugins;
using DeckX.Core.Services;

namespace DX8K.Plugin.BrowserSampleTemplate;

/// <summary>
/// Reference 8-button plugin demonstrating universal browser control via DeckX Browser Bridge.
/// Works across any website once the user allows the site in the DeckX Browser Bridge popup.
/// </summary>
public class BrowserSamplePlugin : IDeckXPlugin
{
    private const string GlobeIcon = "M12 2C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm-1 17.93c-3.95-.49-7-3.85-7-7.93 0-.62.08-1.21.21-1.79L9 15v1c0 1.1.9 2 2 2v1.93zm6.9-2.54c-.26-.81-1-1.39-1.9-1.39h-1v-3c0-.55-.45-1-1-1H8v-2h2c.55 0 1-.45 1-1V7h2c1.1 0 2-.9 2-2v-.41c2.93 1.19 5 4.06 5 7.41 0 2.08-.8 3.97-2.1 5.39z";
    private const string PlayIcon = "M8 5v14l11-7z";
    private const string MuteIcon = "M16.5 12c0-1.77-1.02-3.29-2.5-4.03v2.21l2.45 2.45c.03-.2.05-.41.05-.63zm2.5 0c0 .94-.2 1.82-.54 2.64l1.51 1.51C20.63 14.91 21 13.5 21 12c0-4.28-2.99-7.86-7-8.77v2.06c2.89.86 5 3.54 5 6.71zM4.27 3L3 4.27 7.73 9H3v6h4l5 5v-6.73l4.25 4.25c-.67.52-1.42.93-2.25 1.18v2.06c1.38-.31 2.63-.95 3.69-1.81L19.73 21 21 19.73l-9-9L4.27 3zM12 4L9.91 6.09 12 8.18V4z";
    private const string RefreshIcon = "M17.65 6.35A7.958 7.958 0 0012 4c-4.42 0-7.99 3.58-7.99 8s3.57 8 7.99 8c3.73 0 6.84-2.55 7.73-6h-2.08A5.99 5.99 0 0112 18c-3.31 0-6-2.69-6-6s2.69-6 6-6c1.66 0 3.14.69 4.22 1.78L13 11h7V4l-2.35 2.35z";
    private const string ClickIcon = "M13 7h-2v4H7v2h4v4h2v-4h4v-2h-4V7zm-1-5C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm0 18c-4.41 0-8-3.59-8-8s3.59-8 8-8 8 3.59 8 8-3.59 8-8 8z";
    private const string TextIcon = "M2.5 4v3h5v12h3V7h5V4h-13zm19 5h-9v3h3v7h3v-7h3V9z";
    private const string OpenIcon = "M19 19H5V5h7V3H5c-1.11 0-2 .9-2 2v14c0 1.1.89 2 2 2h14c1.1 0 2-.9 2-2v-7h-2v7zM14 3v2h3.59l-9.83 9.83 1.41 1.41L19 6.41V10h2V3h-7z";
    private const string TabIcon = "M21 3H3c-1.1 0-2 .9-2 2v14c0 1.1.9 2 2 2h18c1.1 0 2-.9 2-2V5c0-1.1-.9-2-2-2zm0 16H3V5h10v4h8v10z";

    private IDeckXPluginContext? _context;
    private string _activeTabTitle = "ACTIVE TAB";

    public void OnInitialize(IDeckXPluginContext context)
    {
        _context = context;
        BrowserBridgeService.Instance.EnsureStarted();

        BrowserBridgeService.Instance.ConnectionStateChanged += _ =>
        {
            _context?.TriggerKeyUpdate("browser_sample.status", UpdateStatusKey);
        };

        BrowserBridgeService.Instance.BrowserEventReceived += (evName, data) =>
        {
            if (evName is "tab.activated" or "tab.updated" && data.TryGetProperty("title", out var t))
            {
                _activeTabTitle = Truncate(t.GetString() ?? "ACTIVE TAB", 12);
                _context?.TriggerKeyUpdate("browser_sample.active_tab", UpdateActiveTabKey);
            }
        };

        context.RegisterLiveKey("browser_sample.status", UpdateStatusKey);
        context.RegisterLiveKey("browser_sample.active_tab", UpdateActiveTabKey);
    }

    public IEnumerable<ActionItemModel> GetActions() => new[]
    {
        MakeAction("browser_sample.status", "Browser: Bridge Status", GlobeIcon),
        MakeAction("browser_sample.media_toggle", "Browser: Play / Pause", PlayIcon),
        MakeAction("browser_sample.tab_mute", "Browser: Mute Tab", MuteIcon),
        MakeAction("browser_sample.tab_reload", "Browser: Reload Tab", RefreshIcon),
        MakeAction("browser_sample.dom_click", "Browser: Click Element", ClickIcon),
        MakeAction("browser_sample.dom_read", "Browser: Read Page Title", TextIcon),
        MakeAction("browser_sample.open_url", "Browser: Open URL", OpenIcon),
        MakeAction("browser_sample.active_tab", "Browser: Active Tab Info", TabIcon)
    };

    private ActionItemModel MakeAction(string id, string title, string icon) => new()
    {
        Id = id,
        Title = title,
        ActionType = title,
        IconGeometry = icon
    };

    public async Task OnActionTriggeredAsync(string actionId, DeckKeyActionContext context)
    {
        if (!BrowserBridgeService.Instance.IsExtensionConnected && actionId != "browser_sample.status")
        {
            context.ShowAlert("Connect DeckX Browser Bridge extension first.");
            return;
        }

        switch (actionId)
        {
            case "browser_sample.status":
            case "Browser: Bridge Status":
                UpdateStatusKey(context);
                context.ShowAlert(BrowserBridgeService.Instance.IsExtensionConnected ? "Browser Bridge: Connected" : "Browser Bridge: Waiting...");
                break;

            case "browser_sample.media_toggle":
            case "Browser: Play / Pause":
                await SendAndNotifyAsync("media.playPause", null, context, "Media Toggled", _context?.PluginId);
                break;

            case "browser_sample.tab_mute":
            case "Browser: Mute Tab":
                await SendAndNotifyAsync("tab.mute", null, context, "Tab Mute Toggled", _context?.PluginId);
                break;

            case "browser_sample.tab_reload":
            case "Browser: Reload Tab":
                await SendAndNotifyAsync("tab.reload", null, context, "Tab Reloaded", _context?.PluginId);
                break;

            case "browser_sample.dom_click":
            case "Browser: Click Element":
                // Generic selector example: clicks primary button or play button on any allowed site
                await SendAndNotifyAsync("dom.click", new { selectors = new[] { "button[aria-label*='Play' i]", "button" } }, context, "Element Clicked", _context?.PluginId);
                break;

            case "browser_sample.dom_read":
            case "Browser: Read Page Title":
            {
                var res = await BrowserBridgeService.Instance.SendCommandAsync("dom.getText", new { selector = "h1" }, pluginId: _context?.PluginId);
                string msg = ExtractTextResult(res) ?? "No <h1> found (allow site in extension popup)";
                context.ShowAlert(Truncate(msg, 40));
                break;
            }

            case "browser_sample.open_url":
            case "Browser: Open URL":
                await BrowserBridgeService.Instance.SendCommandAsync("tab.open", new { url = "https://www.youtube.com" }, pluginId: _context?.PluginId);
                context.ShowAlert("Opened URL");
                break;

            case "browser_sample.active_tab":
            case "Browser: Active Tab Info":
            {
                var res = await BrowserBridgeService.Instance.SendCommandAsync("tab.getActive", pluginId: _context?.PluginId);
                if (res.HasValue && res.Value.TryGetProperty("result", out var r) && r.TryGetProperty("title", out var t))
                {
                    _activeTabTitle = Truncate(t.GetString() ?? "TAB", 12);
                    context.SetTitle(_activeTabTitle);
                }
                break;
            }
        }
    }

    private static async Task SendAndNotifyAsync(string action, object? parameters, DeckKeyActionContext context, string okMsg, string? pluginId)
    {
        var res = await BrowserBridgeService.Instance.SendCommandAsync(action, parameters, pluginId: pluginId);
        if (res.HasValue && res.Value.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String)
        {
            string e = err.GetString() ?? "Error";
            if (e.StartsWith("PERMISSION_REQUIRED:", StringComparison.Ordinal))
            {
                context.ShowAlert("Allow this site in DeckX Browser Bridge popup!");
                return;
            }
            context.ShowAlert(e);
            return;
        }
        context.ShowAlert(okMsg);
    }

    private static string? ExtractTextResult(JsonElement? res)
    {
        if (res.HasValue && res.Value.TryGetProperty("result", out var r) && r.TryGetProperty("text", out var t))
            return t.GetString();
        return null;
    }

    private void UpdateStatusKey(DeckKeyActionContext ctx)
    {
        bool online = BrowserBridgeService.Instance.IsExtensionConnected;
        ctx.SetTitle(online ? "ONLINE" : "OFFLINE");
        ctx.SetBackgroundColor(online ? "#10B981" : "#18181B");
        ctx.SetBorder(true, online ? "#34D399" : "#3F3F46", 1.5);
        ctx.SetIcon(GlobeIcon);
    }

    private void UpdateActiveTabKey(DeckKeyActionContext ctx)
    {
        ctx.SetTitle(_activeTabTitle);
        ctx.SetIcon(TabIcon);
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

    public void OnShutdown() { }
}
