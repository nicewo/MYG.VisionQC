namespace MYG.VisionQC.Core.Imaging;

/// <summary>
/// 8-bit grayscale image used by all measurements. Pixels are row-major (y * Width + x).
/// Optional Rgb buffer (3 bytes per pixel, RGB order) is kept for color-aware functions (e.g. RedCount) and overlays.
/// Instances are treated as immutable: measurements must never mutate the input.
/// </summary>
public sealed class GrayImage
{
    public GrayImage(int width, int height, byte[] pixels, byte[]? rgb = null)
    {
        if (width < 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height < 0) throw new ArgumentOutOfRangeException(nameof(height));
        ArgumentNullException.ThrowIfNull(pixels);

        long count = (long)width * height;
        if (pixels.Length != count)
            throw new ArgumentException($"Pixel buffer length {pixels.Length} does not match {width}x{height}.", nameof(pixels));
        if (rgb is not null && rgb.Length != count * 3)
            throw new ArgumentException($"Rgb buffer length {rgb.Length} does not match {width}x{height}x3.", nameof(rgb));

        Width = width;
        Height = height;
        Pixels = pixels;
        Rgb = rgb;
    }

    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    /// <summary>RGB24 buffer (R,G,B per pixel) or null when the source had no color data.</summary>
    public byte[]? Rgb { get; }

    /// <summary>Gray value at (x, y). Throws <see cref="ArgumentOutOfRangeException"/> outside the image.</summary>
    public byte this[int x, int y]
    {
        get
        {
            if ((uint)x >= (uint)Width) throw new ArgumentOutOfRangeException(nameof(x));
            if ((uint)y >= (uint)Height) throw new ArgumentOutOfRangeException(nameof(y));
            return Pixels[y * Width + x];
        }
    }

    /// <summary>True when the gray value at (x, y) is below <paramref name="thr"/>.</summary>
    public bool IsDark(int x, int y, int thr) => this[x, y] < thr;

    /// <summary>
    /// Returns a copy of the rectangle (x, y, w, h), clamped to the image bounds.
    /// The result may be empty (Width or Height 0) when the rectangle lies outside the image.
    /// Rgb data is copied too when present.
    /// </summary>
    public GrayImage Crop(int x, int y, int w, int h)
    {
        int x0 = Math.Clamp(x, 0, Width);
        int y0 = Math.Clamp(y, 0, Height);
        int x1 = Math.Clamp(x + Math.Max(0, w), 0, Width);
        int y1 = Math.Clamp(y + Math.Max(0, h), 0, Height);

        int cw = x1 - x0;
        int ch = y1 - y0;
        var pixels = new byte[cw * ch];
        byte[]? rgb = Rgb is null ? null : new byte[cw * ch * 3];

        for (int row = 0; row < ch; row++)
        {
            int srcRow = (y0 + row) * Width + x0;
            Buffer.BlockCopy(Pixels, srcRow, pixels, row * cw, cw);
            if (rgb is not null)
                Buffer.BlockCopy(Rgb!, srcRow * 3, rgb, row * cw * 3, cw * 3);
        }

        return new GrayImage(cw, ch, pixels, rgb);
    }

    /// <summary>
    /// Builds a grayscale image from an RGB24 buffer (R,G,B per pixel).
    /// Luma uses ITU-R BT.601 weights. The RGB buffer is kept (copied) for color-aware functions.
    /// </summary>
    public static GrayImage FromRgb24(int width, int height, byte[] rgb)
    {
        ArgumentNullException.ThrowIfNull(rgb);
        long count = (long)width * height;
        if (rgb.Length != count * 3)
            throw new ArgumentException($"RGB24 buffer length {rgb.Length} does not match {width}x{height}x3.", nameof(rgb));

        var pixels = new byte[count];
        for (int i = 0, p = 0; i < pixels.Length; i++, p += 3)
        {
            int r = rgb[p];
            int g = rgb[p + 1];
            int b = rgb[p + 2];
            pixels[i] = (byte)((r * 299 + g * 587 + b * 114) / 1000);
        }

        return new GrayImage(width, height, pixels, (byte[])rgb.Clone());
    }
}
