using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;
using ZXing;
using ZXing.Common;

namespace MYG.VisionQC.Core.Measurements;

/// <summary>
/// Decodes a code (QR, DataMatrix, Code128) in the ROI after binarising with <see cref="Roi.Threshold"/>
/// (dark = gray &lt; Threshold). Value = 1 when a code was decoded, else 0.
/// Pass when the decoded text contains Params["Expected"]; when no Expected param is set, Pass means "decoded".
/// Text = decoded text, or "okunamadı" when nothing was decoded.
/// </summary>
public sealed class QrMeasurement : IMeasurement
{
    public const string NotReadText = "okunamadı";

    public MeasurementFunction Function => MeasurementFunction.Qr;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        string? decoded = Decode(crop, ctx.Roi.Threshold);
        ctx.Roi.Params.TryGetValue("Expected", out var expected);

        var r = new MeasurementResult
        {
            Value = decoded is null ? 0 : 1,
            Text = decoded ?? NotReadText,
        };

        r.Pass = decoded is not null &&
                 (string.IsNullOrEmpty(expected) || decoded.Contains(expected, StringComparison.Ordinal));
        return r;
    }

    private static string? Decode(GrayImage crop, int threshold)
    {
        if (crop.Width == 0 || crop.Height == 0) return null;

        // Binarise into a fresh buffer: black (0) = dark pixel, white (255) = bright. Input is not mutated.
        var bin = new byte[crop.Pixels.Length];
        for (int i = 0; i < bin.Length; i++)
            bin[i] = crop.Pixels[i] < threshold ? (byte)0 : (byte)255;

        var source = new GrayLuminanceSource(bin, crop.Width, crop.Height);
        var bitmap = new BinaryBitmap(new HybridBinarizer(source));

        var hints = new Dictionary<DecodeHintType, object>
        {
            [DecodeHintType.POSSIBLE_FORMATS] = new List<BarcodeFormat>
            {
                BarcodeFormat.QR_CODE,
                BarcodeFormat.DATA_MATRIX,
                BarcodeFormat.CODE_128,
            },
            [DecodeHintType.TRY_HARDER] = true,
        };

        try
        {
            var reader = new MultiFormatReader { Hints = hints };
            return reader.decode(bitmap)?.Text;
        }
        catch (ReaderException)
        {
            return null;
        }
    }

    /// <summary>Read-only 8-bit luminance view over a byte buffer, for ZXing.</summary>
    private sealed class GrayLuminanceSource : LuminanceSource
    {
        private readonly byte[] _pixels;

        public GrayLuminanceSource(byte[] pixels, int width, int height) : base(width, height)
        {
            _pixels = pixels;
        }

        public override byte[] getRow(int y, byte[] row)
        {
            if (row is null || row.Length < Width) row = new byte[Width];
            Buffer.BlockCopy(_pixels, y * Width, row, 0, Width);
            return row;
        }

        public override byte[] Matrix => _pixels;
    }
}
