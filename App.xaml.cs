using Microsoft.UI.Xaml;
using Nightlight.Services;

namespace Nightlight;

public partial class App : Application
{
    private MainWindow? _window;
    private TrayService? _trayService;

    public static nint MainWindowHandle { get; private set; }

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        MainWindowHandle = WinRT.Interop.WindowNative.GetWindowHandle(_window);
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
}
