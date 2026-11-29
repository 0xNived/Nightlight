using Microsoft.Windows.AppLifecycle;
using Microsoft.UI.Xaml;
using Nightlight.Models;
using Nightlight.Services;

namespace Nightlight;

public partial class App : Application
{
    private MainWindow? _window;
    private TrayService? _trayService;
    private HotkeyService? _hotkeyService;
    private QuickPanelWindow? _quickPanel;
    private AppInstance? _mainInstance;

    public App()
    {
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        AppInstance currentInstance = AppInstance.GetCurrent();
        _mainInstance = AppInstance.FindOrRegisterForKey("Nightlight.Main");
        if (!_mainInstance.IsCurrent)
        {
            await _mainInstance.RedirectActivationToAsync(currentInstance.GetActivatedEventArgs());
            Exit();
            return;
        }

        _mainInstance.Activated += MainInstance_Activated;
        _window = new MainWindow();
        _trayService = new TrayService(
            _window.DispatcherQueue,
            _window.ShowFromTray,
            _window.ExitFromTray);
        RegisterQuickPanelHotkey(SettingsService.QuickPanelHotkey);
        _window.Closed += (_, _) =>
        {
            _hotkeyService?.Dispose();
            _quickPanel?.CloseForExit();
            _trayService?.Dispose();
            SettingsService.HandleExit();
            OverlayManager.Current.DisableAll();
        };
        _window.Activate();
    }

    internal bool RegisterQuickPanelHotkey(HotkeyGesture gesture)
    {
        if (_window is null)
        {
            return false;
        }

        _hotkeyService ??= new HotkeyService(
            WinRT.Interop.WindowNative.GetWindowHandle(_window),
            ToggleQuickPanel);
        return _hotkeyService.TryRegister(gesture);
    }

    internal void SuspendQuickPanelHotkey()
    {
        _hotkeyService?.Dispose();
        _hotkeyService = null;
        _quickPanel?.Hide();
    }

    private void ToggleQuickPanel()
    {
        if (_window is null)
        {
            return;
        }

        _quickPanel ??= new QuickPanelWindow(_window.ShowFromTray);
        _quickPanel.Toggle();
    }

    private void MainInstance_Activated(object? sender, AppActivationArguments args)
    {
        _window?.DispatcherQueue.TryEnqueue(() => _window.ShowFromTray());
    }
}
