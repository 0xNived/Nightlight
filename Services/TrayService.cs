using System.Drawing;
using System.Windows.Forms;
using Microsoft.UI.Dispatching;
using Microsoft.Win32;
using Nightlight.Models;

namespace Nightlight.Services;

internal sealed class TrayService : IDisposable
{
    private static readonly int[] DimLevels = [20, 35, 50, 65, 80];

    private readonly DispatcherQueue _dispatcherQueue;
    private readonly Action _showWindow;
    private readonly Action _exitApp;
    private readonly ContextMenuStrip _menu = new() { ShowImageMargin = false };
    private readonly ToolStripMenuItem _displaysMenu = new("Displays");
    private readonly Dictionary<string, DisplayMenu> _displayMenus = [];
    private readonly Icon _appIcon;
    private readonly NotifyIcon _icon;

    public TrayService(DispatcherQueue dispatcherQueue, Action showWindow, Action exitApp)
    {
        _dispatcherQueue = dispatcherQueue;
        _showWindow = showWindow;
        _exitApp = exitApp;

        BuildMenu();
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
        _menu.Opening += (_, _) => UpdateMenuState();
        SystemEvents.DisplaySettingsChanged += DisplaySettingsChanged;

        _ = _menu.Handle;
        _ = _displaysMenu.DropDown.Handle;
    }

    private void BuildMenu()
    {
        _menu.Items.Add("Open Nightlight", null, (_, _) => Enqueue(_showWindow));
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_displaysMenu);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => Enqueue(_exitApp));
        RebuildDisplayMenu();
    }

    private void RebuildDisplayMenu()
    {
        foreach (ToolStripItem item in _displaysMenu.DropDownItems.Cast<ToolStripItem>().ToArray())
        {
            item.Dispose();
        }

        _displaysMenu.DropDownItems.Clear();
        _displayMenus.Clear();

        IReadOnlyList<DisplayTarget> displays = DisplayDiscovery.GetDisplays();
        foreach (DisplayTarget display in displays)
        {
            var displayItem = new ToolStripMenuItem(display.Name);
            var offItem = new ToolStripMenuItem("Off");
            offItem.Click += (_, _) => Enqueue(() => OverlayManager.Current.DisableDisplay(display.Id));
            displayItem.DropDownItems.Add(offItem);
            displayItem.DropDownItems.Add(new ToolStripSeparator());

            var levelItems = new Dictionary<int, ToolStripMenuItem>();
            foreach (int level in DimLevels)
            {
                var levelItem = new ToolStripMenuItem($"{level}%");
                levelItem.Click += (_, _) => Enqueue(() =>
                {
                    OverlayManager.Current.EnableDisplay(display, level);
                    SettingsService.SaveDimLevel($"display:{display.Name}", level);
                });
                displayItem.DropDownItems.Add(levelItem);
                levelItems[level] = levelItem;
            }

            _displayMenus[display.Id] = new DisplayMenu(display, displayItem, offItem, levelItems);
            _displaysMenu.DropDownItems.Add(displayItem);
        }

        if (displays.Count == 0)
        {
            _displaysMenu.DropDownItems.Add(new ToolStripMenuItem("No displays found") { Enabled = false });
        }

        UpdateMenuState();
    }

    private void UpdateMenuState()
    {
        IReadOnlyDictionary<string, double> activeLevels = OverlayManager.Current.GetDisplayLevels();
        foreach ((string id, DisplayMenu menu) in _displayMenus)
        {
            bool active = activeLevels.TryGetValue(id, out double level);
            menu.Item.Text = active ? $"{menu.Display.Name} — {Math.Round(level)}%" : menu.Display.Name;
            menu.Item.Checked = active;
            menu.OffItem.Checked = !active;

            foreach ((int value, ToolStripMenuItem item) in menu.LevelItems)
            {
                item.Checked = active && Math.Abs(level - value) < 0.5;
            }
        }
    }

    private void DisplaySettingsChanged(object? sender, EventArgs e)
    {
        Enqueue(RebuildDisplayMenu);
    }

    private void Enqueue(Action action)
    {
        _dispatcherQueue.TryEnqueue(() => action());
    }

    public void Dispose()
    {
        SystemEvents.DisplaySettingsChanged -= DisplaySettingsChanged;
        _icon.Visible = false;
        _icon.Dispose();
        _appIcon.Dispose();
        _menu.Dispose();
    }

    private sealed record DisplayMenu(
        DisplayTarget Display,
        ToolStripMenuItem Item,
        ToolStripMenuItem OffItem,
        IReadOnlyDictionary<int, ToolStripMenuItem> LevelItems);
}
