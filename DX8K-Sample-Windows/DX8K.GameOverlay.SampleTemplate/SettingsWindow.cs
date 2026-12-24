using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace DX8K.GameOverlay.SampleTemplate;

/// <summary>
/// Cross-platform Dark-Themed Avalonia Settings Window for the Game Overlay HUD plugin.
/// Works identically on Windows, Linux, and macOS.
/// </summary>
public static class SettingsWindow
{
    private record ThemePreset(string Id, string Name, string Bg, string CardBg, string CardBorder, string Accent, string Secondary);

    private static readonly ThemePreset[] Presets = new[]
    {
        new ThemePreset("cyberpunk_neon", "Cyber Neon", "#0A0B10", "#10131D", "#23293B", "#00F0FF", "#3B82F6"),
        new ThemePreset("stealth_black", "Stealth Dark", "#0A0A0C", "#121216", "#24242C", "#FFFFFF", "#3B82F6"),
        new ThemePreset("arctic_glacier", "Arctic Glacier", "#070E1A", "#0C182E", "#1A2F54", "#38BDF8", "#818CF8"),
        new ThemePreset("ember_flame", "Ember Flame", "#140906", "#22120C", "#3D1F16", "#F97316", "#EF4444"),
        new ThemePreset("neon_pink", "Neon Synth", "#140810", "#240E1D", "#421B35", "#EC4899", "#A855F7"),
        new ThemePreset("acid_green", "Matrix Green", "#061208", "#0D2111", "#183D20", "#10B981", "#84CC16"),
        new ThemePreset("violet_night", "Violet Night", "#0C0817", "#161029", "#2C2052", "#8B5CF6", "#3B82F6")
    };

    public static void Show(string packageDirectory, Action? onSaved = null)
    {
        Dispatcher.UIThread.Post(() => ShowOnUiThread(packageDirectory, onSaved));
    }

    private static void ShowOnUiThread(string packageDirectory, Action? onSaved)
    {
        string settingsPath = Path.Combine(packageDirectory, "settings.json");

        var bgBrush = new SolidColorBrush(Color.Parse("#101118"));
        var headerBg = new SolidColorBrush(Color.Parse("#161822"));
        var inputBg = new SolidColorBrush(Color.Parse("#1C1E2A"));
        var accentBrush = new SolidColorBrush(Color.Parse("#00F0FF"));
        var mutedBrush = new SolidColorBrush(Color.Parse("#94A3B8"));

        var window = new Window
        {
            Title = "DeckX — Game Overlay HUD Settings",
            Width = 560,
            Height = 680,
            MinWidth = 500,
            MinHeight = 500,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = bgBrush,
            Foreground = Brushes.White
        };

        var titleBox = MakeInput(inputBg, "CYBERPUNK TELEMETRY HUD");
        var accentBox = MakeInput(inputBg, "#00F0FF", width: 130);
        var secBox = MakeInput(inputBg, "#3B82F6", width: 130);
        var bgBox = MakeInput(inputBg, "#0A0B10", width: 130);
        var cardBgBox = MakeInput(inputBg, "#10131D", width: 130);
        var cardBorderBox = MakeInput(inputBg, "#23293B", width: 130);

        string currentPresetId = "cyberpunk_neon";

        var presetPanel = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var p in Presets)
        {
            var btn = new Button
            {
                Content = p.Name,
                Background = new SolidColorBrush(Color.Parse("#1C2030")),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.Parse(p.Accent)),
                BorderThickness = new Thickness(1),
                FontSize = 11.5,
                FontWeight = FontWeight.Bold,
                Padding = new Thickness(10, 6),
                Margin = new Thickness(0, 0, 8, 6),
                CornerRadius = new CornerRadius(5)
            };
            btn.Click += (_, _) =>
            {
                currentPresetId = p.Id;
                accentBox.Text = p.Accent;
                secBox.Text = p.Secondary;
                bgBox.Text = p.Bg;
                cardBgBox.Text = p.CardBg;
                cardBorderBox.Text = p.CardBorder;
            };
            presetPanel.Children.Add(btn);
        }

        var cpuNameBox = MakeInput(inputBg, "", watermark: "e.g. AMD Ryzen 9 7950X3D");
        var gpuNameBox = MakeInput(inputBg, "", watermark: "e.g. NVIDIA GeForce RTX 4090");

        var celsiusRadio = new RadioButton { Content = "Celsius (°C)", IsChecked = true, Foreground = Brushes.White, GroupName = "OverlayTempUnit" };
        var fahrenheitRadio = new RadioButton { Content = "Fahrenheit (°F)", Foreground = Brushes.White, GroupName = "OverlayTempUnit" };

        var fpsCheck = new CheckBox { Content = "Display In-Game FPS Counter (Top Bar)", IsChecked = true, Foreground = Brushes.White };
        var cpuCheck = new CheckBox { Content = "Display CPU Telemetry Card (Usage, Clock, Fan, Temp)", IsChecked = true, Foreground = Brushes.White };
        var gpuCheck = new CheckBox { Content = "Display GPU Telemetry Card (Usage, Clock, Fan, Temp)", IsChecked = true, Foreground = Brushes.White };
        var ramCheck = new CheckBox { Content = "Display System Memory (RAM) Card", IsChecked = true, Foreground = Brushes.White };
        var vramCheck = new CheckBox { Content = "Display GPU Video Memory (VRAM) Card", IsChecked = true, Foreground = Brushes.White };

        var statusText = new TextBlock { FontSize = 11.5, Foreground = accentBrush };

        if (File.Exists(settingsPath))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(settingsPath));
                var rootEl = doc.RootElement;

                if (rootEl.TryGetProperty("hudTitle", out var ht) && !string.IsNullOrWhiteSpace(ht.GetString())) titleBox.Text = ht.GetString()!;
                if (rootEl.TryGetProperty("themePreset", out var tp) && !string.IsNullOrWhiteSpace(tp.GetString())) currentPresetId = tp.GetString()!;
                if (rootEl.TryGetProperty("accentColor", out var ac) && !string.IsNullOrWhiteSpace(ac.GetString())) accentBox.Text = ac.GetString()!;
                if (rootEl.TryGetProperty("secondaryColor", out var sc) && !string.IsNullOrWhiteSpace(sc.GetString())) secBox.Text = sc.GetString()!;
                if (rootEl.TryGetProperty("backgroundColor", out var bg) && !string.IsNullOrWhiteSpace(bg.GetString())) bgBox.Text = bg.GetString()!;
                if (rootEl.TryGetProperty("cardBackground", out var cbg) && !string.IsNullOrWhiteSpace(cbg.GetString())) cardBgBox.Text = cbg.GetString()!;
                if (rootEl.TryGetProperty("cardBorder", out var cb) && !string.IsNullOrWhiteSpace(cb.GetString())) cardBorderBox.Text = cb.GetString()!;
                if (rootEl.TryGetProperty("customCpuName", out var ccn)) cpuNameBox.Text = ccn.GetString() ?? string.Empty;
                if (rootEl.TryGetProperty("customGpuName", out var cgn)) gpuNameBox.Text = cgn.GetString() ?? string.Empty;
                if (rootEl.TryGetProperty("tempUnit", out var tu))
                {
                    bool isF = string.Equals(tu.GetString(), "F", StringComparison.OrdinalIgnoreCase);
                    celsiusRadio.IsChecked = !isF;
                    fahrenheitRadio.IsChecked = isF;
                }
                if (rootEl.TryGetProperty("showFps", out var sf)) fpsCheck.IsChecked = sf.GetBoolean();
                if (rootEl.TryGetProperty("showCpu", out var scp)) cpuCheck.IsChecked = scp.GetBoolean();
                if (rootEl.TryGetProperty("showGpu", out var sgp)) gpuCheck.IsChecked = sgp.GetBoolean();
                if (rootEl.TryGetProperty("showRam", out var srm)) ramCheck.IsChecked = srm.GetBoolean();
                if (rootEl.TryGetProperty("showVram", out var svrm)) vramCheck.IsChecked = svrm.GetBoolean();
            }
            catch { }
        }

        var saveButton = new Button
        {
            Content = "Save & Apply",
            Background = accentBrush,
            Foreground = new SolidColorBrush(Color.Parse("#0A0B10")),
            FontWeight = FontWeight.Bold,
            Padding = new Thickness(18, 8),
            CornerRadius = new CornerRadius(6)
        };
        saveButton.Click += (_, _) =>
        {
            try
            {
                var node = new JsonObject
                {
                    ["themePreset"] = currentPresetId,
                    ["hudTitle"] = (titleBox.Text ?? "").Trim(),
                    ["backgroundColor"] = (bgBox.Text ?? "").Trim(),
                    ["cardBackground"] = (cardBgBox.Text ?? "").Trim(),
                    ["cardBorder"] = (cardBorderBox.Text ?? "").Trim(),
                    ["accentColor"] = (accentBox.Text ?? "").Trim(),
                    ["secondaryColor"] = (secBox.Text ?? "").Trim(),
                    ["textPrimary"] = "#FFFFFF",
                    ["textMuted"] = "#8E9BAE",
                    ["customCpuName"] = (cpuNameBox.Text ?? "").Trim(),
                    ["customGpuName"] = (gpuNameBox.Text ?? "").Trim(),
                    ["tempUnit"] = fahrenheitRadio.IsChecked == true ? "F" : "C",
                    ["showFps"] = fpsCheck.IsChecked == true,
                    ["showCpu"] = cpuCheck.IsChecked == true,
                    ["showGpu"] = gpuCheck.IsChecked == true,
                    ["showRam"] = ramCheck.IsChecked == true,
                    ["showVram"] = vramCheck.IsChecked == true
                };

                Directory.CreateDirectory(packageDirectory);
                string jsonOutput = node.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(settingsPath, jsonOutput);

                onSaved?.Invoke();
                window.Close();
            }
            catch (Exception ex)
            {
                statusText.Text = $"Failed to save settings: {ex.Message}";
                statusText.Foreground = new SolidColorBrush(Color.Parse("#EF4444"));
            }
        };

        var cancelButton = new Button
        {
            Content = "Cancel",
            Background = new SolidColorBrush(Color.Parse("#242838")),
            Foreground = Brushes.White,
            Padding = new Thickness(16, 8),
            CornerRadius = new CornerRadius(6)
        };
        cancelButton.Click += (_, _) => window.Close();

        var root = new DockPanel();

        var header = new Border
        {
            Background = headerBg,
            Padding = new Thickness(24, 14),
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = "Game Overlay HUD Settings", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = Brushes.White },
                    new TextBlock { Text = "Customize theme presets, colors, hardware name overrides, and sensor metrics", FontSize = 11.5, Foreground = mutedBrush }
                }
            }
        };
        DockPanel.SetDock(header, Dock.Top);

        var footer = new Border
        {
            Background = headerBg,
            Padding = new Thickness(24, 12),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 10,
                Children = { cancelButton, saveButton }
            }
        };
        DockPanel.SetDock(footer, Dock.Bottom);

        var body = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(24, 16),
                Spacing = 8,
                Children =
                {
                    MakeSection("HUD TITLE & DISPLAY HEADER", accentBrush),
                    MakeLabel("Header Title (Shown on top-left of HUD):"),
                    titleBox,
                    MakeSection("OVERLAY THEME PRESETS", accentBrush),
                    presetPanel,
                    MakeSection("COLOR PALETTE & NEON ACCENTS", accentBrush),
                    MakeLabel("Primary Neon Accent Color (HEX):"),
                    MakeColorRow(accentBox, new[] { "#00F0FF", "#38BDF8", "#10B981", "#EC4899", "#8B5CF6", "#F97316", "#FFFFFF" }),
                    MakeLabel("Secondary Accent Color (HEX):"),
                    MakeColorRow(secBox, new[] { "#3B82F6", "#818CF8", "#84CC16", "#A855F7", "#EF4444", "#14B8A6" }),
                    MakeLabel("Card Border Color (HEX):"),
                    MakeColorRow(cardBorderBox, new[] { "#23293B", "#24242C", "#1A2F54", "#3D1F16", "#421B35", "#183D20" }),
                    MakeSection("HARDWARE SENSORS & SPECIFICATION OVERRIDES", accentBrush),
                    MakeLabel("Custom CPU Model Name (Leave blank for auto-detected):"),
                    cpuNameBox,
                    MakeLabel("Custom GPU Model Name (Leave blank for auto-detected):"),
                    gpuNameBox,
                    MakeLabel("Temperature Unit:"),
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, Children = { celsiusRadio, fahrenheitRadio } },
                    MakeSection("TELEMETRY MODULES VISIBILITY", accentBrush),
                    fpsCheck,
                    cpuCheck,
                    gpuCheck,
                    ramCheck,
                    vramCheck,
                    statusText
                }
            }
        };

        root.Children.Add(header);
        root.Children.Add(footer);
        root.Children.Add(body);

        window.Content = root;
        window.Show();
    }

    private static StackPanel MakeColorRow(TextBox box, string[] swatches)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(box);
        foreach (string hex in swatches)
        {
            var btn = new Button
            {
                Width = 24,
                Height = 24,
                Background = new SolidColorBrush(Color.Parse(hex)),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(0)
            };
            btn.Click += (_, _) => box.Text = hex;
            row.Children.Add(btn);
        }
        return row;
    }

    private static TextBlock MakeSection(string text, IBrush color) =>
        new() { Text = text, FontSize = 11, FontWeight = FontWeight.Bold, Foreground = color, Margin = new Thickness(0, 8, 0, 2) };

    private static TextBlock MakeLabel(string text) =>
        new() { Text = text, FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#CBD5E1")) };

    private static TextBox MakeInput(IBrush bg, string initial, double width = double.NaN, string? watermark = null)
    {
        var tb = new TextBox
        {
            Text = initial,
            Background = bg,
            Foreground = Brushes.White,
            Padding = new Thickness(8, 6),
            Watermark = watermark
        };
        if (!double.IsNaN(width)) tb.Width = width;
        return tb;
    }
}
