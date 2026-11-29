using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Input;
using Nightlight.Models;
using Nightlight.Services;
using Windows.System;
using Windows.UI.Core;

namespace Nightlight;

public sealed partial class MainPage
{
    private bool _capturingShortcut;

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

    private void ShortcutButton_Click(object sender, RoutedEventArgs e)
    {
        if (_capturingShortcut)
        {
            return;
        }

        _capturingShortcut = true;
        ShortcutButton.Content = "Press shortcut";
        ((App)Application.Current).SuspendQuickPanelHotkey();

        ShortcutButton.Focus(FocusState.Programmatic);
    }

    private void ShortcutButton_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!_capturingShortcut)
        {
            return;
        }

        e.Handled = true;
        if (e.Key == VirtualKey.Escape)
        {
            CancelShortcutCapture();
            return;
        }

        if (e.Key is VirtualKey.Control or VirtualKey.Menu or VirtualKey.Shift)
        {
            return;
        }

        HotkeyModifiers modifiers = CurrentModifiers();
        if (modifiers == HotkeyModifiers.None || !HotkeyGesture.IsSupportedKey(e.Key))
        {
            ShowStatus("Use Ctrl, Alt or Shift with a letter, number or F-key.");
            return;
        }

        HotkeyGesture previous = SettingsService.QuickPanelHotkey;
        var gesture = new HotkeyGesture(modifiers, e.Key);
        bool configured = ((App)Application.Current).RegisterQuickPanelHotkey(gesture);
        if (!configured)
        {
            ((App)Application.Current).RegisterQuickPanelHotkey(previous);
            ShowStatus("That shortcut is already used by another app.");
            CancelShortcutCapture(restoreRegistration: false);
            return;
        }

        SettingsService.QuickPanelHotkey = gesture;
        _capturingShortcut = false;
        ShortcutButton.Content = gesture.DisplayText;
        ClearStatus();
    }

    private void ShortcutButton_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_capturingShortcut)
        {
            CancelShortcutCapture();
        }
    }

    private void CancelShortcutCapture(bool restoreRegistration = true)
    {
        _capturingShortcut = false;
        HotkeyGesture gesture = SettingsService.QuickPanelHotkey;
        ShortcutButton.Content = gesture.DisplayText;
        if (restoreRegistration)
        {
            ((App)Application.Current).RegisterQuickPanelHotkey(gesture);
        }
    }

    private static HotkeyModifiers CurrentModifiers()
    {
        HotkeyModifiers modifiers = HotkeyModifiers.None;
        if (IsKeyDown(VirtualKey.Control))
        {
            modifiers |= HotkeyModifiers.Control;
        }

        if (IsKeyDown(VirtualKey.Menu))
        {
            modifiers |= HotkeyModifiers.Alt;
        }

        if (IsKeyDown(VirtualKey.Shift))
        {
            modifiers |= HotkeyModifiers.Shift;
        }

        return modifiers;
    }

    private static bool IsKeyDown(VirtualKey key)
    {
        CoreVirtualKeyStates state = InputKeyboardSource.GetKeyStateForCurrentThread(key);
        return state.HasFlag(CoreVirtualKeyStates.Down);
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
