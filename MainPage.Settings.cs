using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Nightlight.Services;
using Windows.ApplicationModel;

namespace Nightlight;

public sealed partial class MainPage
{
    private async Task LoadStartupStateAsync()
    {
        try
        {
            StartupTask startupTask = await StartupTask.GetAsync("NightlightStartup");
            _loadingSettings = true;
            StartupToggle.IsOn = startupTask.State == StartupTaskState.Enabled;
            StartupToggle.IsEnabled = startupTask.State != StartupTaskState.DisabledByPolicy;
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
            StartupTask startupTask = await StartupTask.GetAsync("NightlightStartup");
            if (StartupToggle.IsOn)
            {
                StartupTaskState state = await startupTask.RequestEnableAsync();
                if (state != StartupTaskState.Enabled)
                {
                    _loadingSettings = true;
                    StartupToggle.IsOn = false;
                    ShowStatus("Startup permission was not enabled.");
                }
            }
            else
            {
                startupTask.Disable();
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

    private void UpdateMainWindowLayer()
    {
        WindowLayer.SetTopmost(App.MainWindowHandle, OverlayManager.Current.HasDisplayOverlays);
    }

    private async void GitHubLink_Click(object sender, RoutedEventArgs e)
    {
        await Windows.System.Launcher.LaunchUriAsync(new Uri("https://github.com/0xNived/Nightlight"));
    }
}
