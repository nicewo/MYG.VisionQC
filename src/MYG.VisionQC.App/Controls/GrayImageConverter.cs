using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MYG.VisionQC.Core.Imaging;

namespace MYG.VisionQC.App.Controls;

/// <summary>Converts <see cref="GrayImage"/> to a WPF bitmap (Bgr24 when Rgb data exists, else Gray8).</summary>
public sealed class GrayImageConverter : IValueConverter
{
    public static readonly GrayImageConverter Instance = new();

    /// <summary>
    /// Writes <paramref name="img"/> into <paramref name="target"/> when it has the same size/format, otherwise creates a new bitmap.
    /// Must be called on the UI thread.
    /// </summary>
    public static WriteableBitmap ToBitmap(GrayImage img, WriteableBitmap? target = null)
    {
        ArgumentNullException.ThrowIfNull(img);
        int w = Math.Max(1, img.Width);
        int h = Math.Max(1, img.Height);
        bool color = img.Rgb is not null;
        var format = color ? PixelFormats.Bgr24 : PixelFormats.Gray8;

        if (target is null || target.PixelWidth != w || target.PixelHeight != h || target.Format != format)
            target = new WriteableBitmap(w, h, 96, 96, format, null);

        if (img.Width == 0 || img.Height == 0)
            return target;

        var rect = new Int32Rect(0, 0, img.Width, img.Height);
        if (color)
        {
            var src = img.Rgb!;
            var bgr = new byte[src.Length];
            for (int i = 0; i + 2 < src.Length; i += 3)
            {
                bgr[i] = src[i + 2];
                bgr[i + 1] = src[i + 1];
                bgr[i + 2] = src[i];
            }
            target.WritePixels(rect, bgr, img.Width * 3, 0);
        }
        else
        {
            target.WritePixels(rect, img.Pixels, img.Width, 0);
        }

        return target;
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is GrayImage img ? ToBitmap(img) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
