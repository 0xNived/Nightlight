using System.ComponentModel;
using System.Runtime.InteropServices;
using Nightlight.Models;

namespace Nightlight.Services;

internal static class DisplayDiscovery
{
    private const uint MonitorInfoPrimary = 0x00000001;

    public static IReadOnlyList<DisplayTarget> GetDisplays()
    {
        var found = new List<(nint Handle, PixelRect Bounds, bool Primary)>();
        MonitorEnumProc callback = (nint monitor, nint deviceContext, ref NativeRect bounds, nint data) =>
        {
            var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info))
            {
                return true;
            }

            found.Add((
                monitor,
                new PixelRect(
                    info.Monitor.Left,
                    info.Monitor.Top,
                    info.Monitor.Right,
                    info.Monitor.Bottom),
                (info.Flags & MonitorInfoPrimary) != 0));

            return true;
        };

        if (!EnumDisplayMonitors(nint.Zero, nint.Zero, callback, nint.Zero))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        return found
            .OrderBy(item => item.Bounds.Left)
            .ThenBy(item => item.Bounds.Top)
            .Select((item, index) => new DisplayTarget(
                item.Handle.ToString(),
                $"Display {index + 1}{(item.Primary ? " (primary)" : string.Empty)}",
                $"{item.Bounds.Width} × {item.Bounds.Height}",
                item.Bounds))
            .ToList();
    }

    private delegate bool MonitorEnumProc(nint monitor, nint deviceContext, ref NativeRect bounds, nint data);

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
    private static extern bool EnumDisplayMonitors(
        nint deviceContext,
        nint clipRect,
        MonitorEnumProc callback,
        nint data);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
}
