using Microsoft.Windows.AppLifecycle;
using Microsoft.UI.Xaml;
using Nightlight.Services;

namespace Nightlight;

public partial class App : Application
{
    private MainWindow? _window;
    private TrayService? _trayService;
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
        _window.Closed += (_, _) =>
        {
            _trayService?.Dispose();
            SettingsService.HandleExit();
            OverlayManager.Current.DisableAll();
        };
        _window.Activate();
    }

    private void MainInstance_Activated(object? sender, AppActivationArguments args)
    {
        _window?.DispatcherQueue.TryEnqueue(() => _window.ShowFromTray());
    }
}
