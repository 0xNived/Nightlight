using Windows.Storage;

namespace Nightlight.Services;

internal static class SettingsService
{
    private const string RememberLevelsKey = "RememberLevels";
    private const string ClearLevelsOnExitKey = "ClearLevelsOnExit";
    private const string WarmModeKey = "WarmMode";
    private const string WarmthKey = "Warmth";
    private const string LevelContainerName = "DimLevels";

    private static ApplicationDataContainer LocalSettings => ApplicationData.Current.LocalSettings;

    public static bool RememberLevels
    {
        get => ReadBool(RememberLevelsKey, true);
        set => LocalSettings.Values[RememberLevelsKey] = value;
    }

    public static bool ClearLevelsOnExit
    {
        get => ReadBool(ClearLevelsOnExitKey, false);
        set => LocalSettings.Values[ClearLevelsOnExitKey] = value;
    }

    public static bool WarmMode
    {
        get => ReadBool(WarmModeKey, false);
        set => LocalSettings.Values[WarmModeKey] = value;
    }

    public static double Warmth
    {
        get => ReadDouble(WarmthKey, 55);
        set => LocalSettings.Values[WarmthKey] = value;
    }

    public static double GetDimLevel(string targetKey, double fallback = 35)
    {
        if (!RememberLevels)
        {
            return fallback;
        }

        ApplicationDataContainer levels = LocalSettings.CreateContainer(
            LevelContainerName,
            ApplicationDataCreateDisposition.Always);
        return levels.Values.TryGetValue(targetKey, out object? value) && value is double level
            ? level
            : fallback;
    }

    public static void SaveDimLevel(string targetKey, double level)
    {
        if (!RememberLevels)
        {
            return;
        }

        ApplicationDataContainer levels = LocalSettings.CreateContainer(
            LevelContainerName,
            ApplicationDataCreateDisposition.Always);
        levels.Values[targetKey] = level;
    }

    public static void ClearSavedLevels()
    {
        LocalSettings.DeleteContainer(LevelContainerName);
    }

    public static void HandleExit()
    {
        if (ClearLevelsOnExit)
        {
            ClearSavedLevels();
        }
    }

    private static bool ReadBool(string key, bool fallback)
    {
        return LocalSettings.Values.TryGetValue(key, out object? value) && value is bool result
            ? result
            : fallback;
    }

    private static double ReadDouble(string key, double fallback)
    {
        return LocalSettings.Values.TryGetValue(key, out object? value) && value is double result
            ? result
            : fallback;
    }
}
