using System.Drawing;
using System.Drawing.Imaging;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Nightlight.Services;

internal static class AppIconService
{
    private static readonly Dictionary<string, byte[]?> IconCache =
        new(StringComparer.OrdinalIgnoreCase);

    public static ImageSource? GetIcon(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return null;
        }

        if (!IconCache.TryGetValue(executablePath, out byte[]? iconBytes))
        {
            iconBytes = ExtractIcon(executablePath);
            IconCache[executablePath] = iconBytes;
        }

        if (iconBytes is null)
        {
            return null;
        }

        using var memory = new MemoryStream(iconBytes, writable: false);
        using Windows.Storage.Streams.IRandomAccessStream stream = memory.AsRandomAccessStream();
        var source = new BitmapImage
        {
            DecodePixelWidth = 24,
            DecodePixelHeight = 24
        };
        source.SetSource(stream);
        return source;
    }

    private static byte[]? ExtractIcon(string executablePath)
    {
        try
        {
            using Icon? icon = Icon.ExtractAssociatedIcon(executablePath);
            if (icon is null)
            {
                return null;
            }

            using Bitmap bitmap = icon.ToBitmap();
            using var memory = new MemoryStream();
            bitmap.Save(memory, ImageFormat.Png);
            return memory.ToArray();
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
