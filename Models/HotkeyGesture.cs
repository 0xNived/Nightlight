using Windows.System;

namespace Nightlight.Models;

[Flags]
internal enum HotkeyModifiers : uint
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4
}

internal readonly record struct HotkeyGesture(HotkeyModifiers Modifiers, VirtualKey Key)
{
    public static HotkeyGesture Default { get; } = new(
        HotkeyModifiers.Control | HotkeyModifiers.Alt,
        VirtualKey.N);

    public string DisplayText
    {
        get
        {
            var parts = new List<string>(4);
            if (Modifiers.HasFlag(HotkeyModifiers.Control))
            {
                parts.Add("Ctrl");
            }

            if (Modifiers.HasFlag(HotkeyModifiers.Alt))
            {
                parts.Add("Alt");
            }

            if (Modifiers.HasFlag(HotkeyModifiers.Shift))
            {
                parts.Add("Shift");
            }

            parts.Add(KeyName(Key));
            return string.Join(" + ", parts);
        }
    }

    public static bool IsSupportedKey(VirtualKey key)
    {
        int value = (int)key;
        return value is >= 48 and <= 57 or >= 65 and <= 90 or >= 112 and <= 123;
    }

    private static string KeyName(VirtualKey key)
    {
        int value = (int)key;
        return value switch
        {
            >= 48 and <= 57 => ((char)value).ToString(),
            >= 65 and <= 90 => ((char)value).ToString(),
            >= 112 and <= 123 => $"F{value - 111}",
            _ => key.ToString()
        };
    }
}
