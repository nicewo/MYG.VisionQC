using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;
using Xunit;
using ZXing;
using ZXing.Common;

namespace MYG.VisionQC.Tests;

public class QrTests
{
    private static MeasurementContext Ctx(string? expected, int thr = 128)
    {
        var roi = new Roi { Threshold = thr, Min = 0, Max = 1 };
        if (expected is not null) roi.Params["Expected"] = expected;
        return new MeasurementContext(roi, new Dictionary<string, MeasurementResult>());
    }

    // Renders "ABC-123" as a QR code and returns it as an 8-bit gray image.
    private static GrayImage QrImage(string text, int size = 300)
    {
        var writer = new BarcodeWriterPixelData
        {
            Format = BarcodeFormat.QR_CODE,
            Options = new EncodingOptions { Width = size, Height = size, Margin = 10 },
        };
        var px = writer.Write(text);

        // Pixels are 4-byte BGRA; black/white modules, so any channel gives the gray value.
        var gray = new byte[px.Width * px.Height];
        for (int i = 0, p = 0; i < gray.Length; i++, p += 4)
            gray[i] = (byte)((px.Pixels[p] + px.Pixels[p + 1] + px.Pixels[p + 2]) / 3);

        return new GrayImage(px.Width, px.Height, gray);
    }

    [Fact]
    public void Qr_DecodesAndPassesWhenExpectedContained()
    {
        var r = new QrMeasurement().Run(QrImage("ABC-123"), Ctx("123"));

        Assert.Equal("ABC-123", r.Text);
        Assert.Equal(1, r.Value);
        Assert.True(r.Pass);
    }

    [Fact]
    public void Qr_FailsWhenExpectedNotContained()
    {
        var r = new QrMeasurement().Run(QrImage("ABC-123"), Ctx("999"));

        Assert.Equal("ABC-123", r.Text);
        Assert.False(r.Pass);
    }

    [Fact]
    public void Qr_ReportsNotReadWhenNoCodePresent()
    {
        var blank = new GrayImage(100, 100, Enumerable.Repeat((byte)255, 100 * 100).ToArray());

        var r = new QrMeasurement().Run(blank, Ctx("123"));

        Assert.Equal("okunamadı", r.Text);
        Assert.Equal(0, r.Value);
        Assert.False(r.Pass);
    }
}
