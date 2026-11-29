using System.ComponentModel;
using System.Runtime.InteropServices;
using Nightlight.Models;

namespace Nightlight.Services;

internal sealed partial class OverlayManager
{
    private const uint EventObjectDestroy = 0x8001;
    private const uint EventObjectLocationChange = 0x800B;
    private const uint WineventOutOfContext = 0x0000;
    private const uint WineventSkipOwnProcess = 0x0002;
    private const int ObjidWindow = 0;

    private static bool _overlayClassRegistered;
    private static nint _overlayBrush = GetStockObject(BlackBrush);

    private readonly Dictionary<string, Overlay> _displayOverlays = [];
    private readonly Dictionary<nint, Overlay> _windowOverlays = [];
    private readonly WinEventProc _winEventProc;
    private nint _winEventHook;

    public static OverlayManager Current { get; } = new();

    public event Action<nint>? WindowOverlayClosed;

    private OverlayManager()
    {
        _winEventProc = HandleWinEvent;
    }

    public bool HasDisplayOverlays => _displayOverlays.Count > 0;

    public bool HasWindowOverlays => _windowOverlays.Count > 0;

    public void SetTint(bool warm, double warmth)
    {
        double amount = warm ? Math.Clamp(warmth, 0, 100) / 100 : 0;
        byte red = (byte)Math.Round(52 * amount);
        byte green = (byte)Math.Round(24 * amount);
        nint newBrush = CreateSolidBrush((uint)(red | green << 8));
        if (newBrush == nint.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        nint oldBrush = _overlayBrush;
        _overlayBrush = newBrush;

        foreach (Overlay overlay in AllOverlays())
        {
            InvalidateRect(overlay.Handle, nint.Zero, true);
            UpdateWindow(overlay.Handle);
        }

        if (oldBrush != GetStockObject(BlackBrush))
        {
            DeleteObject(oldBrush);
        }
    }

    public void EnableDisplay(DisplayTarget display, double level)
    {
        DisableDisplay(display.Id);
        nint overlay = CreateOverlay();
        _displayOverlays[display.Id] = new Overlay(overlay, level);
        ApplyLevel(overlay, level);
        PlaceOverlay(overlay, HwndTopmost, display.Bounds, true);
    }

    public void DisableDisplay(string displayId)
    {
        if (_displayOverlays.Remove(displayId, out Overlay? overlay))
        {
            DestroyWindow(overlay.Handle);
        }
    }

    public void SetDisplayLevel(string displayId, double level)
    {
        if (_displayOverlays.TryGetValue(displayId, out Overlay? overlay))
        {
            overlay.Level = level;
            ApplyLevel(overlay.Handle, level);
        }
    }

    public bool EnableWindow(nint targetWindow, double level)
    {
        DisableWindow(targetWindow);
        if (!TryGetWindowBounds(targetWindow, out PixelRect bounds))
        {
            return false;
        }

        nint overlay = CreateOverlay(targetWindow);
        _windowOverlays[targetWindow] = new Overlay(overlay, level);
        ApplyLevel(overlay, level);
        PlaceOverlay(overlay, nint.Zero, bounds, true);
        if (!EnsureWindowTracking())
        {
            _windowOverlays.Remove(targetWindow);
            DestroyWindow(overlay);
            return false;
        }

        return true;
    }

    public void DisableWindow(nint targetWindow)
    {
        if (_windowOverlays.Remove(targetWindow, out Overlay? overlay))
        {
            DestroyWindow(overlay.Handle);
        }

        StopWindowTrackingIfIdle();
    }

    public void SetWindowLevel(nint targetWindow, double level)
    {
        if (_windowOverlays.TryGetValue(targetWindow, out Overlay? overlay))
        {
            overlay.Level = level;
            ApplyLevel(overlay.Handle, level);
        }
    }

    public IReadOnlyDictionary<nint, double> GetWindowLevels()
    {
        return _windowOverlays.ToDictionary(item => item.Key, item => item.Value.Level);
    }

    public IReadOnlyDictionary<string, double> GetDisplayLevels()
    {
        return _displayOverlays.ToDictionary(item => item.Key, item => item.Value.Level);
    }

    public IReadOnlyList<nint> RefreshWindowOverlays()
    {
        var closedWindows = new List<nint>();

        foreach ((nint targetWindow, Overlay overlay) in _windowOverlays)
        {
            if (!IsWindow(targetWindow))
            {
                DestroyWindow(overlay.Handle);
                closedWindows.Add(targetWindow);
                continue;
            }

            if (!IsWindowVisible(targetWindow) || IsIconic(targetWindow) ||
                !TryGetWindowBounds(targetWindow, out PixelRect bounds))
            {
                SetWindowPos(overlay.Handle, targetWindow, 0, 0, 0, 0, SwpNoActivate | SwpHideWindow);
                continue;
            }

            PlaceOverlay(overlay.Handle, nint.Zero, bounds, true);
        }

        foreach (nint targetWindow in closedWindows)
        {
            _windowOverlays.Remove(targetWindow);
        }

        StopWindowTrackingIfIdle();

        return closedWindows;
    }

    public void DisableAll()
    {
        foreach (Overlay overlay in AllOverlays())
        {
            DestroyWindow(overlay.Handle);
        }

        _displayOverlays.Clear();
        _windowOverlays.Clear();
        StopWindowTracking();
    }

    public void DisableAllWindows()
    {
        foreach (Overlay overlay in _windowOverlays.Values)
        {
            DestroyWindow(overlay.Handle);
        }

        _windowOverlays.Clear();
        StopWindowTracking();
    }

    private bool EnsureWindowTracking()
    {
        if (_winEventHook != nint.Zero)
        {
            return true;
        }

        _winEventHook = SetWinEventHook(
            EventObjectDestroy,
            EventObjectLocationChange,
            nint.Zero,
            _winEventProc,
            0,
            0,
            WineventOutOfContext | WineventSkipOwnProcess);
        return _winEventHook != nint.Zero;
    }

    private void StopWindowTrackingIfIdle()
    {
        if (_windowOverlays.Count == 0)
        {
            StopWindowTracking();
        }
    }

    private void StopWindowTracking()
    {
        if (_winEventHook == nint.Zero)
        {
            return;
        }

        UnhookWinEvent(_winEventHook);
        _winEventHook = nint.Zero;
    }

    private void HandleWinEvent(
        nint hook,
        uint eventType,
        nint window,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime)
    {
        if (objectId != ObjidWindow || childId != 0 ||
            !_windowOverlays.TryGetValue(window, out Overlay? overlay))
        {
            return;
        }

        if (eventType == EventObjectDestroy || !IsWindow(window))
        {
            DestroyWindow(overlay.Handle);
            _windowOverlays.Remove(window);
            StopWindowTrackingIfIdle();
            WindowOverlayClosed?.Invoke(window);
            return;
        }

        if (!IsWindowVisible(window) || IsIconic(window) ||
            !TryGetWindowBounds(window, out PixelRect bounds))
        {
            SetWindowPos(overlay.Handle, window, 0, 0, 0, 0, SwpNoActivate | SwpHideWindow);
            return;
        }

        PlaceOverlay(overlay.Handle, nint.Zero, bounds, true);
    }

    private IEnumerable<Overlay> AllOverlays()
    {
        return _displayOverlays.Values.Concat(_windowOverlays.Values);
    }

    private sealed class Overlay(nint handle, double level)
    {
        public nint Handle { get; } = handle;

        public double Level { get; set; } = level;
    }
}
