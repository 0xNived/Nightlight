using System.ComponentModel;
using System.Runtime.InteropServices;
using Nightlight.Models;

namespace Nightlight.Services;

internal sealed class HotkeyService : IDisposable
{
    private const int HotkeyId = 0x4E49;
    private const uint WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const nuint SubclassId = 0x4E49;

    private readonly nint _windowHandle;
    private readonly Action _action;
    private readonly SubclassProc _subclassProc;
    private HotkeyGesture? _registeredGesture;

    public HotkeyService(nint windowHandle, Action action)
    {
        _windowHandle = windowHandle;
        _action = action;
        _subclassProc = WindowSubclassProc;

        if (!SetWindowSubclass(_windowHandle, _subclassProc, SubclassId, 0))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    public bool TryRegister(HotkeyGesture gesture)
    {
        HotkeyGesture? previous = _registeredGesture;
        Unregister();

        bool registered = RegisterHotKey(
            _windowHandle,
            HotkeyId,
            (uint)gesture.Modifiers | ModNoRepeat,
            (uint)gesture.Key);
        if (registered)
        {
            _registeredGesture = gesture;
            return true;
        }

        if (previous is HotkeyGesture previousGesture)
        {
            TryRegister(previousGesture);
        }

        return false;
    }

    public void Unregister()
    {
        if (_registeredGesture is null)
        {
            return;
        }

        UnregisterHotKey(_windowHandle, HotkeyId);
        _registeredGesture = null;
    }

    public void Dispose()
    {
        Unregister();
        RemoveWindowSubclass(_windowHandle, _subclassProc, SubclassId);
    }

    private nint WindowSubclassProc(
        nint window,
        uint message,
        nuint wParam,
        nint lParam,
        nuint subclassId,
        nuint referenceData)
    {
        if (message == WmHotkey && (int)wParam == HotkeyId)
        {
            _action();
            return 0;
        }

        return DefSubclassProc(window, message, wParam, lParam);
    }

    private delegate nint SubclassProc(
        nint window,
        uint message,
        nuint wParam,
        nint lParam,
        nuint subclassId,
        nuint referenceData);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(
        nint window,
        SubclassProc callback,
        nuint subclassId,
        nuint referenceData);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(
        nint window,
        SubclassProc callback,
        nuint subclassId);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);
}
