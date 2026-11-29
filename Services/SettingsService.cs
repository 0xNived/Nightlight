using System.Globalization;
using Microsoft.Win32;
using Nightlight.Models;
using Windows.Graphics;
using Windows.System;

namespace Nightlight.Services;

internal static class SettingsService
{
    private const string SettingsPath = @"Software\Nightlight";
    private const string LevelsPath = @"Software\Nightlight\DimLevels";
    private const string RememberLevelsKey = "RememberLevels";
    private const string ClearLevelsOnExitKey = "ClearLevelsOnExit";
    private const string WarmModeKey = "WarmMode";
    private const string WarmthKey = "Warmth";
    private const string QuickPanelModifiersKey = "QuickPanelModifiers";
    private const string QuickPanelKeyKey = "QuickPanelKey";
    private const string QuickPanelXKey = "QuickPanelX";
    private const string QuickPanelYKey = "QuickPanelY";

    public static bool RememberLevels
    {
        get => ReadBool(RememberLevelsKey, true);
        set => WriteBool(RememberLevelsKey, value);
    }

    public static bool ClearLevelsOnExit
    {
        get => ReadBool(ClearLevelsOnExitKey, false);
        set => WriteBool(ClearLevelsOnExitKey, value);
    }

    public static bool WarmMode
    {
        get => ReadBool(WarmModeKey, false);
        set => WriteBool(WarmModeKey, value);
    }

    public static double Warmth
    {
        get => ReadDouble(SettingsPath, WarmthKey, 55);
        set => WriteDouble(SettingsPath, WarmthKey, value);
    }

    public static HotkeyGesture QuickPanelHotkey
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(SettingsPath);
            if (key?.GetValue(QuickPanelModifiersKey) is not int modifiers ||
                key.GetValue(QuickPanelKeyKey) is not int virtualKey)
            {
                return HotkeyGesture.Default;
            }

            var gesture = new HotkeyGesture((HotkeyModifiers)(uint)modifiers, (VirtualKey)virtualKey);
            return gesture.Modifiers != HotkeyModifiers.None && HotkeyGesture.IsSupportedKey(gesture.Key)
                ? gesture
                : HotkeyGesture.Default;
        }
        set
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsPath, writable: true);
            key.SetValue(QuickPanelModifiersKey, (int)value.Modifiers, RegistryValueKind.DWord);
            key.SetValue(QuickPanelKeyKey, (int)value.Key, RegistryValueKind.DWord);
        }
    }

    public static bool TryGetQuickPanelPosition(out PointInt32 position)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(SettingsPath);
        if (key?.GetValue(QuickPanelXKey) is int x &&
            key.GetValue(QuickPanelYKey) is int y)
        {
            position = new PointInt32(x, y);
            return true;
        }

        position = default;
        return false;
    }

    public static void SaveQuickPanelPosition(PointInt32 position)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsPath, writable: true);
        key.SetValue(QuickPanelXKey, position.X, RegistryValueKind.DWord);
        key.SetValue(QuickPanelYKey, position.Y, RegistryValueKind.DWord);
    }

    public static double GetDimLevel(string targetKey, double fallback = 35)
    {
        return RememberLevels ? ReadDouble(LevelsPath, targetKey, fallback) : fallback;
    }

    public static void SaveDimLevel(string targetKey, double level)
    {
        if (RememberLevels)
        {
            WriteDouble(LevelsPath, targetKey, level);
        }
    }

    public static void ClearSavedLevels()
    {
        Registry.CurrentUser.DeleteSubKeyTree(LevelsPath, throwOnMissingSubKey: false);
    }

    public static void HandleExit()
    {
        if (ClearLevelsOnExit)
        {
            ClearSavedLevels();
        }
    }

    private static bool ReadBool(string name, bool fallback)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(SettingsPath);
        return key?.GetValue(name) is int value ? value != 0 : fallback;
    }

    private static void WriteBool(string name, bool value)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsPath, writable: true);
        key.SetValue(name, value ? 1 : 0, RegistryValueKind.DWord);
    }

    private static double ReadDouble(string path, string name, double fallback)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(path);
        return key?.GetValue(name) is string value &&
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result)
                ? result
                : fallback;
    }

    private static void WriteDouble(string path, string name, double value)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(path, writable: true);
        key.SetValue(name, value.ToString(CultureInfo.InvariantCulture), RegistryValueKind.String);
    }
}
