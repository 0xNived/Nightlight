using System.ComponentModel;
using System.Runtime.InteropServices;
using Nightlight.Models;

namespace Nightlight.Services;

internal sealed partial class OverlayManager
{
    private const uint WsPopup = 0x80000000;
    private const uint WsExLayered = 0x00080000;
    private const uint WsExTransparent = 0x00000020;
    private const uint WsExToolWindow = 0x00000080;
    private const uint WsExNoActivate = 0x08000000;
    private const uint LwaAlpha = 0x00000002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private const uint SwpHideWindow = 0x0080;
    private const uint WmEraseBackground = 0x0014;
    private const int BlackBrush = 4;
    private const int DwmWindowAttributeExtendedFrameBounds = 9;
    private const string OverlayClassName = "Nightlight.Overlay";

    private static readonly nint HwndTopmost = new(-1);
    private static readonly WindowProc OverlayWindowProc = HandleOverlayMessage;

    private static nint CreateOverlay(nint owner = default)
    {
        EnsureOverlayClass();
        nint overlay = CreateWindowEx(
            WsExLayered | WsExTransparent | WsExToolWindow | WsExNoActivate,
            OverlayClassName,
            null,
            WsPopup,
            0,
            0,
            0,
            0,
            owner,
            nint.Zero,
            nint.Zero,
            nint.Zero);

        if (overlay == nint.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        return overlay;
    }

    private static void PlaceOverlay(nint overlay, nint insertAfter, PixelRect bounds, bool show)
    {
        uint flags = SwpNoActivate | (show ? SwpShowWindow : 0);
        if (!SetWindowPos(overlay, insertAfter, bounds.Left, bounds.Top, bounds.Width, bounds.Height, flags))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    private static bool TryGetWindowBounds(nint window, out PixelRect bounds)
    {
        if (!IsWindow(window))
        {
            bounds = default;
            return false;
        }

        int result = DwmGetWindowAttribute(
            window,
            DwmWindowAttributeExtendedFrameBounds,
            out NativeRect rect,
            Marshal.SizeOf<NativeRect>());

        if (result != 0 && !GetWindowRect(window, out rect))
        {
            bounds = default;
            return false;
        }

        bounds = new PixelRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
        return bounds.Width > 0 && bounds.Height > 0;
    }

    private static void ApplyLevel(nint overlay, double level)
    {
        byte alpha = (byte)Math.Round(Math.Clamp(level, 0, 100) * 255 / 100);
        if (!SetLayeredWindowAttributes(overlay, 0, alpha, LwaAlpha))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    private static nint HandleOverlayMessage(nint window, uint message, nint wParam, nint lParam)
    {
        if (message == WmEraseBackground && wParam != nint.Zero && GetClientRect(window, out NativeRect bounds))
        {
            FillRect(wParam, ref bounds, _overlayBrush);
            return 1;
        }

        return DefWindowProc(window, message, wParam, lParam);
    }

    private static void EnsureOverlayClass()
    {
        if (_overlayClassRegistered)
        {
            return;
        }

        var windowClass = new WindowClass
        {
            WindowProc = OverlayWindowProc,
            Instance = GetModuleHandle(null),
            ClassName = OverlayClassName
        };

        if (RegisterClass(ref windowClass) == 0)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        _overlayClassRegistered = true;
    }

    private delegate nint WindowProc(nint window, uint message, nint wParam, nint lParam);

    private delegate void WinEventProc(
        nint hook,
        uint eventType,
        nint window,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Style;
        [MarshalAs(UnmanagedType.FunctionPtr)]
        public WindowProc WindowProc;
        public int ClassExtraBytes;
        public int WindowExtraBytes;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint BackgroundBrush;
        public string? MenuName;
        public string ClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint GetModuleHandle(string? moduleName);

    [DllImport("gdi32.dll")]
    private static extern nint GetStockObject(int objectIndex);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint CreateSolidBrush(uint color);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(nint value);

    [DllImport("user32.dll")]
    private static extern int FillRect(nint deviceContext, ref NativeRect rect, nint brush);

    [DllImport("user32.dll", EntryPoint = "RegisterClassW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClass(ref WindowClass windowClass);

    [DllImport("user32.dll", EntryPoint = "DefWindowProcW")]
    private static extern nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowEx(
        uint extendedStyle,
        string className,
        string? windowName,
        uint style,
        int x,
        int y,
        int width,
        int height,
        nint parent,
        nint menu,
        nint instance,
        nint parameter);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetLayeredWindowAttributes(nint window, uint colorKey, byte alpha, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        nint window,
        nint insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out NativeRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint window, out NativeRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool InvalidateRect(nint window, nint rect, bool erase);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UpdateWindow(nint window);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWinEventHook(
        uint eventMin,
        uint eventMax,
        nint eventHookModule,
        WinEventProc callback,
        uint processId,
        uint threadId,
        uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWinEvent(nint hook);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(
        nint window,
        int attribute,
        out NativeRect value,
        int valueSize);
}
