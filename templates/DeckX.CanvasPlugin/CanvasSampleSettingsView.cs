using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DX8K.Plugin.CanvasSampleTemplate;

/// <summary>
/// Live Stream Chat custom settings view for DeckX Control Studio right sidebar.
/// Created in pure C# (Avalonia UI) with platform selection, URL/Channel configuration,
/// optional API key, and real-time connection controls.
/// </summary>
public class CanvasSampleSettingsView : StackPanel
{
    private readonly CanvasSamplePlugin _plugin;
    private string _selectedPlatform;

    public CanvasSampleSettingsView(CanvasSamplePlugin plugin)
    {
        _plugin = plugin;
        _selectedPlatform = string.IsNullOrEmpty(_plugin.Settings.SelectedPlatform) ? "YouTube" : _plugin.Settings.SelectedPlatform;

        Spacing = 12;
        Margin = new Thickness(0, 4, 0, 10);

        BuildView();
    }

    private void BuildView()
    {
        try
        {
        // =====================================================================
        // 1. Live Chat Status Card
        // =====================================================================
        var statusCard = new Border
        {
            Background = ColorBrush("#161A24"),
            BorderBrush = ColorBrush("#272E3F"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10)
        };

        var statusStack = new StackPanel { Spacing = 6 };
        var statusHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };

        var titleText = new TextBlock
        {
            Text = "Live Stream Chat HUD",
            FontSize = 12,
            FontWeight = FontWeight.Bold,
            Foreground = ColorBrush("#F1F5F9"),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(titleText, 0);

        var (stateText, stateHex) = GetStateBadgeInfo(_plugin.ChatService.State);

        var statusBadge = new Border
        {
            Background = ColorBrush(stateHex + "22"),
            BorderBrush = ColorBrush(stateHex + "66"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2),
            VerticalAlignment = VerticalAlignment.Center
        };
        var statusBadgeText = new TextBlock
        {
            Text = stateText,
            FontSize = 9.5,
            FontWeight = FontWeight.Bold,
            Foreground = ColorBrush(stateHex)
        };
        statusBadge.Child = statusBadgeText;
        Grid.SetColumn(statusBadge, 1);

        statusHeader.Children.Add(titleText);
        statusHeader.Children.Add(statusBadge);

        var detailsText = new TextBlock
        {
            Text = _plugin.ChatService.StatusDetails,
            FontSize = 11,
            Foreground = ColorBrush("#94A3B8"),
            TextWrapping = TextWrapping.Wrap
        };

        statusStack.Children.Add(statusHeader);
        statusStack.Children.Add(detailsText);
        statusCard.Child = statusStack;
        Children.Add(statusCard);

        _plugin.ChatService.OnStateChanged += (st, det) =>
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                var (sText, sHex) = GetStateBadgeInfo(st);
                statusBadgeText.Text = sText;
                statusBadgeText.Foreground = ColorBrush(sHex);
                statusBadge.Background = ColorBrush(sHex + "22");
                statusBadge.BorderBrush = ColorBrush(sHex + "66");
                detailsText.Text = det;
            });
        };

        // =====================================================================
        // 2. Platform Selection & Stream URL Configuration
        // =====================================================================
        var configCard = new Border
        {
            Background = ColorBrush("#11141C"),
            BorderBrush = ColorBrush("#222838"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10)
        };
        var configStack = new StackPanel { Spacing = 8 };

        configStack.Children.Add(new TextBlock
        {
            Text = "Select Streaming Platform",
            FontSize = 11.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = ColorBrush("#E2E8F0")
        });

        // Platform Tab Buttons: [YouTube] [Twitch] [Kick] [Custom]
        var platformGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*,*"),
            Margin = new Thickness(0, 0, 0, 4)
        };

        var platforms = new[]
        {
            ("YouTube", "#EF4444"),
            ("Twitch", "#A855F7"),
            ("Kick", "#10B981"),
            ("Custom", "#06B6D4")
        };

        var platformButtons = new Button[platforms.Length];

        var urlLabel = new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeight.Medium,
            Foreground = ColorBrush("#94A3B8")
        };

        var urlInput = new TextBox
        {
            Text = _plugin.Settings.ChatUrl,
            FontSize = 11,
            Height = 32,
            VerticalContentAlignment = VerticalAlignment.Center
        };

        var apiKeySection = new StackPanel { Spacing = 3 };
        var apiKeyInput = new TextBox
        {
            Text = _plugin.Settings.YouTubeApiKey,
            Watermark = "AIzaSy... (Leave empty for direct connection)",
            FontSize = 10.5,
            Height = 30,
            VerticalContentAlignment = VerticalAlignment.Center
        };

        apiKeySection.Children.Add(new TextBlock
        {
            Text = "Google YouTube API Key (Optional)",
            FontSize = 10.5,
            FontWeight = FontWeight.Medium,
            Foreground = ColorBrush("#94A3B8")
        });
        apiKeySection.Children.Add(apiKeyInput);

        void UpdatePlatformUi(string plat)
        {
            _selectedPlatform = plat;
            _plugin.Settings.SelectedPlatform = plat;

            for (int i = 0; i < platforms.Length; i++)
            {
                bool isSelected = platforms[i].Item1.Equals(plat, StringComparison.OrdinalIgnoreCase);
                var btn = platformButtons[i];
                string hex = platforms[i].Item2;
                btn.Background = isSelected ? ColorBrush(hex + "33") : ColorBrush("#1A202C");
                btn.BorderBrush = isSelected ? ColorBrush(hex) : ColorBrush("#2D3748");
                btn.BorderThickness = new Thickness(isSelected ? 2 : 1);
                btn.Foreground = isSelected ? ColorBrush("#FFFFFF") : ColorBrush("#94A3B8");
            }

            if (plat == "YouTube")
            {
                urlLabel.Text = "YouTube Live Video URL / Channel / ID:";
                urlInput.Watermark = "https://youtube.com/watch?v=... or @channel/live";
                apiKeySection.IsVisible = true;
            }
            else if (plat == "Twitch")
            {
                urlLabel.Text = "Twitch Channel Name or Popout URL:";
                urlInput.Watermark = "https://twitch.tv/username or username";
                apiKeySection.IsVisible = false;
            }
            else if (plat == "Kick")
            {
                urlLabel.Text = "Kick Channel Name or URL:";
                urlInput.Watermark = "https://kick.com/username or username";
                apiKeySection.IsVisible = false;
            }
            else
            {
                urlLabel.Text = "Custom HTTP / JSON Live Chat URL:";
                urlInput.Watermark = "http://localhost:8080/chat.json";
                apiKeySection.IsVisible = false;
            }
        }

        for (int i = 0; i < platforms.Length; i++)
        {
            string pName = platforms[i].Item1;
            var btn = new Button
            {
                Content = pName,
                FontSize = 10.5,
                FontWeight = FontWeight.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(4, 6),
                Margin = new Thickness(i == 0 ? 0 : 2, 0, i == 3 ? 0 : 2, 0)
            };

            int localIdx = i;
            btn.Click += (s, e) => UpdatePlatformUi(platforms[localIdx].Item1);
            platformButtons[i] = btn;
            Grid.SetColumn(btn, i);
            platformGrid.Children.Add(btn);
        }

        configStack.Children.Add(platformGrid);
        configStack.Children.Add(urlLabel);
        configStack.Children.Add(urlInput);
        configStack.Children.Add(apiKeySection);

        // Connect & Disconnect Buttons Row
        var connectRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            Margin = new Thickness(0, 4, 0, 0)
        };

        var connectBtn = new Button
        {
            Content = "▶ Connect Live Chat",
            Background = ColorBrush("#2563EB"),
            Foreground = ColorBrush("#FFFFFF"),
            FontWeight = FontWeight.Bold,
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 8),
            Margin = new Thickness(0, 0, 4, 0)
        };
        connectBtn.Click += (s, e) =>
        {
            string url = urlInput.Text ?? string.Empty;
            string key = apiKeyInput.Text ?? string.Empty;
            _plugin.ConnectChat(url, _selectedPlatform, key);
        };
        Grid.SetColumn(connectBtn, 0);

        var disconnectBtn = new Button
        {
            Content = "⏹ Disconnect",
            Background = ColorBrush("#334155"),
            Foreground = ColorBrush("#E2E8F0"),
            FontWeight = FontWeight.SemiBold,
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 8),
            Margin = new Thickness(4, 0, 0, 0)
        };
        disconnectBtn.Click += (s, e) =>
        {
            _plugin.DisconnectChat();
        };
        Grid.SetColumn(disconnectBtn, 1);

        connectRow.Children.Add(connectBtn);
        connectRow.Children.Add(disconnectBtn);
        configStack.Children.Add(connectRow);

        configCard.Child = configStack;
        Children.Add(configCard);

        // Initialize active platform state
        UpdatePlatformUi(_selectedPlatform);

        // =====================================================================
        // 3. Auto-Reconnect & Stream Options
        // =====================================================================
        var autoReconnectCard = CreateToggleRow("Auto-Reconnect on Startup", "Automatically connects to this stream when DeckX starts", _plugin.Settings.AutoReconnect, isChecked =>
        {
            _plugin.Settings.AutoReconnect = isChecked;
            _plugin.SaveSettings();
        });
        Children.Add(autoReconnectCard);

        var autoScrollCard = CreateToggleRow("Auto-Scroll to Latest", "Keep latest message visible at bottom of screen", _plugin.Settings.AutoScroll, isChecked =>
        {
            _plugin.Settings.AutoScroll = isChecked;
            _plugin.SaveSettings();
            _plugin.TriggerRedraw();
        });
        Children.Add(autoScrollCard);

        var timestampCard = CreateToggleRow("Show Timestamps", "Display HH:mm time tag on each chat card", _plugin.Settings.ShowTimestamps, isChecked =>
        {
            _plugin.Settings.ShowTimestamps = isChecked;
            _plugin.SaveSettings();
            _plugin.TriggerRedraw();
        });
        Children.Add(timestampCard);

        // =====================================================================
        // 4. Display Customization (Font Size & Theme)
        // =====================================================================
        var displaySection = new StackPanel { Spacing = 6 };
        displaySection.Children.Add(new TextBlock
        {
            Text = "Font Size & Appearance",
            FontSize = 11.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = ColorBrush("#E2E8F0"),
            Margin = new Thickness(0, 4, 0, 0)
        });

        // Font Size Slider
        var fontHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var fontLabel = new TextBlock
        {
            Text = "Chat Text Font Size",
            FontSize = 11,
            Foreground = ColorBrush("#94A3B8"),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(fontLabel, 0);

        var fontValText = new TextBlock
        {
            Text = $"{_plugin.Settings.FontSize:0} pt",
            FontSize = 11,
            FontWeight = FontWeight.Bold,
            Foreground = ColorBrush("#38BDF8"),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(fontValText, 1);

        fontHeader.Children.Add(fontLabel);
        fontHeader.Children.Add(fontValText);

        var fontSlider = new Slider
        {
            Minimum = 10,
            Maximum = 18,
            Value = _plugin.Settings.FontSize,
            Height = 30
        };
        fontSlider.PropertyChanged += (s, e) =>
        {
            if (e.Property == Slider.ValueProperty)
            {
                float val = (float)Math.Round(fontSlider.Value);
                _plugin.Settings.FontSize = val;
                fontValText.Text = $"{val:0} pt";
                _plugin.SaveSettings();
                _plugin.TriggerRedraw();
            }
        };

        displaySection.Children.Add(fontHeader);
        displaySection.Children.Add(fontSlider);
        Children.Add(displaySection);

        // Accent Theme Selector
        var themeSection = new StackPanel { Spacing = 6 };
        themeSection.Children.Add(new TextBlock
        {
            Text = "HUD Accent Color Palette",
            FontSize = 11.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = ColorBrush("#E2E8F0")
        });

        var colors = new[]
        {
            ("#3B82F6", "Electric Blue", 0),
            ("#10B981", "Emerald Green", 1),
            ("#A855F7", "Vivid Purple", 2),
            ("#F59E0B", "Warm Amber", 3),
            ("#EF4444", "Crimson Red", 4),
            ("#06B6D4", "Neon Cyan", 5)
        };

        var colorRow = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (hex, name, idx) in colors)
        {
            var btn = new Button
            {
                Width = 28,
                Height = 28,
                Margin = new Thickness(3, 2),
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(14),
                Background = ColorBrush(hex),
                BorderBrush = idx == _plugin.Settings.ThemeIndex ? ColorBrush("#FFFFFF") : ColorBrush("#44FFFFFF"),
                BorderThickness = new Thickness(idx == _plugin.Settings.ThemeIndex ? 2 : 1)
            };
            ToolTip.SetTip(btn, name);

            int themeId = idx;
            btn.Click += (s, e) =>
            {
                _plugin.Settings.ThemeIndex = themeId;
                _plugin.SaveSettings();
                _plugin.TriggerRedraw();

                for (int i = 0; i < colorRow.Children.Count; i++)
                {
                    if (colorRow.Children[i] is Button b)
                    {
                        b.BorderBrush = i == themeId ? ColorBrush("#FFFFFF") : ColorBrush("#44FFFFFF");
                        b.BorderThickness = new Thickness(i == themeId ? 2 : 1);
                    }
                }
            };
            colorRow.Children.Add(btn);
        }
        themeSection.Children.Add(colorRow);
        Children.Add(themeSection);

        // =====================================================================
        // 5. Testing & Quick Tools
        // =====================================================================
        var toolsGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            Margin = new Thickness(0, 6, 0, 0)
        };

        var testBtn = new Button
        {
            Content = "💬 Send Test Message",
            Background = ColorBrush("#1E293B"),
            BorderBrush = ColorBrush("#334155"),
            BorderThickness = new Thickness(1),
            Foreground = ColorBrush("#E2E8F0"),
            FontWeight = FontWeight.SemiBold,
            FontSize = 10.5,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(4, 7),
            Margin = new Thickness(0, 0, 2, 0)
        };
        testBtn.Click += (s, e) =>
        {
            _plugin.ChatService.AddMessage(new ChatMessage
            {
                Author = "StreamViewer",
                Text = $"Real chat test at {DateTime.Now:HH:mm:ss} 🔥",
                Timestamp = DateTime.Now,
                Platform = LiveChatPlatform.Custom,
                AuthorColor = ColorToSkia("#38BDF8")
            });
            _plugin.TriggerRedraw();
        };
        Grid.SetColumn(testBtn, 0);

        var clearBtn = new Button
        {
            Content = "🗑 Clear Chat",
            Background = ColorBrush("#1E293B"),
            BorderBrush = ColorBrush("#334155"),
            BorderThickness = new Thickness(1),
            Foreground = ColorBrush("#EF4444"),
            FontWeight = FontWeight.SemiBold,
            FontSize = 10.5,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(4, 7),
            Margin = new Thickness(2, 0, 0, 0)
        };
        clearBtn.Click += (s, e) =>
        {
            _plugin.ChatService.ClearMessages();
            _plugin.TriggerRedraw();
        };
        Grid.SetColumn(clearBtn, 1);

        toolsGrid.Children.Add(testBtn);
        toolsGrid.Children.Add(clearBtn);
        Children.Add(toolsGrid);
        }
        catch (Exception ex)
        {
            Children.Clear();
            Children.Add(new TextBlock
            {
                Text = $"⚠️ Error building settings view: {ex.Message}",
                Foreground = Brushes.Red,
                FontWeight = FontWeight.Bold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8)
            });
        }
    }

    private static (string text, string hex) GetStateBadgeInfo(ChatConnectionState state) => state switch
    {
        ChatConnectionState.Connected => ("CONNECTED", "#10B981"),
        ChatConnectionState.Connecting => ("CONNECTING", "#F59E0B"),
        ChatConnectionState.WaitingForStream => ("WAITING STREAM", "#F59E0B"),
        ChatConnectionState.Error => ("ERROR", "#EF4444"),
        _ => ("IDLE / OFFLINE", "#64748B")
    };

    private static Border CreateToggleRow(string title, string subtitle, bool initialValue, Action<bool> onChanged)
    {
        var card = new Border
        {
            Background = ColorBrush("#131620"),
            BorderBrush = ColorBrush("#232838"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6)
        };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };

        var textStack = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = ColorBrush("#E2E8F0")
        });
        textStack.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 9.5,
            Foreground = ColorBrush("#64748B")
        });
        Grid.SetColumn(textStack, 0);

        var toggle = new ToggleSwitch
        {
            IsChecked = initialValue,
            VerticalAlignment = VerticalAlignment.Center,
            OnContent = null,
            OffContent = null
        };
        toggle.PropertyChanged += (s, e) =>
        {
            if (e.Property == ToggleSwitch.IsCheckedProperty)
            {
                onChanged(toggle.IsChecked == true);
            }
        };
        Grid.SetColumn(toggle, 1);

        grid.Children.Add(textStack);
        grid.Children.Add(toggle);
        card.Child = grid;
        return card;
    }

    private static ISolidColorBrush ColorBrush(string hex)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(hex)) return Brushes.Transparent;
            if (Color.TryParse(hex, out var c)) return new SolidColorBrush(c);
            return Brushes.Transparent;
        }
        catch
        {
            return Brushes.Transparent;
        }
    }

    private static SkiaSharp.SKColor ColorToSkia(string hex) =>
        SkiaSharp.SKColor.Parse(hex);
}
