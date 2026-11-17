using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;
using Xunit;

namespace MYG.VisionQC.Tests;

public class CountMeasurementTests
{
    private static MeasurementContext Ctx(double min, double max, int thr = 128) =>
        new(new Roi { Threshold = thr, Min = min, Max = max }, new Dictionary<string, MeasurementResult>());

    // 20x10, left 7 columns dark (0), rest bright (255)
    private static GrayImage LeftDark()
    {
        var px = new byte[20 * 10];
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 20; x++)
                px[y * 20 + x] = x < 7 ? (byte)0 : (byte)255;
        return new GrayImage(20, 10, px);
    }

    [Fact]
    public void DarkCount_CountsDarkPixels()
    {
        var img = LeftDark();
        var r = new DarkCountMeasurement().Run(img, Ctx(70, 70));
        Assert.Equal(70, r.Value);
        Assert.True(r.Pass);
        Assert.False(new DarkCountMeasurement().Run(img, Ctx(0, 69)).Pass);
    }

    [Fact]
    public void BrightCount_CountsBrightPixels()
    {
        var img = LeftDark();
        var r = new BrightCountMeasurement().Run(img, Ctx(130, 130));
        Assert.Equal(130, r.Value);
        Assert.True(r.Pass);
        Assert.False(new BrightCountMeasurement().Run(img, Ctx(131, 200)).Pass);
    }

    [Fact]
    public void Threshold_IsExclusiveForDark()
    {
        var img = new GrayImage(2, 1, new byte[] { 127, 128 });
        Assert.Equal(1, new DarkCountMeasurement().Run(img, Ctx(0, 10)).Value);
        Assert.Equal(1, new BrightCountMeasurement().Run(img, Ctx(0, 10)).Value);
    }

    [Fact]
    public void RedCount_UsesRgbRule()
    {
        // px0 red, px1 not red enough (G too high), px2 red but below threshold, px3 gray
        var rgb = new byte[]
        {
            200, 100, 100,
            200, 180, 100,
            100, 0, 0,
            90, 90, 90
        };
        var img = GrayImage.FromRgb24(4, 1, rgb);
        var r = new RedCountMeasurement().Run(img, Ctx(1, 1, 150));
        Assert.Equal(1, r.Value);
        Assert.True(r.Pass);
    }

    [Fact]
    public void RedCount_WithoutRgb_IsZero()
    {
        var r = new RedCountMeasurement().Run(LeftDark(), Ctx(0, 0));
        Assert.Equal(0, r.Value);
        Assert.True(r.Pass);
    }

    [Fact]
    public void MaxBrightRun_FindsLongestRunAcrossRows()
    {
        var img = LeftDark();
        var r = new MaxBrightRunMeasurement().Run(img, Ctx(13, 13));
        Assert.Equal(13, r.Value);
        Assert.True(r.Pass);
        Assert.NotEmpty(r.Overlay);

        // row 3: bright run of 5 in the middle, all else dark
        var px = new byte[20 * 5];
        for (int x = 4; x < 9; x++) px[3 * 20 + x] = 255;
        var r2 = new MaxBrightRunMeasurement().Run(new GrayImage(20, 5, px), Ctx(6, 100));
        Assert.Equal(5, r2.Value);
        Assert.False(r2.Pass);
    }

    [Fact]
    public void MaxBrightRun_AllDark_IsZero()
    {
        var r = new MaxBrightRunMeasurement().Run(new GrayImage(5, 5, new byte[25]), Ctx(0, 0));
        Assert.Equal(0, r.Value);
        Assert.Empty(r.Overlay);
    }

    [Fact]
    public void LeftEdgeRun_MeasuresDarkRunFromLeft()
    {
        var r = new LeftEdgeRunMeasurement().Run(LeftDark(), Ctx(7, 7));
        Assert.Equal(7, r.Value);
        Assert.True(r.Pass);
        Assert.Contains(r.Overlay, o => o is OPoint p && p.X == 7 && p.Y == 5);
        Assert.False(new LeftEdgeRunMeasurement().Run(LeftDark(), Ctx(8, 20)).Pass);
    }

    [Fact]
    public void LeftEdgeRun_UniformImage_IsFullWidth()
    {
        var r = new LeftEdgeRunMeasurement().Run(new GrayImage(20, 10, new byte[200]), Ctx(0, 100));
        Assert.Equal(20, r.Value);
    }

    [Fact]
    public void TopEdgeRun_MeasuresRunFromTop()
    {
        // 10x20, top 4 rows bright, rest dark
        var px = new byte[10 * 20];
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 10; x++) px[y * 10 + x] = 255;
        var img = new GrayImage(10, 20, px);
        var r = new TopEdgeRunMeasurement().Run(img, Ctx(4, 4));
        Assert.Equal(4, r.Value);
        Assert.True(r.Pass);
        Assert.Contains(r.Overlay, o => o is OPoint p && p.X == 5 && p.Y == 4);
        Assert.False(new TopEdgeRunMeasurement().Run(img, Ctx(5, 9)).Pass);
    }

    [Fact]
    public void EmptyImage_ReturnsZeroWithoutThrowing()
    {
        var empty = new GrayImage(0, 0, Array.Empty<byte>());
        Assert.Equal(0, new LeftEdgeRunMeasurement().Run(empty, Ctx(0, 0)).Value);
        Assert.Equal(0, new TopEdgeRunMeasurement().Run(empty, Ctx(0, 0)).Value);
        Assert.Equal(0, new MaxBrightRunMeasurement().Run(empty, Ctx(0, 0)).Value);
    }

    [Fact]
    public void Run_DoesNotMutateInput()
    {
        var img = LeftDark();
        var copy = (byte[])img.Pixels.Clone();
        new MaxBrightRunMeasurement().Run(img, Ctx(0, 100));
        new LeftEdgeRunMeasurement().Run(img, Ctx(0, 100));
        Assert.Equal(copy, img.Pixels);
    }
}
