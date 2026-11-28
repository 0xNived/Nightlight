using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Nightlight;

public sealed partial class MainPage
{
    private FrameworkElement CreateTargetCard(
        string title,
        string detail,
        string automationId,
        Func<bool, double, bool> toggleAction,
        Action<double> levelAction,
        double initialLevel)
    {
        return CreateTargetCard(title, detail, automationId, toggleAction, levelAction, out _, initialLevel: initialLevel);
    }

    private FrameworkElement CreateTargetCard(
        string title,
        string detail,
        string automationId,
        Func<bool, double, bool> toggleAction,
        Action<double> levelAction,
        out ToggleSwitch toggle,
        bool initiallyEnabled = false,
        double initialLevel = 35,
        ImageSource? icon = null,
        bool showFallbackIcon = false)
    {
        var levelText = new TextBlock
        {
            Text = $"{Math.Round(initialLevel)}%",
            HorizontalAlignment = HorizontalAlignment.Right,
            Foreground = ResourceBrush("TextFillColorSecondaryBrush")
        };

        var slider = new Slider
        {
            Minimum = 10,
            Maximum = 85,
            Value = initialLevel,
            StepFrequency = 1,
            SmallChange = 1,
            LargeChange = 10,
            IsThumbToolTipEnabled = true,
            IsEnabled = initiallyEnabled
        };
        AutomationProperties.SetName(slider, $"{title} dim level");
        AutomationProperties.SetAutomationId(slider, $"{automationId}-Level");

        toggle = new ToggleSwitch
        {
            OffContent = "Off",
            OnContent = "On",
            IsOn = initiallyEnabled,
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(toggle, $"Dim {title}");
        AutomationProperties.SetAutomationId(toggle, $"{automationId}-Toggle");

        ToggleSwitch targetToggle = toggle;
        targetToggle.Toggled += (_, _) => UpdateTargetState(title, targetToggle, slider, toggleAction);
        slider.ValueChanged += (_, args) =>
        {
            levelText.Text = $"{Math.Round(args.NewValue)}%";
            if (targetToggle.IsOn)
            {
                levelAction(args.NewValue);
            }
        };

        bool hasIcon = icon is not null || showFallbackIcon;
        var heading = CreateHeading(hasIcon);
        var labels = CreateTargetLabels(title, detail);

        if (hasIcon)
        {
            heading.Children.Add(CreateTargetIcon(icon));
            Grid.SetColumn(labels, 1);
            Grid.SetColumn(targetToggle, 2);
        }
        else
        {
            Grid.SetColumn(targetToggle, 1);
        }

        heading.Children.Add(labels);
        heading.Children.Add(targetToggle);

        var levelHeader = new Grid();
        levelHeader.Children.Add(new TextBlock { Text = "Dim level" });
        levelHeader.Children.Add(levelText);

        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(heading);
        content.Children.Add(levelHeader);
        content.Children.Add(slider);

        return new Border
        {
            Padding = new Thickness(12),
            Background = ResourceBrush("CardBackgroundFillColorDefaultBrush"),
            BorderBrush = ResourceBrush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Child = content
        };
    }

    private void UpdateTargetState(
        string title,
        ToggleSwitch toggle,
        Slider slider,
        Func<bool, double, bool> toggleAction)
    {
        try
        {
            bool applied = toggleAction(toggle.IsOn, slider.Value);
            if (!applied && toggle.IsOn)
            {
                toggle.IsOn = false;
                ShowStatus($"{title} is no longer available.");
                return;
            }

            slider.IsEnabled = toggle.IsOn;
        }
        catch (Exception error)
        {
            toggle.IsOn = false;
            slider.IsEnabled = false;
            ShowStatus($"Could not dim {title}: {error.Message}");
        }
    }

    private static Grid CreateHeading(bool hasIcon)
    {
        var heading = new Grid { ColumnSpacing = 10 };
        heading.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = hasIcon ? GridLength.Auto : new GridLength(1, GridUnitType.Star)
        });
        if (hasIcon)
        {
            heading.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        return heading;
    }

    private static StackPanel CreateTargetLabels(string title, string detail)
    {
        var labels = new StackPanel { Spacing = 2 };
        labels.Children.Add(new TextBlock
        {
            Text = title,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        labels.Children.Add(new TextBlock
        {
            Text = detail,
            Foreground = ResourceBrush("TextFillColorSecondaryBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        return labels;
    }

    private static FrameworkElement CreateTargetIcon(ImageSource? icon)
    {
        if (icon is not null)
        {
            return new Image
            {
                Source = icon,
                Width = 24,
                Height = 24,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        return new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(5),
            Background = ResourceBrush("SubtleFillColorSecondaryBrush"),
            Child = new FontIcon { Glyph = "\uE8A5", FontSize = 15 }
        };
    }

    private static TextBlock CreateEmptyMessage(string message)
    {
        return new TextBlock
        {
            Text = message,
            Margin = new Thickness(8, 12, 8, 0),
            Foreground = ResourceBrush("TextFillColorSecondaryBrush")
        };
    }

    private static Brush ResourceBrush(string key)
    {
        return (Brush)Application.Current.Resources[key];
    }
}
