using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Nightlight.Models;

namespace Nightlight.Services;

internal static class WindowDiscovery
{
    private const int DwmWindowAttributeCloaked = 14;

    public static IReadOnlyList<WindowTarget> GetWindows()
    {
        int currentProcessId = Environment.ProcessId;
        var windows = new List<WindowTarget>();

        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || GetWindowTextLength(window) == 0)
            {
                return true;
            }

            if (DwmGetWindowAttribute(
                window,
                DwmWindowAttributeCloaked,
                out int cloaked,
                sizeof(int)) == 0 && cloaked != 0)
            {
                return true;
            }

            GetWindowThreadProcessId(window, out uint processId);
            if (processId == 0 || processId == currentProcessId)
            {
                return true;
            }

            string title = ReadWindowTitle(window);
            if (string.IsNullOrWhiteSpace(title))
            {
                return true;
            }

            try
            {
                using Process process = Process.GetProcessById((int)processId);
                string? executablePath = null;
                try
                {
                    executablePath = process.MainModule?.FileName;
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // Some system processes do not expose their executable path.
                }

                windows.Add(new WindowTarget(window, title, process.ProcessName, executablePath));
            }
            catch (ArgumentException)
            {
                // The process closed while the list was being built.
            }

            return true;
        }, nint.Zero);

        return windows
            .OrderBy(window => window.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(window => window.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string ReadWindowTitle(nint window)
    {
        int length = GetWindowTextLength(window);
        var text = new StringBuilder(length + 1);
        GetWindowText(window, text, text.Capacity);
        return text.ToString().Trim();
    }

    private delegate bool EnumWindowsProc(nint window, nint data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextLengthW")]
    private static extern int GetWindowTextLength(nint window);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(
        nint window,
        int attribute,
        out int value,
        int valueSize);
}
