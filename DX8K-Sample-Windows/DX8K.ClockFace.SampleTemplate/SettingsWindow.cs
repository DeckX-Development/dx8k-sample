using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace DX8K.ClockFace.SampleTemplate;

/// <summary>
/// Cross-platform Dark-Themed Avalonia Settings Window for the clock face plugin.
/// Works identically on Windows, Linux, and macOS, reading and writing settings.json.
/// </summary>
public static class SettingsWindow
{
    public static void Show(string packageDirectory)
    {
        Dispatcher.UIThread.Post(() => ShowOnUiThread(packageDirectory));
    }

    private static void ShowOnUiThread(string packageDirectory)
    {
        string settingsPath = Path.Combine(packageDirectory, "settings.json");

        var bgBrush = new SolidColorBrush(Color.Parse("#101118"));
        var headerBg = new SolidColorBrush(Color.Parse("#161822"));
        var inputBg = new SolidColorBrush(Color.Parse("#1C1E2A"));
        var accentBrush = new SolidColorBrush(Color.Parse("#10B981"));
        var mutedBrush = new SolidColorBrush(Color.Parse("#94A3B8"));

        var window = new Window
        {
            Title = "DeckX — Standby Face Settings",
            Width = 520,
            Height = 640,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = bgBrush,
            Foreground = Brushes.White
        };

        var cityBox = MakeInput(inputBg, "Colombo");
        var apiKeyBox = MakeInput(inputBg, "");

        var celsiusRadio = new RadioButton { Content = "Celsius (°C)", IsChecked = true, Foreground = Brushes.White, GroupName = "TempUnit" };
        var fahrenheitRadio = new RadioButton { Content = "Fahrenheit (°F)", Foreground = Brushes.White, GroupName = "TempUnit" };

        var refreshNum = new NumericUpDown
        {
            Minimum = 5,
            Maximum = 180,
            Value = 15,
            Width = 130,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = inputBg,
            Foreground = Brushes.White
        };

        var format24Radio = new RadioButton { Content = "24-Hour (14:30)", IsChecked = true, Foreground = Brushes.White, GroupName = "ClockFmt" };
        var format12Radio = new RadioButton { Content = "12-Hour (02:30 PM)", Foreground = Brushes.White, GroupName = "ClockFmt" };

        var showSecondsCheck = new CheckBox
        {
            Content = "Show Live Seconds Counter (:59)",
            IsChecked = true,
            Foreground = Brushes.White
        };

        var accentCombo = new ComboBox
        {
            Width = 260,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = inputBg,
            Foreground = Brushes.White,
            ItemsSource = new[]
            {
                "Cyan Neon (#00FFCC)",
                "Emerald Green (#10B981)",
                "Cyber Gold (#F59E0B)",
                "Neon Violet (#A855F7)",
                "Ice Blue (#38BDF8)",
                "Monochrome White (#FFFFFF)"
            },
            SelectedIndex = 0
        };

        var statusLabel = new TextBlock
        {
            Foreground = accentBrush,
            FontWeight = FontWeight.SemiBold,
            FontSize = 12
        };

        if (File.Exists(settingsPath))
        {
            try
            {
                var node = JsonNode.Parse(File.ReadAllText(settingsPath));
                if (node != null)
                {
                    cityBox.Text = node["city"]?.ToString() ?? "Colombo";
                    apiKeyBox.Text = node["apiKey"]?.ToString() ?? string.Empty;
                    if (node["temperatureUnit"]?.ToString() == "F") fahrenheitRadio.IsChecked = true;
                    if (node["clockFormat"]?.ToString() == "12h") format12Radio.IsChecked = true;
                    showSecondsCheck.IsChecked = node["showSeconds"]?.GetValue<bool>() ?? true;
                    if (node["refreshIntervalMinutes"] != null && int.TryParse(node["refreshIntervalMinutes"]!.ToString(), out int mins))
                    {
                        refreshNum.Value = Math.Clamp(mins, 5, 180);
                    }
                    string accent = node["accentColor"]?.ToString() ?? "#00FFCC";
                    if (accentCombo.ItemsSource is string[] items)
                    {
                        for (int i = 0; i < items.Length; i++)
                        {
                            if (items[i].Contains(accent, StringComparison.OrdinalIgnoreCase))
                            {
                                accentCombo.SelectedIndex = i;
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        var saveButton = new Button
        {
            Content = "Save & Apply",
            Background = accentBrush,
            Foreground = Brushes.Black,
            FontWeight = FontWeight.Bold,
            Padding = new Thickness(18, 8),
            CornerRadius = new CornerRadius(6)
        };
        saveButton.Click += async (_, _) =>
        {
            try
            {
                string accent = accentCombo.SelectedItem?.ToString() switch
                {
                    string txt when txt.Contains("#10B981") => "#10B981",
                    string txt when txt.Contains("#F59E0B") => "#F59E0B",
                    string txt when txt.Contains("#A855F7") => "#A855F7",
                    string txt when txt.Contains("#38BDF8") => "#38BDF8",
                    string txt when txt.Contains("#FFFFFF") => "#FFFFFF",
                    _ => "#00FFCC"
                };

                var obj = new JsonObject
                {
                    ["city"] = (cityBox.Text ?? "").Trim(),
                    ["apiKey"] = (apiKeyBox.Text ?? "").Trim(),
                    ["temperatureUnit"] = fahrenheitRadio.IsChecked == true ? "F" : "C",
                    ["clockFormat"] = format12Radio.IsChecked == true ? "12h" : "24h",
                    ["showSeconds"] = showSecondsCheck.IsChecked == true,
                    ["accentColor"] = accent,
                    ["refreshIntervalMinutes"] = (int)(refreshNum.Value ?? 15)
                };

                Directory.CreateDirectory(packageDirectory);
                File.WriteAllText(settingsPath, JsonSerializer.Serialize(obj, new JsonSerializerOptions { WriteIndented = true }));
                statusLabel.Text = "Settings saved! Updating standby face...";
                statusLabel.Foreground = accentBrush;

                await System.Threading.Tasks.Task.Delay(450);
                window.Close();
            }
            catch (Exception ex)
            {
                statusLabel.Text = $"Error saving: {ex.Message}";
                statusLabel.Foreground = new SolidColorBrush(Color.Parse("#EF4444"));
            }
        };

        var closeButton = new Button
        {
            Content = "Close",
            Background = new SolidColorBrush(Color.Parse("#2A2D3C")),
            Foreground = Brushes.White,
            Padding = new Thickness(16, 8),
            CornerRadius = new CornerRadius(6)
        };
        closeButton.Click += (_, _) => window.Close();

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
                    new TextBlock { Text = "Standby Face Settings", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = Brushes.White },
                    new TextBlock { Text = "Configure live weather parameters, typography, and accent colors", FontSize = 11.5, Foreground = mutedBrush }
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
                Children = { closeButton, saveButton }
            }
        };
        DockPanel.SetDock(footer, Dock.Bottom);

        var body = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(24, 16),
                Spacing = 10,
                Children =
                {
                    MakeSection("WEATHER PROVIDER & LOCATION", accentBrush),
                    MakeLabel("City Name or Query (e.g. Colombo, London):"),
                    cityBox,
                    MakeLabel("OpenWeatherMap API Key (Optional):"),
                    apiKeyBox,
                    MakeLabel("Temperature Unit:"),
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, Children = { celsiusRadio, fahrenheitRadio } },
                    MakeLabel("Update Interval (Minutes):"),
                    refreshNum,
                    MakeSection("CLOCK TYPOGRAPHY & ACCENTS", accentBrush),
                    MakeLabel("Time Format:"),
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, Children = { format24Radio, format12Radio } },
                    showSecondsCheck,
                    MakeLabel("Accent Color Theme:"),
                    accentCombo,
                    statusLabel
                }
            }
        };

        root.Children.Add(header);
        root.Children.Add(footer);
        root.Children.Add(body);

        window.Content = root;
        window.Show();
    }

    private static TextBlock MakeSection(string text, IBrush color) =>
        new() { Text = text, FontSize = 11.5, FontWeight = FontWeight.Bold, Foreground = color, Margin = new Thickness(0, 6, 0, 2) };

    private static TextBlock MakeLabel(string text) =>
        new() { Text = text, FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#CBD5E1")) };

    private static TextBox MakeInput(IBrush bg, string initial) =>
        new() { Text = initial, Background = bg, Foreground = Brushes.White, Padding = new Thickness(8, 6) };
}
