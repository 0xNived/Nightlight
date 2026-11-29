using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace Nightlight.Services;

internal static class StartupService
{
    private const string StartupTaskId = "NightlightStartup";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "Nightlight";
    private const int ErrorInsufficientBuffer = 122;

    public static async Task<(bool IsEnabled, bool CanChange)> GetStateAsync()
    {
        if (!HasPackageIdentity())
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            string? command = key?.GetValue(RunValueName) as string;
            return (string.Equals(command, StartupCommand, StringComparison.OrdinalIgnoreCase), true);
        }

        StartupTask task = await StartupTask.GetAsync(StartupTaskId);
        return (
            task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy,
            task.State is not StartupTaskState.DisabledByPolicy and not StartupTaskState.EnabledByPolicy);
    }

    public static async Task<bool> SetEnabledAsync(bool enabled)
    {
        if (!HasPackageIdentity())
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (enabled)
            {
                key.SetValue(RunValueName, StartupCommand, RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(RunValueName, throwOnMissingValue: false);
            }

            return enabled == IsRegistryStartupEnabled();
        }

        StartupTask task = await StartupTask.GetAsync(StartupTaskId);
        if (!enabled)
        {
            task.Disable();
            return true;
        }

        StartupTaskState state = await task.RequestEnableAsync();
        return state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
    }

    private static string StartupCommand => $"\"{Environment.ProcessPath}\"";

    private static bool IsRegistryStartupEnabled()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return string.Equals(
            key?.GetValue(RunValueName) as string,
            StartupCommand,
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasPackageIdentity()
    {
        uint length = 0;
        int result = GetCurrentPackageFullName(ref length, null);
        return result is 0 or ErrorInsufficientBuffer;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(
        ref uint packageFullNameLength,
        StringBuilder? packageFullName);
}
