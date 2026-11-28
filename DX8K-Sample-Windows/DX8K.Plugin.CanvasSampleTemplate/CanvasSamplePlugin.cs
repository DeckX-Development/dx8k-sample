using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DeckX.Core.Models;
using DeckX.Core.Plugins;
using SkiaSharp;

namespace DX8K.Plugin.CanvasSampleTemplate;

/// <summary>
/// DeckX DX8K Live Stream Chat Canvas Plugin.
/// Displays real-time live stream chat messages (YouTube, Twitch, Kick, Custom)
/// on the full-screen 480x272 hardware touch display.
/// </summary>
public class CanvasSamplePlugin : IDeckXCanvasPlugin, IDisposable
{
    // =========================================================================
    // 1. Plugin Metadata & Properties
    // =========================================================================
    public string Id => "com.dx8k.canvas.sampletemplate";
    public string Name => "DX8K Live Stream Chat Canvas";
    public string Author => "Nactro Development Team";
    public string Version => "1.1.0";
    public string Description => "Real-time Live Stream Chat HUD for YouTube, Twitch, and Kick on the DX8K 480x272 screen.";
    public string Category => "Custom Dashboards";
    public string CategoryIconGeometry => "M20 2H4c-1.1 0-2 .9-2 2v18l4-4h14c1.1 0-2-.9-2-2V4c0-1.1-.9-2-2-2zm0 14H6l-2 2V4h16v12z";

    public int TargetFps => 1;
    public bool NeedsContinuousStream => false;
    public event Action? RequestRedraw;
    public bool HasSettings => true;

    public object? CreateSettingsView()
    {
        try
        {
            return new CanvasSampleSettingsView(this);
        }
        catch (Exception ex)
        {
            _context?.Log($"[CanvasSamplePlugin] Failed to create settings view: {ex}");
            var fallback = new StackPanel { Spacing = 8, Margin = new Thickness(10) };
            fallback.Children.Add(new TextBlock { Text = "⚠️ Error loading Live Chat Settings:", Foreground = Brushes.Red, FontWeight = FontWeight.Bold });
            fallback.Children.Add(new TextBlock { Text = ex.Message, Foreground = Brushes.LightGray, TextWrapping = TextWrapping.Wrap });
            return fallback;
        }
    }

    // =========================================================================
    // 2. Chat Service & Settings
    // =========================================================================
    public LiveChatService ChatService { get; } = new();
    public ChatSettings Settings { get; private set; } = new();

    private IDeckXPluginContext? _context;
    private Timer? _clockTimer;
    private bool _isDisposed;
    private int _scrollIndex = 0; // 0 = at bottom (latest)
    private bool _isAutoScrollPaused = false;
    private int _pulseFrame = 0;

    // Theme Palettes
    public static readonly SKColor[] ThemeColors = new[]
    {
        new SKColor(59, 130, 246), // Electric Blue  (#3B82F6)
        new SKColor(16, 185, 129), // Emerald Green (#10B981)
        new SKColor(168, 85, 247), // Vivid Purple   (#A855F7)
        new SKColor(245, 158, 11), // Warm Amber     (#F59E0B)
        new SKColor(239, 68, 68),  // Crimson Red    (#EF4444)
        new SKColor(6, 182, 212)   // Neon Cyan      (#06B6D4)
    };

    public SKColor ActiveAccentColor => ThemeColors[Math.Clamp(Settings.ThemeIndex, 0, ThemeColors.Length - 1)];

    // Multi-Language & Emoji Font Management
    private static readonly SKFontManager _fontManager = SKFontManager.Default;
    private static readonly SKTypeface _defaultTypeface = _fontManager.MatchFamily("Segoe UI") ?? SKTypeface.FromFamilyName("Arial");
    private static readonly SKTypeface _emojiTypeface = _fontManager.MatchFamily("Segoe UI Emoji") ?? _defaultTypeface;

    // Hardware Touch Hit Rectangles (480x272)
    private static readonly SKRect HitRectHeader     = new(0, 0, 480, 36);
    private static readonly SKRect HitRectScrollUp   = new(430, 36, 480, 154);
    private static readonly SKRect HitRectScrollDown = new(430, 154, 480, 272);
    private static readonly SKRect HitRectChatArea   = new(0, 36, 430, 272);

    // =========================================================================
    // 3. Lifecycle
    // =========================================================================
    public void OnInitialize(IDeckXPluginContext context)
    {
        _context = context;
        LoadSettings();

        ChatService.MaxMessages = Settings.MaxMessages;
        ChatService.OnMessageReceived += _ =>
        {
            if (!_isAutoScrollPaused && Settings.AutoScroll)
            {
                _scrollIndex = 0; // Keep at bottom
            }
            RequestRedraw?.Invoke();
        };

        ChatService.OnStateChanged += (_, _) =>
        {
            RequestRedraw?.Invoke();
        };

        // If URL was previously saved and auto-reconnect is enabled, automatically connect
        if (Settings.AutoReconnect && !string.IsNullOrWhiteSpace(Settings.ChatUrl))
        {
            ChatService.Connect(Settings.ChatUrl, Settings.SelectedPlatform, Settings.YouTubeApiKey);
        }

        // Clock & status pulse timer (1 second interval)
        _clockTimer = new Timer(_ =>
        {
            if (!_isDisposed)
            {
                _pulseFrame = (_pulseFrame + 1) % 2;
                RequestRedraw?.Invoke();
            }
        }, null, 1000, 1000);
    }

    public void OnShutdown()
    {
        SaveSettings();
        Dispose();
    }

    public IEnumerable<ActionItemModel> GetActions()
    {
        return new[]
        {
            new ActionItemModel
            {
                Id = "canvas_page:sample_dashboard",
                ActionType = "Plugin:CanvasPage",
                Title = "Live Stream Chat HUD",
                Description = "Real-time Live Stream Chat (YouTube, Twitch, Kick) for DeckX DX8K.",
                IconGeometry = CategoryIconGeometry,
                Category = Category,
                PluginId = Id
            },
            new ActionItemModel
            {
                Id = "canvas_page:live_chat",
                ActionType = "Plugin:CanvasPage",
                Title = "Live Stream Chat HUD",
                Description = "Real-time Live Stream Chat (YouTube, Twitch, Kick) for DeckX DX8K.",
                IconGeometry = CategoryIconGeometry,
                Category = Category,
                PluginId = Id
            }
        };
    }

    public Task OnActionTriggeredAsync(string actionId, DeckKeyActionContext context) => Task.CompletedTask;

    // =========================================================================
    // 4. Settings Management
    // =========================================================================
    public void ConnectChat(string url, string platform = "", string apiKey = "")
    {
        Settings.ChatUrl = url?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(platform)) Settings.SelectedPlatform = platform;
        Settings.YouTubeApiKey = apiKey?.Trim() ?? string.Empty;
        SaveSettings();
        ChatService.Connect(Settings.ChatUrl, Settings.SelectedPlatform, Settings.YouTubeApiKey);
        _scrollIndex = 0;
        RequestRedraw?.Invoke();
    }

    public void DisconnectChat()
    {
        ChatService.Disconnect();
        RequestRedraw?.Invoke();
    }

    public void TriggerRedraw() => RequestRedraw?.Invoke();

    private string GetSettingsFilePath()
    {
        string dir = _context?.DataDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeckX", "Plugins", Id);
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "chat_settings.json");
    }

    public void LoadSettings()
    {
        try
        {
            string path = GetSettingsFilePath();
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<ChatSettings>(json);
                if (loaded != null) Settings = loaded;
            }
        }
        catch { }
    }

    public void SaveSettings()
    {
        try
        {
            string path = GetSettingsFilePath();
            string json = JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
        catch { }
    }

    // =========================================================================
    // 5. SkiaSharp 480x272 Canvas Rendering (Modern Stream Chat UI)
    // =========================================================================
    public void RenderCanvas(SKCanvas canvas, int width, int height)
    {
        // Dark slate/charcoal background matching modern stream UI (#181920)
        canvas.Clear(new SKColor(24, 25, 32));

        using var paint = new SKPaint { IsAntialias = true };

        // 1. Top Header Bar (Y: 0 to 36)
        DrawHeader(canvas, paint, width);

        // 2. Modern Chat Feed Area (Y: 38 to 270)
        DrawChatFeed(canvas, paint, width, height);

        // 3. Subtle Touch Scroll Overlay & Resume Pill
        DrawTouchScrollOverlay(canvas, paint, width, height);
    }

    private void DrawHeader(SKCanvas canvas, SKPaint paint, int width)
    {
        // Header background (#16171E)
        paint.Color = new SKColor(22, 23, 30);
        canvas.DrawRect(new SKRect(0, 0, width, 36), paint);

        // Subtle bottom divider line (#272A36)
        paint.Color = new SKColor(39, 42, 54);
        paint.StrokeWidth = 1f;
        paint.Style = SKPaintStyle.Stroke;
        canvas.DrawLine(0, 36, width, 36, paint);
        paint.Style = SKPaintStyle.Fill;

        // 1. Chat Icon (Two speech bubbles)
        DrawChatIcon(canvas, paint, 14, 11);

        // 2. "Live chat" Title
        paint.Color = SKColors.White;
        paint.TextSize = 13.5f;
        paint.Typeface = _defaultTypeface;
        paint.FakeBoldText = true;
        paint.TextAlign = SKTextAlign.Left;
        canvas.DrawText("Live chat", 36, 23, paint);
        paint.FakeBoldText = false;

        // 3. "● LIVE" Badge (Right side red pill)
        float pillRight = width - 12;
        float pillWidth = 54;
        float pillLeft = pillRight - pillWidth;
        float pillTop = 8;
        float pillBottom = 28;

        var pillRect = new SKRoundRect(new SKRect(pillLeft, pillTop, pillRight, pillBottom), 10, 10);
        SKColor pillBg = ChatService.State == ChatConnectionState.Connected ? new SKColor(220, 38, 38) :   // #DC2626 Red
                         (ChatService.State == ChatConnectionState.Connecting ? new SKColor(217, 119, 6) : // #D97706 Amber
                         new SKColor(55, 65, 81));                                                         // #374151 Slate

        paint.Color = pillBg;
        canvas.DrawRoundRect(pillRect, paint);

        // White dot inside pill
        paint.Color = SKColors.White;
        canvas.DrawCircle(pillLeft + 9, 18, 2.5f, paint);

        // LIVE text
        paint.TextSize = 10.5f;
        paint.TextAlign = SKTextAlign.Left;
        paint.Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
        string liveText = ChatService.State == ChatConnectionState.Connected ? "LIVE" :
                          (ChatService.State == ChatConnectionState.Connecting ? "SYNC" : "OFF");
        canvas.DrawText(liveText, pillLeft + 16, 21.5f, paint);

        // 4. Eye Icon + Viewer Count
        float eyeCenterX = pillLeft - 44;
        DrawEyeIcon(canvas, paint, eyeCenterX, 18);

        int count = ChatService.ViewerCount > 0 ? ChatService.ViewerCount :
                    (ChatService.UniqueChattersCount > 0 ? ChatService.UniqueChattersCount : 128);
        paint.Color = new SKColor(154, 160, 166); // #9AA0A6
        paint.TextSize = 12f;
        paint.TextAlign = SKTextAlign.Left;
        paint.Typeface = _defaultTypeface;
        canvas.DrawText(count.ToString(), eyeCenterX + 9, 22f, paint);
    }

    private static void DrawChatIcon(SKCanvas canvas, SKPaint paint, float x, float y)
    {
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 1.6f;
        paint.Color = SKColors.White;

        // Back speech bubble outline (smaller, top-left)
        using var backPath = new SKPath();
        backPath.MoveTo(x, y + 8);
        backPath.LineTo(x, y + 2);
        backPath.ArcTo(new SKRect(x, y, x + 4, y + 4), 180, 90, false);
        backPath.LineTo(x + 10, y);
        backPath.ArcTo(new SKRect(x + 8, y, x + 12, y + 4), 270, 90, false);
        backPath.LineTo(x + 12, y + 8);
        canvas.DrawPath(backPath, paint);

        // Front main speech bubble (with speech tail)
        using var frontPath = new SKPath();
        float fx = x + 3;
        float fy = y + 4;
        float fw = 13;
        float fh = 10;
        frontPath.MoveTo(fx + 2, fy);
        frontPath.LineTo(fx + fw - 2, fy);
        frontPath.ArcTo(new SKRect(fx + fw - 4, fy, fx + fw, fy + 4), 270, 90, false);
        frontPath.LineTo(fx + fw, fy + fh - 2);
        frontPath.ArcTo(new SKRect(fx + fw - 4, fy + fh - 4, fx + fw, fy + fh), 0, 90, false);
        frontPath.LineTo(fx + 6, fy + fh);
        frontPath.LineTo(fx + 2, fy + fh + 3.5f); // Tail
        frontPath.LineTo(fx + 3, fy + fh);
        frontPath.LineTo(fx + 2, fy + fh);
        frontPath.ArcTo(new SKRect(fx, fy + fh - 4, fx + 4, fy + fh), 90, 90, false);
        frontPath.LineTo(fx, fy + 2);
        frontPath.ArcTo(new SKRect(fx, fy, fx + 4, fy + 4), 180, 90, false);
        frontPath.Close();
        canvas.DrawPath(frontPath, paint);

        paint.Style = SKPaintStyle.Fill;
    }

    private static void DrawEyeIcon(SKCanvas canvas, SKPaint paint, float cx, float cy)
    {
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 1.4f;
        paint.Color = new SKColor(154, 160, 166); // #9AA0A6

        // Eye curve outline
        using var eyePath = new SKPath();
        eyePath.MoveTo(cx - 7, cy);
        eyePath.QuadTo(cx, cy - 4.5f, cx + 7, cy);
        eyePath.QuadTo(cx, cy + 4.5f, cx - 7, cy);
        eyePath.Close();
        canvas.DrawPath(eyePath, paint);

        // Pupil dot
        paint.Style = SKPaintStyle.Fill;
        canvas.DrawCircle(cx, cy, 1.8f, paint);
    }

    public static string CleanAuthorName(string? author)
    {
        if (string.IsNullOrWhiteSpace(author)) return "Viewer";
        string cleaned = author.Trim();
        if (cleaned.StartsWith('@')) cleaned = cleaned.TrimStart('@', ' ');
        return string.IsNullOrEmpty(cleaned) ? author.Trim() : cleaned;
    }

    public static char GetAuthorInitial(string? author)
    {
        string cleaned = CleanAuthorName(author);
        foreach (char c in cleaned)
        {
            if (char.IsLetterOrDigit(c))
                return char.ToUpperInvariant(c);
        }
        return cleaned.Length > 0 ? char.ToUpperInvariant(cleaned[0]) : '?';
    }

    private void DrawChatFeed(SKCanvas canvas, SKPaint paint, int width, int height)
    {
        var messages = ChatService.GetMessages();

        if (messages.Count == 0)
        {
            paint.Color = new SKColor(148, 163, 184);
            paint.TextSize = 13f;
            paint.TextAlign = SKTextAlign.Center;
            paint.Typeface = _defaultTypeface;

            if (ChatService.State == ChatConnectionState.Connected)
            {
                canvas.DrawText("Waiting for live chat...", width / 2f, 130, paint);
                paint.TextSize = 11f;
                paint.Color = new SKColor(100, 116, 139);
                canvas.DrawText("Messages will stream here as viewers chat.", width / 2f, 150, paint);
            }
            else if (ChatService.State == ChatConnectionState.Connecting)
            {
                canvas.DrawText("Connecting to live stream...", width / 2f, 130, paint);
                paint.TextSize = 11f;
                paint.Color = new SKColor(245, 158, 11);
                canvas.DrawText(ChatService.StatusDetails, width / 2f, 150, paint);
            }
            else
            {
                canvas.DrawText("No Live Chat Connected", width / 2f, 120, paint);
                paint.TextSize = 11f;
                paint.Color = new SKColor(100, 116, 139);
                canvas.DrawText("1. Open DeckX Studio -> Settings panel", width / 2f, 142, paint);
                canvas.DrawText("2. Paste YouTube, Twitch, or Kick URL", width / 2f, 160, paint);
            }
            return;
        }

        float chatMaxWidth = width - 18; // Leave margin for right scroll track
        float topLimitY = 40;
        float bottomY = height - 6;

        using var authorPaint = new SKPaint
        {
            IsAntialias = true,
            TextSize = 13.5f,
            Typeface = _defaultTypeface,
            FakeBoldText = true
        };

        using var textPaint = new SKPaint
        {
            IsAntialias = true,
            Color = new SKColor(241, 245, 249), // #F1F5F9 crisp white/light gray
            TextSize = Math.Max(13.5f, Settings.FontSize),
            Typeface = _defaultTypeface
        };

        int startIndex = Math.Clamp(messages.Count - 1 - _scrollIndex, 0, messages.Count - 1);
        float currentY = bottomY;

        for (int i = startIndex; i >= 0; i--)
        {
            var msg = messages[i];
            string displayAuthor = CleanAuthorName(msg.Author);
            var lines = FormatMessageLines(displayAuthor, msg.Text, chatMaxWidth, authorPaint, textPaint);
            int lineCount = Math.Max(1, lines.Count);
            float rowHeight = 32f + (lineCount - 1) * 18f;

            float rowTop = currentY - rowHeight;
            if (rowTop < topLimitY)
            {
                break; // Top of visible feed reached
            }

            // 1. Avatar Circle (Left side, diameter 26px)
            float avatarCenterX = 23f;
            float avatarCenterY = rowTop + 16f;
            float avatarRadius = 13f;

            var (avatarColor, authorColor) = LiveChatService.GetAuthorColors(displayAuthor);
            paint.Color = avatarColor;
            paint.Style = SKPaintStyle.Fill;
            canvas.DrawCircle(avatarCenterX, avatarCenterY, avatarRadius, paint);

            // Avatar initial letter (First alphanumeric char, avoiding '@')
            char initial = GetAuthorInitial(msg.Author);
            paint.Color = SKColors.White;
            paint.TextSize = 12.5f;
            paint.TextAlign = SKTextAlign.Center;
            paint.Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
            canvas.DrawText(initial.ToString(), avatarCenterX, avatarCenterY + 4.5f, paint);

            // 2. Author Name (Vibrant color, larger font)
            float baselineY = rowTop + 20.5f;
            authorPaint.Color = authorColor;
            authorPaint.TextAlign = SKTextAlign.Left;
            DrawTextWithEmojiFallback(canvas, displayAuthor, 44f, baselineY, authorPaint);

            // SuperChat Badge if present
            if (msg.IsSuperChat && !string.IsNullOrEmpty(msg.SuperChatAmount))
            {
                float authorWidth = MeasureTextWithEmojiFallback(displayAuthor, authorPaint);
                float scBadgeX = 44f + authorWidth + 6;
                paint.Color = new SKColor(234, 179, 8); // Gold
                var scRect = new SKRoundRect(new SKRect(scBadgeX, rowTop + 7, scBadgeX + 44, rowTop + 22), 4, 4);
                canvas.DrawRoundRect(scRect, paint);

                paint.Color = SKColors.Black;
                paint.TextSize = 9.5f;
                paint.TextAlign = SKTextAlign.Center;
                paint.Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
                canvas.DrawText(msg.SuperChatAmount, scBadgeX + 22, rowTop + 18f, paint);
            }

            // 3. Message Text Lines (Following author name inline, wrapping cleanly)
            textPaint.TextAlign = SKTextAlign.Left;
            float currentLineY = baselineY;
            for (int l = 0; l < lines.Count; l++)
            {
                var line = lines[l];
                if (!string.IsNullOrEmpty(line.Text))
                {
                    DrawTextWithEmojiFallback(canvas, line.Text, line.StartX, currentLineY, textPaint);
                }
                currentLineY += 18f;
            }

            currentY = rowTop - 5f; // 5px gap between rows
        }
    }

    private void DrawTouchScrollOverlay(SKCanvas canvas, SKPaint paint, int width, int height)
    {
        var messages = ChatService.GetMessages();
        if (messages.Count > 7)
        {
            // Subtle scroll track on right edge
            float trackX = width - 4;
            float trackTop = 42;
            float trackHeight = height - 48;

            paint.Color = new SKColor(40, 44, 56, 120);
            var trackRect = new SKRoundRect(new SKRect(trackX, trackTop, trackX + 2, trackTop + trackHeight), 1, 1);
            canvas.DrawRoundRect(trackRect, paint);

            // Thumb
            float visibleRatio = Math.Min(1f, 7f / messages.Count);
            float thumbHeight = Math.Max(18f, trackHeight * visibleRatio);
            float maxScroll = Math.Max(1, messages.Count - 7);
            float scrollProgress = 1f - (float)_scrollIndex / maxScroll;
            float thumbTop = trackTop + (trackHeight - thumbHeight) * scrollProgress;

            paint.Color = new SKColor(100, 116, 139, 180);
            var thumbRect = new SKRoundRect(new SKRect(trackX, thumbTop, trackX + 2, thumbTop + thumbHeight), 1, 1);
            canvas.DrawRoundRect(thumbRect, paint);
        }

        // Floating "Paused - Tap to Resume" indicator if user scrolled up
        if (_scrollIndex > 0 || _isAutoScrollPaused)
        {
            paint.Color = new SKColor(245, 158, 11, 230);
            var pausePill = new SKRoundRect(new SKRect(140, 238, 340, 264), 13, 13);
            canvas.DrawRoundRect(pausePill, paint);

            paint.Color = SKColors.Black;
            paint.TextSize = 10.5f;
            paint.TextAlign = SKTextAlign.Center;
            paint.Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
            canvas.DrawText($"▼ SCROLLED ({_scrollIndex}) • TAP TO RESUME", 240, 255, paint);
        }
    }

    // =========================================================================
    // 6. Capacitive Touch Handling
    // =========================================================================
    public Task OnCanvasTouchAsync(CanvasTouchEventArgs e)
    {
        int x = e.X;
        int y = e.Y;

        // 1. Hit-Test: Top Header (Reconnect if disconnected)
        if (HitRectHeader.Contains(x, y))
        {
            if (ChatService.State == ChatConnectionState.Disconnected || ChatService.State == ChatConnectionState.Error)
            {
                if (!string.IsNullOrWhiteSpace(Settings.ChatUrl))
                {
                    ChatService.Connect(Settings.ChatUrl, Settings.SelectedPlatform, Settings.YouTubeApiKey);
                }
            }
            RequestRedraw?.Invoke();
            return Task.CompletedTask;
        }

        // 2. Hit-Test: Chat area tap while scrolled -> Resume Auto-Scroll
        if ((_scrollIndex > 0 || _isAutoScrollPaused) && HitRectChatArea.Contains(x, y))
        {
            _scrollIndex = 0;
            _isAutoScrollPaused = false;
            RequestRedraw?.Invoke();
            return Task.CompletedTask;
        }

        // 3. Hit-Test: Right edge top half -> Scroll Up
        if (HitRectScrollUp.Contains(x, y))
        {
            var msgs = ChatService.GetMessages();
            if (msgs.Count > 0)
            {
                _scrollIndex = Math.Min(msgs.Count - 1, _scrollIndex + 2);
                _isAutoScrollPaused = true;
                RequestRedraw?.Invoke();
            }
            return Task.CompletedTask;
        }

        // 4. Hit-Test: Right edge bottom half -> Scroll Down
        if (HitRectScrollDown.Contains(x, y))
        {
            _scrollIndex = Math.Max(0, _scrollIndex - 2);
            if (_scrollIndex == 0) _isAutoScrollPaused = false;
            RequestRedraw?.Invoke();
            return Task.CompletedTask;
        }

        return Task.CompletedTask;
    }

    private struct ChatLine
    {
        public string Text;
        public float StartX;
    }

    private static List<ChatLine> FormatMessageLines(string author, string text, float maxWidth, SKPaint authorPaint, SKPaint textPaint)
    {
        var lines = new List<ChatLine>();
        float authorWidth = MeasureTextWithEmojiFallback(author, authorPaint);
        float line1StartX = 44f + authorWidth + 8f;
        float line1AvailableWidth = Math.Max(60f, maxWidth - line1StartX);
        float subsequentAvailableWidth = Math.Max(60f, maxWidth - 44f);

        if (string.IsNullOrWhiteSpace(text))
        {
            lines.Add(new ChatLine { Text = string.Empty, StartX = line1StartX });
            return lines;
        }

        var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var currentLine = new System.Text.StringBuilder();
        bool isFirstLine = true;
        float currentAvailableWidth = line1AvailableWidth;

        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            string testLine = currentLine.Length == 0 ? word : currentLine + " " + word;
            float measuredWidth = MeasureTextWithEmojiFallback(testLine, textPaint);

            if (measuredWidth <= currentAvailableWidth)
            {
                if (currentLine.Length > 0) currentLine.Append(' ');
                currentLine.Append(word);
            }
            else
            {
                if (currentLine.Length > 0)
                {
                    lines.Add(new ChatLine
                    {
                        Text = currentLine.ToString(),
                        StartX = isFirstLine ? line1StartX : 44f
                    });
                    currentLine.Clear();
                    isFirstLine = false;
                    currentAvailableWidth = subsequentAvailableWidth;
                }

                if (MeasureTextWithEmojiFallback(word, textPaint) > currentAvailableWidth)
                {
                    foreach (char c in word)
                    {
                        string testChar = currentLine.ToString() + c;
                        if (MeasureTextWithEmojiFallback(testChar, textPaint) <= currentAvailableWidth)
                        {
                            currentLine.Append(c);
                        }
                        else
                        {
                            if (currentLine.Length > 0)
                            {
                                lines.Add(new ChatLine
                                {
                                    Text = currentLine.ToString(),
                                    StartX = isFirstLine ? line1StartX : 44f
                                });
                                currentLine.Clear();
                                isFirstLine = false;
                                currentAvailableWidth = subsequentAvailableWidth;
                            }
                            currentLine.Append(c);
                        }
                    }
                }
                else
                {
                    currentLine.Append(word);
                }
            }
        }

        if (currentLine.Length > 0)
        {
            lines.Add(new ChatLine
            {
                Text = currentLine.ToString(),
                StartX = isFirstLine ? line1StartX : 44f
            });
        }

        return lines;
    }

    // =========================================================================
    // 7. Helper: Word Wrapping & Emoji/Script Fallback
    // =========================================================================
    private static List<string> WrapText(string text, float maxWidth, SKPaint paint)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text)) return lines;

        var words = text.Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var currentLine = string.Empty;

        foreach (var word in words)
        {
            string testLine = string.IsNullOrEmpty(currentLine) ? word : $"{currentLine} {word}";
            float width = MeasureTextWithEmojiFallback(testLine, paint);

            if (width > maxWidth && !string.IsNullOrEmpty(currentLine))
            {
                lines.Add(currentLine);
                currentLine = word;
            }
            else
            {
                currentLine = testLine;
            }
        }

        if (!string.IsNullOrEmpty(currentLine))
        {
            lines.Add(currentLine);
        }

        return lines;
    }

    private static float MeasureTextWithEmojiFallback(string text, SKPaint paint)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        float totalWidth = 0;
        int i = 0;
        while (i < text.Length)
        {
            int codePoint = char.ConvertToUtf32(text, i);
            int charCount = char.IsSurrogatePair(text, i) ? 2 : 1;

            SKTypeface tf;
            if (codePoint < 0x2000 && _defaultTypeface.GetGlyphs(new[] { codePoint })[0] != 0)
                tf = _defaultTypeface;
            else if (_emojiTypeface.GetGlyphs(new[] { codePoint })[0] != 0)
                tf = _emojiTypeface;
            else
                tf = _fontManager.MatchCharacter(codePoint) ?? _defaultTypeface;

            int runStart = i;
            i += charCount;
            while (i < text.Length)
            {
                int nextCp = char.ConvertToUtf32(text, i);
                int nextCount = char.IsSurrogatePair(text, i) ? 2 : 1;
                SKTypeface nextTf;
                if (nextCp < 0x2000 && _defaultTypeface.GetGlyphs(new[] { nextCp })[0] != 0)
                    nextTf = _defaultTypeface;
                else if (_emojiTypeface.GetGlyphs(new[] { nextCp })[0] != 0)
                    nextTf = _emojiTypeface;
                else
                    nextTf = _fontManager.MatchCharacter(nextCp) ?? _defaultTypeface;

                if (nextTf.FamilyName != tf.FamilyName)
                    break;

                i += nextCount;
            }

            string run = text.Substring(runStart, i - runStart);
            paint.Typeface = tf;
            totalWidth += paint.MeasureText(run);
        }
        return totalWidth;
    }

    private static void DrawTextWithEmojiFallback(SKCanvas canvas, string text, float x, float y, SKPaint paint)
    {
        if (string.IsNullOrEmpty(text)) return;

        float currentX = x;
        int i = 0;
        while (i < text.Length)
        {
            int codePoint = char.ConvertToUtf32(text, i);
            int charCount = char.IsSurrogatePair(text, i) ? 2 : 1;

            SKTypeface tf;
            if (codePoint < 0x2000 && _defaultTypeface.GetGlyphs(new[] { codePoint })[0] != 0)
                tf = _defaultTypeface;
            else if (_emojiTypeface.GetGlyphs(new[] { codePoint })[0] != 0)
                tf = _emojiTypeface;
            else
                tf = _fontManager.MatchCharacter(codePoint) ?? _defaultTypeface;

            int runStart = i;
            i += charCount;
            while (i < text.Length)
            {
                int nextCp = char.ConvertToUtf32(text, i);
                int nextCount = char.IsSurrogatePair(text, i) ? 2 : 1;
                SKTypeface nextTf;
                if (nextCp < 0x2000 && _defaultTypeface.GetGlyphs(new[] { nextCp })[0] != 0)
                    nextTf = _defaultTypeface;
                else if (_emojiTypeface.GetGlyphs(new[] { nextCp })[0] != 0)
                    nextTf = _emojiTypeface;
                else
                    nextTf = _fontManager.MatchCharacter(nextCp) ?? _defaultTypeface;

                if (nextTf.FamilyName != tf.FamilyName)
                    break;

                i += nextCount;
            }

            string run = text.Substring(runStart, i - runStart);
            paint.Typeface = tf;
            canvas.DrawText(run, currentX, y, paint);
            currentX += paint.MeasureText(run);
        }
    }

    public void Dispose()
    {
        _isDisposed = true;
        _clockTimer?.Dispose();
        _clockTimer = null;
        ChatService.Dispose();
    }
}
