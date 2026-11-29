using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Nightlight.Models;
using Nightlight.Services;
using Windows.Graphics;
using Windows.System;

namespace Nightlight;

internal sealed partial class QuickPanelWindow : Window
{
    private static readonly nint HwndTopmost = new(-1);
    private static readonly nint HwndNotTopmost = new(-2);
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoActivate = 0x0010;
    private const uint MonitorDefaultToNearest = 2;
    private const int GwlExStyle = -20;
    private const int DwmWindowCornerPreference = 33;
    private const int DwmWindowCornerRound = 2;
    private const nint WsExToolWindow = 0x00000080;
    private const nint WsExAppWindow = 0x00040000;

    private readonly Action _showMainWindow;
    private readonly nint _windowHandle;
    private bool _allowClose;
    private bool _isVisible;
    private bool _positionInitialized;

    public QuickPanelWindow(Action showMainWindow)
    {
        InitializeComponent();
        _showMainWindow = showMainWindow;
        _windowHandle = WinRT.Interop.WindowNative.GetWindowHandle(this);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(DragRegion);

        nint extendedStyle = GetWindowLongPtr(_windowHandle, GwlExStyle);
        SetWindowLongPtr(
            _windowHandle,
            GwlExStyle,
            (extendedStyle | WsExToolWindow) & ~WsExAppWindow);

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsResizable = false;
            presenter.SetBorderAndTitleBar(false, false);
        }

        int cornerPreference = DwmWindowCornerRound;
        DwmSetWindowAttribute(
            _windowHandle,
            DwmWindowCornerPreference,
            ref cornerPreference,
            sizeof(int));

        AppWindow.Resize(new SizeInt32(400, 440));
        PanelSelector.SelectedItem = DisplaysSelector;
        AppWindow.Closing += AppWindow_Closing;
        Activated += QuickPanelWindow_Activated;
    }

    public void Toggle()
    {
        if (_isVisible)
        {
            Hide();
        }
        else
        {
            Show();
        }
    }

    public void Hide()
    {
        if (!_isVisible)
        {
            return;
        }

        SavePosition();
        SetTopmost(false);
        AppWindow.Hide();
        _isVisible = false;
    }

    public void CloseForExit()
    {
        SavePosition();
        _allowClose = true;
        Close();
    }

    private void Show()
    {
        RefreshDisplays();
        if (PanelSelector.SelectedItem == AppsSelector)
        {
            _ = RefreshAppsAsync();
        }

        if (!_positionInitialized)
        {
            PositionWindow();
            _positionInitialized = true;
        }

        _isVisible = true;
        AppWindow.Show();
        SetTopmost(true);
        Activate();
        SetForegroundWindow(_windowHandle);
        OpenButton.Focus(FocusState.Programmatic);
    }

    private void RefreshDisplays()
    {
        DisplayList.Children.Clear();
        IReadOnlyList<DisplayTarget> displays = DisplayDiscovery.GetDisplays();
        IReadOnlyDictionary<string, double> activeLevels = OverlayManager.Current.GetDisplayLevels();

        foreach (DisplayTarget display in displays)
        {
            bool active = activeLevels.TryGetValue(display.Id, out double activeLevel);
            double initialLevel = active
                ? activeLevel
                : SettingsService.GetDimLevel($"display:{display.Name}");
            DisplayList.Children.Add(CreateDisplayControl(display, active, initialLevel));
        }

        if (displays.Count == 0)
        {
            DisplayList.Children.Add(CreateEmptyMessage("No displays found."));
        }

        if (PanelSelector.SelectedItem != AppsSelector)
        {
            int height = Math.Clamp(158 + displays.Count * 101, 280, 460);
            AppWindow.Resize(new SizeInt32(400, height));
        }
    }

    private async Task RefreshAppsAsync()
    {
        AppList.Children.Clear();
        AppList.Children.Add(CreateEmptyMessage("Loading apps..."));

        IReadOnlyList<WindowTarget> windows = await Task.Run(WindowDiscovery.GetWindows);
        IReadOnlyDictionary<nint, double> activeLevels = OverlayManager.Current.GetWindowLevels();
        AppList.Children.Clear();

        foreach (WindowTarget window in windows)
        {
            bool active = activeLevels.TryGetValue(window.Handle, out double activeLevel);
            string settingsKey = $"window:{window.ProcessName.ToLowerInvariant()}";
            double initialLevel = active
                ? activeLevel
                : SettingsService.GetDimLevel(settingsKey);
            AppList.Children.Add(CreateAppControl(window, settingsKey, active, initialLevel));
        }

        if (windows.Count == 0)
        {
            AppList.Children.Add(CreateEmptyMessage("No app windows found."));
        }

        if (PanelSelector.SelectedItem == AppsSelector)
        {
            AppWindow.Resize(new SizeInt32(400, 500));
        }
    }

    private FrameworkElement CreateDisplayControl(DisplayTarget display, bool active, double initialLevel)
    {
        (Border card, Slider slider, ToggleSwitch toggle, TextBlock levelText) =
            CreateControlShell(display.Name, null, initialLevel, active);

        toggle.Toggled += (_, _) =>
        {
            slider.IsEnabled = toggle.IsOn;
            if (toggle.IsOn)
            {
                OverlayManager.Current.EnableDisplay(display, slider.Value);
                SettingsService.SaveDimLevel($"display:{display.Name}", slider.Value);
                SetTopmost(true);
            }
            else
            {
                OverlayManager.Current.DisableDisplay(display.Id);
            }
        };
        slider.ValueChanged += (_, args) =>
        {
            levelText.Text = $"{Math.Round(args.NewValue)}%";
            if (toggle.IsOn)
            {
                OverlayManager.Current.SetDisplayLevel(display.Id, args.NewValue);
                SettingsService.SaveDimLevel($"display:{display.Name}", args.NewValue);
            }
        };

        return card;
    }

    private FrameworkElement CreateAppControl(
        WindowTarget window,
        string settingsKey,
        bool active,
        double initialLevel)
    {
        ImageSource? icon = AppIconService.GetIcon(window.ExecutablePath);
        (Border card, Slider slider, ToggleSwitch toggle, TextBlock levelText) =
            CreateControlShell(window.Title, icon, initialLevel, active);

        toggle.Toggled += (_, _) =>
        {
            bool applied = !toggle.IsOn || OverlayManager.Current.EnableWindow(window.Handle, slider.Value);
            if (!applied)
            {
                toggle.IsOn = false;
                return;
            }

            slider.IsEnabled = toggle.IsOn;
            if (toggle.IsOn)
            {
                SettingsService.SaveDimLevel(settingsKey, slider.Value);
                SetTopmost(true);
            }
            else
            {
                OverlayManager.Current.DisableWindow(window.Handle);
            }
        };
        slider.ValueChanged += (_, args) =>
        {
            levelText.Text = $"{Math.Round(args.NewValue)}%";
            if (toggle.IsOn)
            {
                OverlayManager.Current.SetWindowLevel(window.Handle, args.NewValue);
                SettingsService.SaveDimLevel(settingsKey, args.NewValue);
            }
        };

        return card;
    }

    private static (Border Card, Slider Slider, ToggleSwitch Toggle, TextBlock LevelText)
        CreateControlShell(string title, ImageSource? icon, double initialLevel, bool active)
    {
        var levelText = new TextBlock
        {
            Text = $"{Math.Round(initialLevel)}%",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = ResourceBrush("TextFillColorSecondaryBrush")
        };
        var slider = new Slider
        {
            Minimum = 10,
            Maximum = 85,
            Value = initialLevel,
            StepFrequency = 1,
            IsThumbToolTipEnabled = true,
            IsEnabled = active
        };
        var toggle = new ToggleSwitch
        {
            IsOn = active,
            MinWidth = 0,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        AutomationProperties.SetName(toggle, $"Dim {title}");
        AutomationProperties.SetName(slider, $"{title} dim level");

        var heading = new Grid { ColumnSpacing = 8 };
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = icon is null ? new GridLength(0) : GridLength.Auto });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        if (icon is not null)
        {
            heading.Children.Add(new Image
            {
                Source = icon,
                Width = 20,
                Height = 20,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        var titleText = new TextBlock
        {
            Text = title,
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(titleText, 1);
        heading.Children.Add(titleText);
        Grid.SetColumn(levelText, 2);
        heading.Children.Add(levelText);
        Grid.SetColumn(toggle, 3);
        heading.Children.Add(toggle);

        var content = new StackPanel { Spacing = 5 };
        content.Children.Add(heading);
        content.Children.Add(slider);
        var card = new Border
        {
            Padding = new Thickness(11, 7, 11, 7),
            Background = ResourceBrush("CardBackgroundFillColorDefaultBrush"),
            BorderBrush = ResourceBrush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Child = content
        };

        return (card, slider, toggle, levelText);
    }

    private async void PanelSelector_SelectionChanged(
        SelectorBar sender,
        SelectorBarSelectionChangedEventArgs args)
    {
        if (DisplaysPanel is null || AppsPanel is null || TurnOffButton is null)
        {
            return;
        }

        bool showApps = sender.SelectedItem == AppsSelector;
        DisplaysPanel.Visibility = showApps ? Visibility.Collapsed : Visibility.Visible;
        AppsPanel.Visibility = showApps ? Visibility.Visible : Visibility.Collapsed;
        TurnOffButton.Content = showApps ? "Turn apps off" : "Turn displays off";

        if (showApps)
        {
            AppWindow.Resize(new SizeInt32(400, 500));
            await RefreshAppsAsync();
        }
        else
        {
            RefreshDisplays();
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        if (PanelSelector.SelectedItem == AppsSelector)
        {
            await RefreshAppsAsync();
        }
        else
        {
            RefreshDisplays();
        }
    }

    private void TurnOffButton_Click(object sender, RoutedEventArgs e)
    {
        if (PanelSelector.SelectedItem == AppsSelector)
        {
            OverlayManager.Current.DisableAllWindows();
            _ = RefreshAppsAsync();
            return;
        }

        foreach (DisplayTarget display in DisplayDiscovery.GetDisplays())
        {
            OverlayManager.Current.DisableDisplay(display.Id);
        }

        RefreshDisplays();
    }

    private void PositionWindow()
    {
        if (SettingsService.TryGetQuickPanelPosition(out PointInt32 savedPosition) &&
            MonitorFromPoint(
                new NativePoint { X = savedPosition.X + 20, Y = savedPosition.Y + 20 },
                0) != nint.Zero)
        {
            AppWindow.Move(savedPosition);
            return;
        }

        GetCursorPos(out NativePoint cursor);
        nint monitor = MonitorFromPoint(cursor, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return;
        }

        int x = info.WorkArea.Left + (info.WorkArea.Right - info.WorkArea.Left - AppWindow.Size.Width) / 2;
        int y = info.WorkArea.Top + 24;
        AppWindow.Move(new PointInt32(x, y));
    }

    private void SavePosition()
    {
        if (_positionInitialized)
        {
            SettingsService.SaveQuickPanelPosition(AppWindow.Position);
        }
    }

    private void SetTopmost(bool topmost)
    {
        SetWindowPos(
            _windowHandle,
            topmost ? HwndTopmost : HwndNotTopmost,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    private void OpenButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _showMainWindow();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Hide();
        }
    }

    private void QuickPanelWindow_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (_isVisible && args.WindowActivationState == WindowActivationState.Deactivated)
        {
            Hide();
        }
    }

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_allowClose)
        {
            return;
        }

        args.Cancel = true;
        Hide();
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

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public NativeRect Monitor;
        public NativeRect WorkArea;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        nint window,
        nint insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint window, int index, nint newValue);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        nint window,
        int attribute,
        ref int value,
        int valueSize);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out NativePoint point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
}
