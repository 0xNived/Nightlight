using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace Nightlight;

public sealed partial class MainWindow : Window
{
    private bool _allowClose;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new Windows.Graphics.SizeInt32(540, 760));
        AppWindow.Closing += AppWindow_Closing;
        RootFrame.Navigate(typeof(MainPage));
    }

    public void ShowFromTray()
    {
        if (RootFrame.Content is MainPage page)
        {
            page.RefreshDisplays();
        }

        AppWindow.Show();
        Activate();
    }

    public void ExitFromTray()
    {
        _allowClose = true;
        Close();
    }

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_allowClose)
        {
            return;
        }

        args.Cancel = true;
        AppWindow.Hide();
    }

    private void StartupOverlay_Loaded(object sender, RoutedEventArgs e)
    {
        StartupFade.Begin();
    }

    private void StartupFade_Completed(object? sender, object e)
    {
        StartupOverlay.Visibility = Visibility.Collapsed;
    }

    private async void GitHubButton_Click(object sender, RoutedEventArgs e)
    {
        await Windows.System.Launcher.LaunchUriAsync(new Uri("https://github.com/0xNived/Nightlight"));
    }
}
