using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nightlight.Models;
using Nightlight.Services;

namespace Nightlight;

public sealed partial class MainPage : Page
{
    private readonly Dictionary<nint, ToggleSwitch> _windowToggles = [];
    private IReadOnlyList<WindowTarget> _allWindows = [];
    private bool _initialDataLoaded;
    private bool _loadingSettings = true;

    internal event EventHandler? ContentReady;

    public MainPage()
    {
        InitializeComponent();
        MainSelectorBar.SelectedItem = AppWindowsSelector;
        RememberLevelsToggle.IsOn = SettingsService.RememberLevels;
        ClearOnExitToggle.IsOn = SettingsService.ClearLevelsOnExit;
        ShortcutButton.Content = SettingsService.QuickPanelHotkey.DisplayText;
        NeutralModeRadio.IsChecked = !SettingsService.WarmMode;
        WarmModeRadio.IsChecked = SettingsService.WarmMode;
        WarmthSlider.Value = SettingsService.Warmth;
        WarmthSlider.IsEnabled = SettingsService.WarmMode;
        WarmthValue.Text = $"{Math.Round(SettingsService.Warmth)}%";
        OverlayManager.Current.SetTint(SettingsService.WarmMode, SettingsService.Warmth);
        _loadingSettings = false;

        OverlayManager.Current.WindowOverlayClosed += WindowOverlayClosed;
        Loaded += MainPage_Loaded;
        Unloaded += (_, _) => OverlayManager.Current.WindowOverlayClosed -= WindowOverlayClosed;
    }

    private async void MainPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (_initialDataLoaded)
        {
            return;
        }

        _initialDataLoaded = true;
        LoadDisplays();
        _ = LoadStartupStateAsync();

        try
        {
            await LoadWindowsAsync();
        }
        finally
        {
            ContentReady?.Invoke(this, EventArgs.Empty);
        }
    }

    private void LoadDisplays()
    {
        DisplayList.Children.Clear();
        IReadOnlyList<DisplayTarget> displays = DisplayDiscovery.GetDisplays();
        IReadOnlyDictionary<string, double> activeLevels = OverlayManager.Current.GetDisplayLevels();

        foreach (DisplayTarget display in displays)
        {
            string settingsKey = $"display:{display.Name}";
            bool isActive = activeLevels.TryGetValue(display.Id, out double activeLevel);
            double initialLevel = isActive ? activeLevel : SettingsService.GetDimLevel(settingsKey);
            DisplayList.Children.Add(CreateTargetCard(
                display.Name,
                display.Detail,
                $"Display-{display.Id}",
                (enabled, level) =>
                {
                    if (enabled)
                    {
                        OverlayManager.Current.EnableDisplay(display, level);
                    }
                    else
                    {
                        OverlayManager.Current.DisableDisplay(display.Id);
                    }

                    ClearStatus();
                    return true;
                },
                level =>
                {
                    OverlayManager.Current.SetDisplayLevel(display.Id, level);
                    SettingsService.SaveDimLevel(settingsKey, level);
                },
                out _,
                isActive,
                initialLevel));
        }

        if (displays.Count == 0)
        {
            DisplayList.Children.Add(CreateEmptyMessage("No displays found."));
        }
    }

    private async Task LoadWindowsAsync()
    {
        OverlayManager.Current.RefreshWindowOverlays();
        IReadOnlyDictionary<nint, double> activeLevels = OverlayManager.Current.GetWindowLevels();

        _allWindows = await Task.Run(WindowDiscovery.GetWindows);
        RenderWindowList(activeLevels);
    }

    internal void RefreshDisplays()
    {
        LoadDisplays();
        ClearStatus();
    }

    private void RenderWindowList(IReadOnlyDictionary<nint, double>? activeLevels = null)
    {
        activeLevels ??= OverlayManager.Current.GetWindowLevels();
        _windowToggles.Clear();
        WindowList.Children.Clear();

        string search = WindowSearchBox.Text.Trim();
        bool activeOnly = IsActiveOnlyFilter();
        IEnumerable<WindowTarget> filteredWindows = _allWindows.Where(window =>
            (!activeOnly || activeLevels.ContainsKey(window.Handle)) &&
            (search.Length == 0 ||
             window.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
             window.ProcessName.Contains(search, StringComparison.OrdinalIgnoreCase)));

        int visibleCount = 0;
        foreach (WindowTarget window in filteredWindows)
        {
            visibleCount++;
            string settingsKey = $"window:{window.ProcessName.ToLowerInvariant()}";
            bool isActive = activeLevels.TryGetValue(window.Handle, out double activeLevel);
            double initialLevel = isActive ? activeLevel : SettingsService.GetDimLevel(settingsKey);
            FrameworkElement card = CreateTargetCard(
                window.Title,
                window.ProcessName,
                $"Window-{window.Handle}",
                (enabled, level) => ToggleWindow(window.Handle, enabled, level),
                level =>
                {
                    OverlayManager.Current.SetWindowLevel(window.Handle, level);
                    SettingsService.SaveDimLevel(settingsKey, level);
                },
                out ToggleSwitch toggle,
                isActive,
                initialLevel,
                AppIconService.GetIcon(window.ExecutablePath),
                showFallbackIcon: true);

            _windowToggles[window.Handle] = toggle;
            WindowList.Children.Add(card);
        }

        if (visibleCount == 0)
        {
            string message = _allWindows.Count == 0
                ? "No other visible app windows found."
                : "No windows match this search and filter.";
            WindowList.Children.Add(CreateEmptyMessage(message));
        }
    }

    private bool ToggleWindow(nint windowHandle, bool enabled, double level)
    {
        bool applied = !enabled || OverlayManager.Current.EnableWindow(windowHandle, level);
        if (!enabled)
        {
            OverlayManager.Current.DisableWindow(windowHandle);
        }

        ClearStatus();
        if (IsActiveOnlyFilter())
        {
            DispatcherQueue.TryEnqueue(() => RenderWindowList());
        }

        return applied;
    }

    private async void RefreshWindowsButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadWindowsAsync();
        ClearStatus();
    }

    private void ResetWindowsButton_Click(object sender, RoutedEventArgs e)
    {
        ResetTeachingTip.IsOpen = true;
    }

    private void ResetTeachingTip_ActionButtonClick(TeachingTip sender, object args)
    {
        OverlayManager.Current.DisableAllWindows();
        RenderWindowList();
        ClearStatus();
        sender.IsOpen = false;
    }

    private void MainSelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (DisplaysPanel is null || AppWindowsPanel is null || SettingsPanel is null)
        {
            return;
        }

        DisplaysPanel.Visibility = sender.SelectedItem == DisplaysSelector ? Visibility.Visible : Visibility.Collapsed;
        AppWindowsPanel.Visibility = sender.SelectedItem == AppWindowsSelector ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = sender.SelectedItem == SettingsSelector ? Visibility.Visible : Visibility.Collapsed;
    }

    private void WindowSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            RenderWindowList();
        }
    }

    private void WindowFilterSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (WindowList is not null)
        {
            RenderWindowList();
        }
    }

    private bool IsActiveOnlyFilter()
    {
        return (WindowFilterSelector.SelectedItem as ComboBoxItem)?.Tag as string == "active";
    }

    private void WindowOverlayClosed(nint windowHandle)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_windowToggles.TryGetValue(windowHandle, out ToggleSwitch? toggle))
            {
                toggle.IsOn = false;
                toggle.IsEnabled = false;
            }

            if (IsActiveOnlyFilter())
            {
                RenderWindowList();
            }
        });
    }

    private void ClearStatus()
    {
        StatusText.Text = string.Empty;
        StatusBar.Visibility = Visibility.Collapsed;
    }

    private void ShowStatus(string message)
    {
        StatusText.Text = message;
        StatusBar.Visibility = Visibility.Visible;
    }
}
