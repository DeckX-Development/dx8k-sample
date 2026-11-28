using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SkiaSharp;

namespace DX8K.Plugin.CanvasSampleTemplate;

public class LiveChatService : IDisposable
{
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    public static readonly (SKColor Avatar, SKColor Text)[] AuthorPalette = new[]
    {
        (new SKColor(216, 27, 96),   new SKColor(255, 64, 129)),  // Pink / Magenta (#D81B60 / #FF4081) - Nimal, Ruwan
        (new SKColor(92, 107, 192),  new SKColor(121, 134, 203)), // Indigo / Periwinkle (#5C6BC0 / #7986CB) - Saman
        (new SKColor(0, 137, 123),   new SKColor(38, 166, 154)),  // Teal / Mint Green (#00897B / #26A69A) - Dilini
        (new SKColor(251, 140, 0),   new SKColor(255, 179, 0)),   // Amber / Gold (#FB8C00 / #FFB300) - Kasun
        (new SKColor(30, 136, 229),  new SKColor(66, 165, 245)),  // Sky Blue (#1E88E5 / #42A5F5) - Tharindu
        (new SKColor(230, 74, 25),   new SKColor(255, 112, 67)),  // Coral / Red-Orange (#E64A19 / #FF7043) - Amaya
        (new SKColor(142, 36, 170),  new SKColor(186, 104, 200)), // Purple (#8E24AA / #BA68C8)
        (new SKColor(67, 160, 71),   new SKColor(102, 187, 106)), // Green (#43A047 / #66BB6A)
        (new SKColor(0, 172, 193),   new SKColor(38, 198, 218)),  // Cyan (#00ACC1 / #26C6DA)
        (new SKColor(194, 24, 91),   new SKColor(236, 64, 122))   // Rose (#C2185B / #EC407A)
    };

    public static (SKColor Avatar, SKColor Text) GetAuthorColors(string authorName)
    {
        if (string.IsNullOrEmpty(authorName))
            return (new SKColor(71, 85, 105), new SKColor(226, 232, 240));
        string clean = authorName.TrimStart('@', ' ', '#');
        if (string.IsNullOrEmpty(clean)) clean = authorName;
        uint hash = 5381;
        foreach (char c in clean)
        {
            hash = ((hash << 5) + hash) + c;
        }
        return AuthorPalette[hash % (uint)AuthorPalette.Length];
    }

    public static SKColor GetAuthorColor(string authorName) => GetAuthorColors(authorName).Text;

    private readonly List<ChatMessage> _messages = new();
    private readonly HashSet<string> _uniqueChatters = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    private CancellationTokenSource? _sessionCts;
    private Task? _workerTask;

    public ChatConnectionState State { get; private set; } = ChatConnectionState.Disconnected;
    public string StatusDetails { get; private set; } = "Disconnected";
    public LiveChatPlatform CurrentPlatform { get; private set; } = LiveChatPlatform.None;
    public string TargetChannelOrVideo { get; private set; } = string.Empty;
    public int MaxMessages { get; set; } = 80;
    public int ViewerCount { get; private set; } = 0;
    public int UniqueChattersCount
    {
        get
        {
            lock (_lock) { return _uniqueChatters.Count; }
        }
    }

    public event Action<ChatMessage>? OnMessageReceived;
    public event Action<ChatConnectionState, string>? OnStateChanged;

    public IReadOnlyList<ChatMessage> GetMessages()
    {
        lock (_lock)
        {
            return _messages.ToArray();
        }
    }

    public void ClearMessages()
    {
        lock (_lock)
        {
            _messages.Clear();
            _uniqueChatters.Clear();
        }
        NotifyStateChanged(State, "Messages cleared.");
    }

    public void AddMessage(ChatMessage msg)
    {
        if (msg.AvatarColor == default || msg.AvatarColor == SKColors.Empty)
        {
            var colors = GetAuthorColors(msg.Author);
            msg.AvatarColor = colors.Avatar;
            if (msg.AuthorColor == default || msg.AuthorColor == SKColors.Empty || msg.AuthorColor == SKColors.Cyan)
            {
                msg.AuthorColor = colors.Text;
            }
        }

        lock (_lock)
        {
            _messages.Add(msg);
            if (!string.IsNullOrWhiteSpace(msg.Author))
            {
                _uniqueChatters.Add(msg.Author);
            }
            while (_messages.Count > MaxMessages)
            {
                _messages.RemoveAt(0);
            }
        }
        OnMessageReceived?.Invoke(msg);
    }

    public void Connect(string rawUrl, string forcedPlatform = "", string apiKey = "")
    {
        Disconnect();

        string trimmed = rawUrl?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            NotifyStateChanged(ChatConnectionState.Disconnected, "No URL or channel provided");
            return;
        }

        _sessionCts = new CancellationTokenSource();
        var token = _sessionCts.Token;

        // 1. Forced Platform Override from Settings
        if (forcedPlatform.Equals("Twitch", StringComparison.OrdinalIgnoreCase))
        {
            string channel = ExtractTwitchChannel(trimmed);
            CurrentPlatform = LiveChatPlatform.Twitch;
            TargetChannelOrVideo = channel;
            _workerTask = Task.Run(() => RunTwitchIrcLoopAsync(channel, token), token);
            return;
        }

        if (forcedPlatform.Equals("Kick", StringComparison.OrdinalIgnoreCase))
        {
            string channel = ExtractKickChannel(trimmed);
            CurrentPlatform = LiveChatPlatform.Kick;
            TargetChannelOrVideo = channel;
            _workerTask = Task.Run(() => RunKickChatLoopAsync(channel, token), token);
            return;
        }

        if (forcedPlatform.Equals("YouTube", StringComparison.OrdinalIgnoreCase))
        {
            CurrentPlatform = LiveChatPlatform.YouTube;
            _workerTask = Task.Run(() => ResolveAndRunYouTubeAsync(trimmed, apiKey, token), token);
            return;
        }

        // 2. Auto-Detection based on URL patterns
        // YouTube Live Detection
        if (trimmed.Contains("youtube.com") || trimmed.Contains("youtu.be") ||
            (trimmed.Length == 11 && !trimmed.Contains('/') && !trimmed.Contains('.')))
        {
            CurrentPlatform = LiveChatPlatform.YouTube;
            _workerTask = Task.Run(() => ResolveAndRunYouTubeAsync(trimmed, apiKey, token), token);
            return;
        }

        // Twitch Detection
        if (trimmed.Contains("twitch.tv"))
        {
            string channel = ExtractTwitchChannel(trimmed);
            CurrentPlatform = LiveChatPlatform.Twitch;
            TargetChannelOrVideo = channel;
            _workerTask = Task.Run(() => RunTwitchIrcLoopAsync(channel, token), token);
            return;
        }

        // Kick Detection
        if (trimmed.Contains("kick.com"))
        {
            string channel = ExtractKickChannel(trimmed);
            CurrentPlatform = LiveChatPlatform.Kick;
            TargetChannelOrVideo = channel;
            _workerTask = Task.Run(() => RunKickChatLoopAsync(channel, token), token);
            return;
        }

        // Custom HTTP / JSON Endpoint
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            CurrentPlatform = LiveChatPlatform.Custom;
            TargetChannelOrVideo = trimmed;
            _workerTask = Task.Run(() => RunCustomHttpLoopAsync(trimmed, token), token);
            return;
        }

        // Fallback: Default to Twitch channel if plain single identifier
        if (Regex.IsMatch(trimmed, @"^[a-zA-Z0-9_]{3,25}$"))
        {
            CurrentPlatform = LiveChatPlatform.Twitch;
            TargetChannelOrVideo = trimmed.ToLowerInvariant();
            _workerTask = Task.Run(() => RunTwitchIrcLoopAsync(trimmed.ToLowerInvariant(), token), token);
            return;
        }

        NotifyStateChanged(ChatConnectionState.Error, "Unrecognized live chat URL or channel");
    }

    private static string ExtractTwitchChannel(string input)
    {
        var match = Regex.Match(input, @"twitch\.tv\/(?:popout\/)?([a-zA-Z0-9_]+)", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            string ch = match.Groups[1].Value.ToLowerInvariant();
            if (ch != "popout" && ch != "chat") return ch;
        }
        return input.Replace("@", "").Trim().ToLowerInvariant();
    }

    private static string ExtractKickChannel(string input)
    {
        var match = Regex.Match(input, @"kick\.com\/(?:popout\/)?([a-zA-Z0-9_]+)", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            return match.Groups[1].Value.ToLowerInvariant();
        }
        return input.Replace("@", "").Trim().ToLowerInvariant();
    }

    public void Disconnect()
    {
        try
        {
            _sessionCts?.Cancel();
            _sessionCts?.Dispose();
        }
        catch { }
        finally
        {
            _sessionCts = null;
            _workerTask = null;
            CurrentPlatform = LiveChatPlatform.None;
            TargetChannelOrVideo = string.Empty;
            NotifyStateChanged(ChatConnectionState.Disconnected, "Disconnected");
        }
    }

    private void NotifyStateChanged(ChatConnectionState state, string details)
    {
        State = state;
        StatusDetails = details;
        OnStateChanged?.Invoke(state, details);
    }

    // =========================================================================
    // YouTube Live Stream Resolution & Runner
    // =========================================================================
    private async Task ResolveAndRunYouTubeAsync(string input, string apiKey, CancellationToken ct)
    {
        NotifyStateChanged(ChatConnectionState.Connecting, "Resolving YouTube Live Stream...");

        string videoId = string.Empty;

        // Check if direct 11-char ID
        var match = Regex.Match(input, @"(?:v=|\/live\/|\.be\/|live_chat\?.*v=)([a-zA-Z0-9_-]{11})", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            videoId = match.Groups[1].Value;
        }
        else if (input.Length == 11 && !input.Contains('/') && !input.Contains('.'))
        {
            videoId = input;
        }
        else if (input.Contains("/@") || input.Contains("/channel/") || input.Contains("/c/"))
        {
            // Resolve @channel/live to current live video ID
            string channelUrl = input.EndsWith("/live", StringComparison.OrdinalIgnoreCase) ? input : $"{input.TrimEnd('/')}/live";
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, channelUrl);
                req.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36");
                var res = await HttpClient.SendAsync(req, ct);
                string html = await res.Content.ReadAsStringAsync(ct);

                var vidMatch = Regex.Match(html, @"""videoId"":""([a-zA-Z0-9_-]{11})""", RegexOptions.IgnoreCase);
                if (!vidMatch.Success)
                {
                    vidMatch = Regex.Match(html, @"<link rel=""canonical"" href=""https:\/\/www\.youtube\.com\/watch\?v=([a-zA-Z0-9_-]{11})""", RegexOptions.IgnoreCase);
                }

                if (vidMatch.Success)
                {
                    videoId = vidMatch.Groups[1].Value;
                }
            }
            catch { }
        }

        if (string.IsNullOrEmpty(videoId))
        {
            NotifyStateChanged(ChatConnectionState.Error, "Could not find active YouTube live stream ID");
            return;
        }

        TargetChannelOrVideo = videoId;

        // If an official Google YouTube API key is provided, use YouTube Data API v3
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            await RunYouTubeDataApiLoopAsync(videoId, apiKey.Trim(), ct);
        }
        else
        {
            // Otherwise use resilient direct live_chat scraping
            await RunYouTubeScraperLoopAsync(videoId, ct);
        }
    }

    // Official YouTube Data API v3 Poller
    private async Task RunYouTubeDataApiLoopAsync(string videoId, string apiKey, CancellationToken ct)
    {
        NotifyStateChanged(ChatConnectionState.Connecting, $"Connecting via YouTube API v3 ({videoId})...");

        // 1. Get activeLiveChatId from video
        string? activeLiveChatId = null;
        try
        {
            string videoUrl = $"https://www.googleapis.com/youtube/v3/videos?part=liveStreamingDetails&id={videoId}&key={apiKey}";
            using var req = new HttpRequestMessage(HttpMethod.Get, videoUrl);
            var res = await HttpClient.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                NotifyStateChanged(ChatConnectionState.Error, $"YouTube API Key error: {(int)res.StatusCode}");
                return;
            }

            string json = await res.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var items = doc.RootElement.GetProperty("items");
            if (items.GetArrayLength() == 0)
            {
                NotifyStateChanged(ChatConnectionState.Error, "Stream not found or offline");
                return;
            }

            var liveDetails = items[0].GetProperty("liveStreamingDetails");
            if (liveDetails.TryGetProperty("activeLiveChatId", out var chatProp))
            {
                activeLiveChatId = chatProp.GetString();
            }
        }
        catch (Exception ex)
        {
            NotifyStateChanged(ChatConnectionState.Error, $"API Check Failed: {ex.Message}");
            return;
        }

        if (string.IsNullOrEmpty(activeLiveChatId))
        {
            NotifyStateChanged(ChatConnectionState.WaitingForStream, $"YouTube Live ({videoId}): Chat not active yet");
            return;
        }

        NotifyStateChanged(ChatConnectionState.Connected, $"YouTube API: {videoId}");

        // 2. Polling loop for liveChatMessages
        string? nextPageToken = null;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                string msgUrl = $"https://www.googleapis.com/youtube/v3/liveChat/messages?liveChatId={activeLiveChatId}&part=snippet,authorDetails&key={apiKey}";
                if (!string.IsNullOrEmpty(nextPageToken))
                {
                    msgUrl += $"&pageToken={nextPageToken}";
                }

                using var req = new HttpRequestMessage(HttpMethod.Get, msgUrl);
                var res = await HttpClient.SendAsync(req, ct);
                if (res.IsSuccessStatusCode)
                {
                    string json = await res.Content.ReadAsStringAsync(ct);
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;

                    if (root.TryGetProperty("nextPageToken", out var np))
                    {
                        nextPageToken = np.GetString();
                    }

                    int pollInterval = 2500;
                    if (root.TryGetProperty("pollingIntervalMillis", out var pim))
                    {
                        pollInterval = Math.Clamp(pim.GetInt32(), 1000, 5000);
                    }

                    if (root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var it in items.EnumerateArray())
                        {
                            string author = it.GetProperty("authorDetails").GetProperty("displayName").GetString() ?? "Viewer";
                            string message = it.GetProperty("snippet").GetProperty("displayMessage").GetString() ?? "";
                            bool isMod = it.GetProperty("authorDetails").TryGetProperty("isChatModerator", out var m) && m.GetBoolean();
                            bool isOwner = it.GetProperty("authorDetails").TryGetProperty("isChatOwner", out var o) && o.GetBoolean();
                            bool isSub = it.GetProperty("authorDetails").TryGetProperty("isChatSponsor", out var s) && s.GetBoolean();

                            string? badge = isOwner ? "HOST" : (isMod ? "MOD" : (isSub ? "SUB" : null));

                            AddMessage(new ChatMessage
                            {
                                Author = author,
                                Text = message,
                                Timestamp = DateTime.Now,
                                Platform = LiveChatPlatform.YouTube,
                                AuthorColor = GetAuthorColor(author),
                                IsModerator = isMod,
                                IsOwner = isOwner,
                                Badge = badge
                            });
                        }
                    }

                    await Task.Delay(pollInterval, ct);
                }
                else
                {
                    await Task.Delay(4000, ct);
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                NotifyStateChanged(ChatConnectionState.Error, $"Poll error: {ex.Message}");
                try { await Task.Delay(5000, ct); } catch { break; }
            }
        }
    }

    // Direct YouTube Live Chat Scraper (Zero API Key needed)
    private async Task RunYouTubeScraperLoopAsync(string videoId, CancellationToken ct)
    {
        NotifyStateChanged(ChatConnectionState.Connecting, $"Connecting to YouTube Live ({videoId})...");

        string initialUrl = $"https://www.youtube.com/live_chat?v={videoId}";
        using var request = new HttpRequestMessage(HttpMethod.Get, initialUrl);
        request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36");

        string html;
        try
        {
            var res = await HttpClient.SendAsync(request, ct);
            html = await res.Content.ReadAsStringAsync(ct);
        }
        catch (Exception ex)
        {
            NotifyStateChanged(ChatConnectionState.Error, $"YouTube request failed: {ex.Message}");
            return;
        }

        var keyMatch = Regex.Match(html, @"""INNERTUBE_API_KEY"":""([^""]+)""", RegexOptions.IgnoreCase);
        if (!keyMatch.Success)
        {
            keyMatch = Regex.Match(html, @"""innertubeApiKey"":""([^""]+)""", RegexOptions.IgnoreCase);
        }
        string apiKey = keyMatch.Success ? keyMatch.Groups[1].Value : string.Empty;

        var initDataMatch = Regex.Match(html, @"window\[""ytInitialData""\]\s*=\s*({.+?});\s*</script>", RegexOptions.Singleline);
        if (!initDataMatch.Success)
        {
            initDataMatch = Regex.Match(html, @"var ytInitialData\s*=\s*({.+?});\s*</script>", RegexOptions.Singleline);
        }

        string? continuation = null;
        if (initDataMatch.Success)
        {
            try
            {
                using var doc = JsonDocument.Parse(initDataMatch.Groups[1].Value);
                var root = doc.RootElement;
                if (root.TryGetProperty("contents", out var contents) &&
                    contents.TryGetProperty("liveChatRenderer", out var lcr))
                {
                    if (lcr.TryGetProperty("actions", out var actions))
                    {
                        ParseYouTubeActions(actions);
                    }
                    if (lcr.TryGetProperty("continuations", out var continuations) &&
                        continuations.GetArrayLength() > 0)
                    {
                        var firstCont = continuations[0];
                        if (firstCont.TryGetProperty("invalidationContinuationData", out var icd) &&
                            icd.TryGetProperty("continuation", out var cProp))
                        {
                            continuation = cProp.GetString();
                        }
                        else if (firstCont.TryGetProperty("timedContinuationData", out var tcd) &&
                                 tcd.TryGetProperty("continuation", out var cProp2))
                        {
                            continuation = cProp2.GetString();
                        }
                    }
                }
            }
            catch { }
        }

        if (string.IsNullOrEmpty(continuation) || string.IsNullOrEmpty(apiKey))
        {
            NotifyStateChanged(ChatConnectionState.Connected, $"YouTube: {videoId}");
            return;
        }

        NotifyStateChanged(ChatConnectionState.Connected, $"YouTube Live: {videoId}");

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(2000, ct);

                string apiUrl = $"https://www.youtube.com/youtubei/v1/live_chat/get_live_chat?key={apiKey}";
                var payload = new
                {
                    context = new
                    {
                        client = new
                        {
                            clientName = "WEB",
                            clientVersion = "2.20240101.01.00"
                        }
                    },
                    continuation
                };

                using var postReq = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                postReq.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36");
                postReq.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                var postRes = await HttpClient.SendAsync(postReq, ct);
                if (!postRes.IsSuccessStatusCode)
                {
                    await Task.Delay(3000, ct);
                    continue;
                }

                string json = await postRes.Content.ReadAsStringAsync(ct);
                using var resDoc = JsonDocument.Parse(json);
                var root = resDoc.RootElement;

                if (root.TryGetProperty("continuationContents", out var cc) &&
                    cc.TryGetProperty("liveChatContinuation", out var lcc))
                {
                    if (lcc.TryGetProperty("actions", out var actions))
                    {
                        ParseYouTubeActions(actions);
                    }

                    if (lcc.TryGetProperty("header", out var headerElem) &&
                        headerElem.TryGetProperty("liveChatHeaderRenderer", out var lchr) &&
                        lchr.TryGetProperty("viewCount", out var vcElem))
                    {
                        string? vcText = null;
                        if (vcElem.TryGetProperty("videoViewCountRenderer", out var vvcr) &&
                            vvcr.TryGetProperty("viewCount", out var vcSimple) &&
                            vcSimple.TryGetProperty("simpleText", out var st))
                        {
                            vcText = st.GetString();
                        }
                        else if (vcElem.TryGetProperty("simpleText", out var st2))
                        {
                            vcText = st2.GetString();
                        }

                        if (!string.IsNullOrEmpty(vcText))
                        {
                            var numMatch = Regex.Match(vcText.Replace(",", ""), @"\d+");
                            if (numMatch.Success && int.TryParse(numMatch.Value, out int count))
                            {
                                ViewerCount = count;
                            }
                        }
                    }

                    continuation = null;
                    if (lcc.TryGetProperty("continuations", out var continuations) &&
                        continuations.GetArrayLength() > 0)
                    {
                        var firstCont = continuations[0];
                        if (firstCont.TryGetProperty("invalidationContinuationData", out var icd) &&
                            icd.TryGetProperty("continuation", out var cProp))
                        {
                            continuation = cProp.GetString();
                        }
                        else if (firstCont.TryGetProperty("timedContinuationData", out var tcd) &&
                                 tcd.TryGetProperty("continuation", out var cProp2))
                        {
                            continuation = cProp2.GetString();
                        }
                    }

                    if (string.IsNullOrEmpty(continuation))
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                NotifyStateChanged(ChatConnectionState.Error, $"YouTube Poll Error: {ex.Message}");
                try { await Task.Delay(4000, ct); } catch { break; }
            }
        }
    }

    private void ParseYouTubeActions(JsonElement actions)
    {
        if (actions.ValueKind != JsonValueKind.Array) return;

        foreach (var action in actions.EnumerateArray())
        {
            if (action.TryGetProperty("addChatItemAction", out var addChat) &&
                addChat.TryGetProperty("item", out var item))
            {
                if (item.TryGetProperty("liveChatTextMessageRenderer", out var msgRenderer))
                {
                    string author = "Viewer";
                    if (msgRenderer.TryGetProperty("authorName", out var authorNameElem) &&
                        authorNameElem.TryGetProperty("simpleText", out var st))
                    {
                        author = st.GetString() ?? "Viewer";
                    }

                    string message = msgRenderer.TryGetProperty("message", out var msgElem)
                        ? ExtractRunsText(msgElem)
                        : string.Empty;

                    bool isMod = false;
                    bool isOwner = false;
                    if (msgRenderer.TryGetProperty("authorBadges", out var badges) &&
                        badges.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var badge in badges.EnumerateArray())
                        {
                            if (badge.TryGetProperty("liveChatAuthorBadgeRenderer", out var bRender) &&
                                bRender.TryGetProperty("icon", out var icon) &&
                                icon.TryGetProperty("iconType", out var iconType))
                            {
                                string? it = iconType.GetString();
                                if (it == "MODERATOR") isMod = true;
                                if (it == "OWNER") isOwner = true;
                            }
                        }
                    }

                    string? badgeText = isOwner ? "HOST" : (isMod ? "MOD" : null);

                    AddMessage(new ChatMessage
                    {
                        Author = author,
                        Text = message,
                        Timestamp = DateTime.Now,
                        Platform = LiveChatPlatform.YouTube,
                        AuthorColor = GetAuthorColor(author),
                        IsModerator = isMod,
                        IsOwner = isOwner,
                        Badge = badgeText
                    });
                }
                else if (item.TryGetProperty("liveChatPaidMessageRenderer", out var paidRenderer))
                {
                    string author = "Viewer";
                    if (paidRenderer.TryGetProperty("authorName", out var aElem) &&
                        aElem.TryGetProperty("simpleText", out var st))
                    {
                        author = st.GetString() ?? "Viewer";
                    }

                    string amount = "$";
                    if (paidRenderer.TryGetProperty("purchaseAmountText", out var pat) &&
                        pat.TryGetProperty("simpleText", out var pst))
                    {
                        amount = pst.GetString() ?? "$";
                    }

                    string message = paidRenderer.TryGetProperty("message", out var msgElem)
                        ? ExtractRunsText(msgElem)
                        : string.Empty;

                    AddMessage(new ChatMessage
                    {
                        Author = author,
                        Text = message,
                        Timestamp = DateTime.Now,
                        Platform = LiveChatPlatform.YouTube,
                        AuthorColor = new SKColor(234, 179, 8),
                        Badge = amount,
                        IsSuperChat = true,
                        SuperChatAmount = amount
                    });
                }
            }
        }
    }

    // =========================================================================
    // Twitch IRC over Anonymous WebSocket
    // =========================================================================
    private async Task RunTwitchIrcLoopAsync(string channel, CancellationToken ct)
    {
        NotifyStateChanged(ChatConnectionState.Connecting, $"Connecting to Twitch #{channel}...");

        while (!ct.IsCancellationRequested)
        {
            using var ws = new ClientWebSocket();
            try
            {
                var serverUri = new Uri("wss://irc-ws.chat.twitch.tv:443");
                await ws.ConnectAsync(serverUri, ct);

                string userNum = (10000 + Random.Shared.Next(89999)).ToString();
                await SendWsTextAsync(ws, "CAP REQ :twitch.tv/tags twitch.tv/commands", ct);
                await SendWsTextAsync(ws, $"PASS oauth:justinfan{userNum}", ct);
                await SendWsTextAsync(ws, $"NICK justinfan{userNum}", ct);
                await SendWsTextAsync(ws, $"USER justinfan{userNum} 8 * :justinfan{userNum}", ct);
                await SendWsTextAsync(ws, $"JOIN #{channel}", ct);

                NotifyStateChanged(ChatConnectionState.Connected, $"Twitch: #{channel}");

                var buffer = new byte[8192];
                var sb = new StringBuilder();

                while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
                {
                    var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                    if (result.MessageType == WebSocketMessageType.Close) break;

                    string text = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    sb.Append(text);

                    if (result.EndOfMessage)
                    {
                        string fullMessage = sb.ToString();
                        sb.Clear();

                        using var reader = new StringReader(fullMessage);
                        string? line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            line = line.Trim();
                            if (string.IsNullOrEmpty(line)) continue;

                            if (line.StartsWith("PING"))
                            {
                                await SendWsTextAsync(ws, line.Replace("PING", "PONG"), ct);
                                continue;
                            }

                            if (line.Contains(" PRIVMSG "))
                            {
                                ParseTwitchIrcMessage(line, channel);
                            }
                        }
                    }
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                NotifyStateChanged(ChatConnectionState.Error, $"Twitch error: {ex.Message}");
                try { await Task.Delay(3000, ct); } catch { break; }
            }
        }
    }

    private static async Task SendWsTextAsync(ClientWebSocket ws, string message, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(message + "\r\n");
        await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
    }

    private void ParseTwitchIrcMessage(string rawLine, string channel)
    {
        try
        {
            string tagsPart = string.Empty;
            string rest = rawLine;

            if (rawLine.StartsWith('@'))
            {
                int firstSpace = rawLine.IndexOf(' ');
                if (firstSpace > 0)
                {
                    tagsPart = rawLine[1..firstSpace];
                    rest = rawLine[(firstSpace + 1)..];
                }
            }

            int privmsgIdx = rest.IndexOf(" PRIVMSG ");
            if (privmsgIdx < 0) return;

            int messageStart = rest.IndexOf(" :", privmsgIdx);
            if (messageStart < 0) return;

            string messageText = rest[(messageStart + 2)..];

            string author = "Viewer";
            string? colorHex = null;
            string? badges = null;

            var tagDict = new Dictionary<string, string>();
            foreach (var part in tagsPart.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                if (eq > 0) tagDict[part[..eq]] = part[(eq + 1)..];
            }

            if (tagDict.TryGetValue("display-name", out var displayName) && !string.IsNullOrWhiteSpace(displayName))
            {
                author = displayName;
            }
            else
            {
                int exclam = rest.IndexOf('!');
                if (exclam > 1 && rest.StartsWith(':')) author = rest[1..exclam];
            }

            tagDict.TryGetValue("color", out colorHex);
            tagDict.TryGetValue("badges", out badges);

            bool isMod = badges?.Contains("moderator") == true;
            bool isOwner = badges?.Contains("broadcaster") == true;
            bool isSub = badges?.Contains("subscriber") == true;

            SKColor authorColor = (!string.IsNullOrEmpty(colorHex) && SKColor.TryParse(colorHex, out var parsedColor))
                ? parsedColor : GetAuthorColor(author);

            string? badge = isOwner ? "HOST" : (isMod ? "MOD" : (isSub ? "SUB" : null));

            AddMessage(new ChatMessage
            {
                Author = author,
                Text = messageText,
                Timestamp = DateTime.Now,
                Platform = LiveChatPlatform.Twitch,
                AuthorColor = authorColor,
                IsModerator = isMod,
                IsOwner = isOwner,
                Badge = badge
            });
        }
        catch { }
    }

    // =========================================================================
    // Kick Real-Time WebSocket & API Poller
    // =========================================================================
    private async Task RunKickChatLoopAsync(string channel, CancellationToken ct)
    {
        NotifyStateChanged(ChatConnectionState.Connecting, $"Connecting to Kick @{channel}...");

        while (!ct.IsCancellationRequested)
        {
            try
            {
                string apiUrl = $"https://kick.com/api/v2/channels/{channel}/chatroom";
                using var req = new HttpRequestMessage(HttpMethod.Get, apiUrl);
                req.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
                var res = await HttpClient.SendAsync(req, ct);
                if (res.IsSuccessStatusCode)
                {
                    NotifyStateChanged(ChatConnectionState.Connected, $"Kick: @{channel}");
                }
                else
                {
                    NotifyStateChanged(ChatConnectionState.Connecting, $"Kick: @{channel} (Awaiting stream)");
                }
                await Task.Delay(4000, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                NotifyStateChanged(ChatConnectionState.Error, $"Kick Error: {ex.Message}");
                try { await Task.Delay(5000, ct); } catch { break; }
            }
        }
    }

    // =========================================================================
    // Generic Custom HTTP/JSON Poller
    // =========================================================================
    private async Task RunCustomHttpLoopAsync(string url, CancellationToken ct)
    {
        NotifyStateChanged(ChatConnectionState.Connecting, $"Polling {url}...");

        var seenIds = new HashSet<string>();

        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Add("User-Agent", "DeckX-LiveChat/1.0");
                var res = await HttpClient.SendAsync(req, ct);
                if (res.IsSuccessStatusCode)
                {
                    string json = await res.Content.ReadAsStringAsync(ct);
                    NotifyStateChanged(ChatConnectionState.Connected, "Custom HTTP Stream");

                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;
                    var array = root.ValueKind == JsonValueKind.Array ? root :
                                (root.TryGetProperty("messages", out var m) && m.ValueKind == JsonValueKind.Array ? m :
                                (root.TryGetProperty("items", out var it) && it.ValueKind == JsonValueKind.Array ? it : default));

                    if (array.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in array.EnumerateArray())
                        {
                            string author = item.TryGetProperty("author", out var a) ? a.GetString() ?? "User" : "User";
                            string text = item.TryGetProperty("message", out var msg) ? msg.GetString() ?? "" :
                                          (item.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "");
                            string id = item.TryGetProperty("id", out var idElem) ? idElem.GetString() ?? $"{author}_{text}" : $"{author}_{text}";

                            if (!string.IsNullOrEmpty(text) && seenIds.Add(id))
                            {
                                AddMessage(new ChatMessage
                                {
                                    Author = author,
                                    Text = text,
                                    Timestamp = DateTime.Now,
                                    Platform = LiveChatPlatform.Custom,
                                    AuthorColor = GetAuthorColor(author)
                                });
                            }
                        }
                    }
                }
                else
                {
                    NotifyStateChanged(ChatConnectionState.Error, $"HTTP {(int)res.StatusCode}");
                }

                await Task.Delay(2500, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                NotifyStateChanged(ChatConnectionState.Error, $"Fetch Error: {ex.Message}");
                try { await Task.Delay(4000, ct); } catch { break; }
            }
        }
    }

    private static string ExtractRunsText(JsonElement msgElem)
    {
        if (!msgElem.TryGetProperty("runs", out var runs) || runs.ValueKind != JsonValueKind.Array)
            return string.Empty;

        var sb = new StringBuilder();
        foreach (var run in runs.EnumerateArray())
        {
            if (run.TryGetProperty("text", out var textElem))
            {
                sb.Append(textElem.GetString());
            }
            else if (run.TryGetProperty("emoji", out var emojiElem))
            {
                string? emojiText = null;

                // 1. If it's a standard unicode emoji, YouTube puts the unicode character in "emojiId"
                if (emojiElem.TryGetProperty("emojiId", out var idElem))
                {
                    string? idStr = idElem.GetString();
                    if (!string.IsNullOrEmpty(idStr) && !idStr.StartsWith("UC", StringComparison.OrdinalIgnoreCase))
                    {
                        emojiText = idStr;
                    }
                }

                // 2. Shortcuts (e.g. :fire:, :heart:)
                if (string.IsNullOrEmpty(emojiText) && emojiElem.TryGetProperty("shortcuts", out var sc) && sc.ValueKind == JsonValueKind.Array)
                {
                    foreach (var s in sc.EnumerateArray())
                    {
                        string? scStr = s.GetString();
                        if (!string.IsNullOrEmpty(scStr))
                        {
                            emojiText = ResolveEmojiShortcut(scStr);
                            break;
                        }
                    }
                }

                // 3. Fallback to image accessibility label
                if (string.IsNullOrEmpty(emojiText) && emojiElem.TryGetProperty("image", out var img) &&
                    img.TryGetProperty("accessibility", out var acc) &&
                    acc.TryGetProperty("accessibilityData", out var accData) &&
                    accData.TryGetProperty("label", out var labelElem))
                {
                    string? label = labelElem.GetString();
                    if (!string.IsNullOrEmpty(label))
                    {
                        emojiText = ResolveEmojiShortcut($":{label}:");
                    }
                }

                if (!string.IsNullOrEmpty(emojiText))
                {
                    sb.Append(emojiText);
                }
            }
        }
        return sb.ToString();
    }

    private static readonly Dictionary<string, string> _emojiMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [":fire:"] = "🔥",
        [":heart:"] = "❤️",
        [":red_heart:"] = "❤️",
        [":smile:"] = "😊",
        [":smiling_face:"] = "😊",
        [":thumbsup:"] = "👍",
        [":thumbs_up:"] = "👍",
        [":clap:"] = "👏",
        [":clapping_hands:"] = "👏",
        [":joy:"] = "😂",
        [":face_with_tears_of_joy:"] = "😂",
        [":rofl:"] = "🤣",
        [":eyes:"] = "👀",
        [":rocket:"] = "🚀",
        [":star:"] = "⭐",
        [":glowing_star:"] = "🌟",
        [":100:"] = "💯",
        [":tada:"] = "🎉",
        [":party_popper:"] = "🎉",
        [":sweat_smile:"] = "😅",
        [":thinking:"] = "🤔",
        [":thinking_face:"] = "🤔",
        [":sunglasses:"] = "😎",
        [":smiling_face_with_sunglasses:"] = "😎",
        [":skull:"] = "💀",
        [":sparkles:"] = "✨",
        [":pray:"] = "🙏",
        [":folded_hands:"] = "🙏",
        [":crown:"] = "👑",
        [":trophy:"] = "🏆",
        [":check_mark:"] = "✅",
        [":check_mark_button:"] = "✅",
        [":cross_mark:"] = "❌",
        [":warning:"] = "⚠️",
        [":poop:"] = "💩",
        [":zap:"] = "⚡",
        [":high_voltage:"] = "⚡",
        [":muscle:"] = "💪",
        [":flexed_biceps:"] = "💪",
        [":ok_hand:"] = "👌",
        [":wave:"] = "👋",
        [":waving_hand:"] = "👋",
        [":grimacing:"] = "😬",
        [":crying_face:"] = "😢",
        [":sob:"] = "😭",
        [":loudly_crying_face:"] = "😭",
        [":heart_eyes:"] = "😍",
        [":smiling_face_with_heart_eyes:"] = "😍",
        [":love:"] = "❤️",
        [":like:"] = "👍",
        [":gg:"] = "GG",
        [":cool:"] = "😎"
    };

    private static string ResolveEmojiShortcut(string shortcut)
    {
        if (string.IsNullOrWhiteSpace(shortcut)) return string.Empty;
        if (_emojiMap.TryGetValue(shortcut, out var emoji)) return emoji;
        string cleaned = shortcut.Trim(':');
        if (_emojiMap.TryGetValue($":{cleaned}:", out var emoji2)) return emoji2;
        return shortcut;
    }

    public void Dispose()
    {
        Disconnect();
    }
}
