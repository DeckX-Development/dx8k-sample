using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DeckX.Core.Models;
using DeckX.Core.Plugins;
using DeckX.Core.Services;
using SkiaSharp;

namespace DX8K.Plugin.BrowserCanvasTemplate;

/// <summary>
/// Reference 480x272 Virtual Canvas plugin powered by DeckX Browser Bridge.
/// Displays live active browser tab info and provides 4 touchable control tiles.
/// </summary>
public class BrowserCanvasPlugin : IDeckXCanvasPlugin
{
    public int TargetFps => 0;
    public bool NeedsContinuousStream => false;

    public event Action? RequestRedraw;

    private IDeckXPluginContext? _context;
    private string _activeTitle = "No active browser tab";
    private string _activeUrl = "Waiting for DeckX Browser Bridge...";
    private string _lastFeedback = "Tap any tile below to control browser";
    private bool _isTabMuted = false;

    private readonly SKRect[] _tileRects =
    {
        new(20, 148, 125, 248),
        new(135, 148, 240, 248),
        new(250, 148, 355, 248),
        new(365, 148, 460, 248)
    };

    private static readonly string[] TileLabels = { "PLAY / PAUSE", "MUTE TAB", "RELOAD", "CLICK" };

    public void OnInitialize(IDeckXPluginContext context)
    {
        _context = context;
        BrowserBridgeService.Instance.EnsureStarted();

        BrowserBridgeService.Instance.ConnectionStateChanged += _ =>
        {
            RequestRedraw?.Invoke();
        };

        BrowserBridgeService.Instance.BrowserEventReceived += (evName, data) =>
        {
            if (evName is "tab.activated" or "tab.updated")
            {
                if (data.TryGetProperty("title", out var t)) _activeTitle = t.GetString() ?? _activeTitle;
                if (data.TryGetProperty("url", out var u)) _activeUrl = u.GetString() ?? _activeUrl;
                if (data.TryGetProperty("muted", out var m)) _isTabMuted = m.GetBoolean();
                RequestRedraw?.Invoke();
            }
        };
    }

    public void RenderCanvas(SKCanvas canvas, int width, int height)
    {
        canvas.Clear(new SKColor(9, 9, 11));

        bool online = BrowserBridgeService.Instance.IsExtensionConnected;

        // Top status card
        using var cardPaint = new SKPaint { Color = new SKColor(17, 17, 20), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var borderPaint = new SKPaint { Color = new SKColor(39, 39, 42), Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, IsAntialias = true };
        var topRect = new SKRoundRect(new SKRect(20, 16, width - 20, 130), 12, 12);
        canvas.DrawRoundRect(topRect, cardPaint);
        canvas.DrawRoundRect(topRect, borderPaint);

        using var dotPaint = new SKPaint { Color = online ? new SKColor(255, 255, 255) : new SKColor(82, 82, 91), IsAntialias = true };
        canvas.DrawCircle(38, 38, 5, dotPaint);

        using var labelPaint = new SKPaint { Color = new SKColor(161, 161, 170), TextSize = 12, IsAntialias = true };
        canvas.DrawText(online ? "DECKX BROWSER BRIDGE • CONNECTED" : "DECKX BROWSER BRIDGE • OFFLINE", 52, 42, labelPaint);

        using var titlePaint = new SKPaint { Color = SKColors.White, TextSize = 18, FakeBoldText = true, IsAntialias = true };
        canvas.DrawText(Truncate(_activeTitle, 38), 34, 74, titlePaint);

        using var subPaint = new SKPaint { Color = new SKColor(113, 113, 122), TextSize = 12, IsAntialias = true };
        canvas.DrawText(Truncate(_activeUrl, 56), 34, 98, subPaint);
        canvas.DrawText(Truncate(_lastFeedback, 56), 34, 118, labelPaint);

        // 4 Interactive Control Tiles
        using var tileTextPaint = new SKPaint { Color = SKColors.White, TextSize = 13, FakeBoldText = true, TextAlign = SKTextAlign.Center, IsAntialias = true };
        for (int i = 0; i < _tileRects.Length; i++)
        {
            var r = new SKRoundRect(_tileRects[i], 12, 12);
            canvas.DrawRoundRect(r, cardPaint);
            canvas.DrawRoundRect(r, borderPaint);

            string label = (i == 1 && _isTabMuted) ? "UNMUTE" : TileLabels[i];
            canvas.DrawText(label, _tileRects[i].MidX, _tileRects[i].MidY + 5, tileTextPaint);
        }
    }

    public async Task OnCanvasTouchAsync(CanvasTouchEventArgs e)
    {
        if (!string.Equals(e.Action, "click", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(e.Action, "down", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        for (int i = 0; i < _tileRects.Length; i++)
        {
            if (!_tileRects[i].Contains(e.X, e.Y)) continue;

            if (!BrowserBridgeService.Instance.IsExtensionConnected)
            {
                _lastFeedback = "Extension not connected (open Chrome/Edge)";
                RequestRedraw?.Invoke();
                return;
            }

            switch (i)
            {
                case 0:
                    await BrowserBridgeService.Instance.SendCommandAsync("media.playPause", pluginId: _context?.PluginId);
                    _lastFeedback = "Sent media.playPause";
                    break;
                case 1:
                    await BrowserBridgeService.Instance.SendCommandAsync("tab.mute", pluginId: _context?.PluginId);
                    _isTabMuted = !_isTabMuted;
                    _lastFeedback = _isTabMuted ? "Tab muted" : "Tab unmuted";
                    break;
                case 2:
                    await BrowserBridgeService.Instance.SendCommandAsync("tab.reload", pluginId: _context?.PluginId);
                    _lastFeedback = "Reloaded active tab";
                    break;
                case 3:
                    await BrowserBridgeService.Instance.SendCommandAsync("dom.click", new { selectors = new[] { "button[aria-label*='Play' i]", "button" } }, pluginId: _context?.PluginId);
                    _lastFeedback = "Sent dom.click";
                    break;
            }
            RequestRedraw?.Invoke();
            return;
        }
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    public IEnumerable<ActionItemModel> GetActions() => new[]
    {
        new ActionItemModel
        {
            Id = "canvas_page:browser_dashboard",
            ActionType = "Plugin:CanvasPage",
            Title = "Browser Canvas Dashboard",
            Description = "Full-screen 480x272 interactive browser controller canvas.",
            IconGeometry = "M12 2C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2z"
        }
    };
    public Task OnActionTriggeredAsync(string actionId, DeckKeyActionContext context) => Task.CompletedTask;
    public void OnShutdown() { }
}
