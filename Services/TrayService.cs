using System.Drawing;
using System.Windows.Forms;
using Microsoft.UI.Dispatching;
using Nightlight.Models;

namespace Nightlight.Services;

internal sealed class TrayService : IDisposable
{
    private static readonly int[] DimLevels = [20, 35, 50, 65, 80];

    private readonly DispatcherQueue _dispatcherQueue;
    private readonly Action _showWindow;
    private readonly Action _exitApp;
    private readonly ContextMenuStrip _menu = new() { ShowImageMargin = false };
    private readonly Icon _appIcon;
    private readonly NotifyIcon _icon;

    public TrayService(DispatcherQueue dispatcherQueue, Action showWindow, Action exitApp)
    {
        _dispatcherQueue = dispatcherQueue;
        _showWindow = showWindow;
        _exitApp = exitApp;

        _appIcon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!)
            ?? throw new InvalidOperationException("Nightlight icon is unavailable.");
        _icon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "Nightlight",
            ContextMenuStrip = _menu,
            Visible = true
        };

        _icon.DoubleClick += (_, _) => Enqueue(_showWindow);
        _menu.Opening += (_, _) => BuildMenu();
    }

    private void BuildMenu()
    {
        foreach (ToolStripItem item in _menu.Items.Cast<ToolStripItem>().ToArray())
        {
            item.Dispose();
        }

        _menu.Items.Clear();
        _menu.Items.Add("Open Nightlight", null, (_, _) => Enqueue(_showWindow));
        _menu.Items.Add(new ToolStripSeparator());

        var displaysMenu = new ToolStripMenuItem("Displays");
        IReadOnlyList<DisplayTarget> displays = DisplayDiscovery.GetDisplays();
        IReadOnlyDictionary<string, double> activeLevels = OverlayManager.Current.GetDisplayLevels();

        foreach (DisplayTarget display in displays)
        {
            bool active = activeLevels.TryGetValue(display.Id, out double currentLevel);
            var displayMenu = new ToolStripMenuItem(
                active ? $"{display.Name} — {Math.Round(currentLevel)}%" : display.Name)
            {
                Checked = active
            };

            var offItem = new ToolStripMenuItem("Off") { Checked = !active };
            offItem.Click += (_, _) => Enqueue(() =>
            {
                OverlayManager.Current.DisableDisplay(display.Id);
                SyncMainWindowLayer();
            });
            displayMenu.DropDownItems.Add(offItem);
            displayMenu.DropDownItems.Add(new ToolStripSeparator());

            foreach (int level in DimLevels)
            {
                var levelItem = new ToolStripMenuItem($"{level}%")
                {
                    Checked = active && Math.Abs(currentLevel - level) < 0.5
                };
                levelItem.Click += (_, _) => Enqueue(() =>
                {
                    OverlayManager.Current.EnableDisplay(display, level);
                    SettingsService.SaveDimLevel($"display:{display.Name}", level);
                    SyncMainWindowLayer();
                });
                displayMenu.DropDownItems.Add(levelItem);
            }

            displaysMenu.DropDownItems.Add(displayMenu);
        }

        if (displays.Count == 0)
        {
            displaysMenu.DropDownItems.Add(new ToolStripMenuItem("No displays found") { Enabled = false });
        }

        _menu.Items.Add(displaysMenu);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => Enqueue(_exitApp));
    }

    private void SyncMainWindowLayer()
    {
        WindowLayer.SetTopmost(App.MainWindowHandle, OverlayManager.Current.HasDisplayOverlays);
    }

    private void Enqueue(Action action)
    {
        _dispatcherQueue.TryEnqueue(() => action());
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _appIcon.Dispose();
        _menu.Dispose();
    }
}
