using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Nightlight.Services;

namespace Nightlight;

public sealed partial class MainPage
{
    private async Task LoadStartupStateAsync()
    {
        try
        {
            (bool isEnabled, bool canChange) = await StartupService.GetStateAsync();
            _loadingSettings = true;
            StartupToggle.IsOn = isEnabled;
            StartupToggle.IsEnabled = canChange;
        }
        catch
        {
            StartupToggle.IsEnabled = false;
        }
        finally
        {
            _loadingSettings = false;
        }
    }

    private async void StartupToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings)
        {
            return;
        }

        try
        {
            bool updated = await StartupService.SetEnabledAsync(StartupToggle.IsOn);
            if (!updated)
            {
                _loadingSettings = true;
                StartupToggle.IsOn = false;
                ShowStatus("Startup permission was not enabled.");
            }
        }
        catch (Exception error)
        {
            _loadingSettings = true;
            StartupToggle.IsOn = false;
            ShowStatus($"Could not update startup: {error.Message}");
        }
        finally
        {
            _loadingSettings = false;
        }
    }

    private void RememberLevelsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings)
        {
            return;
        }

        SettingsService.RememberLevels = RememberLevelsToggle.IsOn;
        if (!RememberLevelsToggle.IsOn)
        {
            SettingsService.ClearSavedLevels();
        }
    }

    private void ClearOnExitToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_loadingSettings)
        {
            SettingsService.ClearLevelsOnExit = ClearOnExitToggle.IsOn;
        }
    }

    private void DimmingModeRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings || WarmModeRadio is null || WarmthSlider is null)
        {
            return;
        }

        bool warm = WarmModeRadio.IsChecked == true;
        SettingsService.WarmMode = warm;
        WarmthSlider.IsEnabled = warm;
        OverlayManager.Current.SetTint(warm, WarmthSlider.Value);
    }

    private void WarmthSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (WarmthValue is null)
        {
            return;
        }

        WarmthValue.Text = $"{Math.Round(e.NewValue)}%";
        if (_loadingSettings)
        {
            return;
        }

        SettingsService.Warmth = e.NewValue;
        if (WarmModeRadio.IsChecked == true)
        {
            OverlayManager.Current.SetTint(true, e.NewValue);
        }
    }

    private async void GitHubLink_Click(object sender, RoutedEventArgs e)
    {
        await Windows.System.Launcher.LaunchUriAsync(new Uri("https://github.com/0xNived/Nightlight"));
    }
}
