using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DeckX.Core.Plugins;

namespace DX8K.Plugin.SampleTemplate;

/// <summary>
/// Reference-grade custom settings view created entirely in pure C# (Zero XAML needed).
/// Hosted directly inside the DeckX Control Studio right sidebar panel when this plugin page is selected.
/// </summary>
public class SamplePluginSettingsView : StackPanel
{
    private readonly IDeckXPluginContext? _pluginContext;

    public SamplePluginSettingsView(IDeckXPluginContext? pluginContext)
    {
        _pluginContext = pluginContext;

        Spacing = 12;
        Margin = new Thickness(0, 4, 0, 10);

        BuildView();
    }

    private void BuildView()
    {
        // 1. Info / Status Card
        var infoCard = new Border
        {
            Background = ColorBrush("#161A24"),
            BorderBrush = ColorBrush("#272E3F"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10)
        };

        var infoStack = new StackPanel { Spacing = 4 };
        var infoHeader = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto")
        };

        var titleText = new TextBlock
        {
            Text = "Live Hardware Sync",
            FontSize = 12,
            FontWeight = FontWeight.Bold,
            Foreground = ColorBrush("#F1F5F9"),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(titleText, 0);

        var statusBadge = new Border
        {
            Background = ColorBrush("#1A10B981"),
            BorderBrush = ColorBrush("#4010B981"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2),
            VerticalAlignment = VerticalAlignment.Center
        };
        statusBadge.Child = new TextBlock
        {
            Text = "ACTIVE",
            FontSize = 9.5,
            FontWeight = FontWeight.Bold,
            Foreground = ColorBrush("#10B981")
        };
        Grid.SetColumn(statusBadge, 1);

        infoHeader.Children.Add(titleText);
        infoHeader.Children.Add(statusBadge);

        var descText = new TextBlock
        {
            Text = "Designed via pure C# Avalonia controls. All settings bind live to the hardware deck.",
            FontSize = 11,
            Foreground = ColorBrush("#94A3B8"),
            TextWrapping = TextWrapping.Wrap
        };

        infoStack.Children.Add(infoHeader);
        infoStack.Children.Add(descText);
        infoCard.Child = infoStack;
        Children.Add(infoCard);

        // 2. Setting: Refresh Interval Slider
        var sliderSection = new StackPanel { Spacing = 6 };
        var sliderHeader = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto")
        };

        var sliderLabel = new TextBlock
        {
            Text = "Telemetry Refresh Rate",
            FontSize = 11.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = ColorBrush("#E2E8F0"),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(sliderLabel, 0);

        var sliderValueText = new TextBlock
        {
            Text = "1 sec",
            FontSize = 11.5,
            FontWeight = FontWeight.Bold,
            Foreground = ColorBrush("#38BDF8"),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(sliderValueText, 1);

        sliderHeader.Children.Add(sliderLabel);
        sliderHeader.Children.Add(sliderValueText);

        var intervalSlider = new Slider
        {
            Minimum = 1,
            Maximum = 10,
            Value = 1,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            Height = 32
        };
        intervalSlider.PropertyChanged += (s, e) =>
        {
            if (e.Property == Slider.ValueProperty)
            {
                sliderValueText.Text = $"{(int)intervalSlider.Value} sec";
            }
        };

        sliderSection.Children.Add(sliderHeader);
        sliderSection.Children.Add(intervalSlider);
        Children.Add(sliderSection);

        // 3. Setting: Toggle Switch for Audio Feedback
        var audioCard = new Border
        {
            Background = ColorBrush("#131620"),
            BorderBrush = ColorBrush("#232838"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8)
        };
        var audioGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto")
        };

        var audioTextStack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        audioTextStack.Children.Add(new TextBlock
        {
            Text = "Sound Effects",
            FontSize = 11.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = ColorBrush("#E2E8F0")
        });
        audioTextStack.Children.Add(new TextBlock
        {
            Text = "Play click sounds on button tap",
            FontSize = 10.5,
            Foreground = ColorBrush("#64748B")
        });
        Grid.SetColumn(audioTextStack, 0);

        var soundToggle = new ToggleSwitch
        {
            IsChecked = true,
            VerticalAlignment = VerticalAlignment.Center,
            OnContent = null,
            OffContent = null
        };
        Grid.SetColumn(soundToggle, 1);

        audioGrid.Children.Add(audioTextStack);
        audioGrid.Children.Add(soundToggle);
        audioCard.Child = audioGrid;
        Children.Add(audioCard);

        // 4. Setting: Reset All Buttons Action
        var resetBtn = new Button
        {
            Content = "Reset Button States",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Background = ColorBrush("#1E293B"),
            BorderBrush = ColorBrush("#334155"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8),
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            Foreground = ColorBrush("#EF4444"),
            FontWeight = FontWeight.SemiBold,
            FontSize = 11.5
        };
        resetBtn.Click += (s, e) =>
        {
            resetBtn.Content = "✓ States Reset!";
            resetBtn.Foreground = ColorBrush("#10B981");
        };
        Children.Add(resetBtn);
    }

    private static ISolidColorBrush ColorBrush(string hex) =>
        new SolidColorBrush(Color.Parse(hex));
}
