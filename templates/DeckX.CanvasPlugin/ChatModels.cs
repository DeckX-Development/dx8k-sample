using System;
using SkiaSharp;

namespace DX8K.Plugin.CanvasSampleTemplate;

public enum LiveChatPlatform
{
    None,
    YouTube,
    Twitch,
    Kick,
    Custom
}

public enum ChatConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    WaitingForStream,
    Error
}

public class ChatMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Author { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public LiveChatPlatform Platform { get; set; } = LiveChatPlatform.Custom;
    public string? Badge { get; set; }
    public SKColor AuthorColor { get; set; } = SKColors.Cyan;
    public SKColor AvatarColor { get; set; } = new SKColor(59, 130, 246);
    public bool IsModerator { get; set; }
    public bool IsOwner { get; set; }
    public bool IsSuperChat { get; set; }
    public string? SuperChatAmount { get; set; }
}

public class ChatSettings
{
    public string SelectedPlatform { get; set; } = "YouTube";
    public string ChatUrl { get; set; } = string.Empty;
    public string YouTubeApiKey { get; set; } = string.Empty;
    public bool AutoReconnect { get; set; } = true;
    public float FontSize { get; set; } = 13.5f;
    public bool AutoScroll { get; set; } = true;
    public bool ShowTimestamps { get; set; } = true;
    public int MaxMessages { get; set; } = 80;
    public int ThemeIndex { get; set; } = 0;
}
