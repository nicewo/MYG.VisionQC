using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;
using Xunit;

namespace MYG.VisionQC.Tests;

public class DistanceMeasurementTests
{
    private static MeasurementContext Ctx(Roi? roi = null, IReadOnlyDictionary<string, MeasurementResult>? prev = null) =>
        new(roi ?? new Roi { Threshold = 128 }, prev ?? new Dictionary<string, MeasurementResult>());

    private static GrayImage Build(int w, int h, Func<int, int, bool> dark)
    {
        var px = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = dark(x, y) ? (byte)0 : (byte)255;
        return new GrayImage(w, h, px);
    }

    [Fact]
    public void GapRunL_CountsBrightFromRight()
    {
        // thin dark strip at rows 10..12 reaching the right edge, solid block x<60 from row 13
        var img = Build(100, 50, (x, y) => (y is >= 10 and <= 12) || (y >= 13 && x < 60));
        var r = new GapRunLMeasurement().Run(img, Ctx());
        Assert.Equal(40, r.Value);
        Assert.True(r.Pass);
    }

    [Fact]
    public void GapRunR_CountsBrightFromLeft()
    {
        var img = Build(100, 50, (x, y) => (y is >= 10 and <= 12) || (y >= 13 && x >= 40));
        var r = new GapRunRMeasurement().Run(img, Ctx());
        Assert.Equal(40, r.Value);
        Assert.True(r.Pass);
    }

    [Fact]
    public void GapRun_NoDarkEdge_Fails()
    {
        var img = Build(100, 50, (_, _) => false);
        var l = new GapRunLMeasurement().Run(img, Ctx());
        var rr = new GapRunRMeasurement().Run(img, Ctx());
        Assert.False(l.Pass);
        Assert.False(string.IsNullOrEmpty(l.Text));
        Assert.False(rr.Pass);
    }

    [Fact]
    public void VerticalGapMm_UsesDefaults()
    {
        // bright rows at the bottom: 60 per column except column 5 with 40
        var img = Build(20, 100, (x, y) => y < 100 - (x == 5 ? 40 : 60));
        var r = new VerticalGapMmMeasurement().Run(img, Ctx());
        Assert.Equal(196, r.Value); // 198 - (40-32)/4.41 = 196.19
        Assert.True(r.Pass);
    }

    [Fact]
    public void VerticalGapMm_ParsesParamsInvariant()
    {
        var img = Build(20, 100, (x, y) => y < 100 - (x == 5 ? 40 : 60));
        var roi = new Roi
        {
            Threshold = 128,
            Params = new() { ["RefMm"] = "100.4", ["OffsetPx"] = "0", ["PxPerMm"] = "2.5" }
        };
        var r = new VerticalGapMmMeasurement().Run(img, Ctx(roi));
        Assert.Equal(84, r.Value); // 100.4 - 40/2.5 = 84.4
    }

    private static GrayImage NotchImage() =>
        // dark part x 60..139; left arm cut (bright x 60..79) from row 30; right dark block x 140..159 from row 20
        Build(200, 100, (x, y) =>
            (x is >= 60 and <= 139 && !(x < 80 && y >= 30)) || (x is >= 140 and <= 159 && y >= 20));

    [Fact]
    public void NotchLength_ComputesMicrometres()
    {
        var roi = new Roi { Threshold = 128, Params = new() { ["Base"] = "5" } };
        var r = new NotchLengthMeasurement().Run(NotchImage(), Ctx(roi));
        Assert.Equal(4220, r.Value); // 5000 - (30-20)*78
        Assert.Equal("4.2 mm", r.Text);
        Assert.True(r.Pass);
    }

    [Fact]
    public void NotchLength_CustomUmPerPx()
    {
        var roi = new Roi { Threshold = 128, Params = new() { ["Base"] = "5", ["UmPerPx"] = "100.0" } };
        var r = new NotchLengthMeasurement().Run(NotchImage(), Ctx(roi));
        Assert.Equal(4000, r.Value);
    }

    [Fact]
    public void NotchLength_NoPart_Fails()
    {
        var img = Build(200, 100, (_, _) => true); // all dark: no outside edge
        var r = new NotchLengthMeasurement().Run(img, Ctx());
        Assert.False(r.Pass);
        Assert.False(string.IsNullOrEmpty(r.Text));
    }

    [Fact]
    public void BottomProbe_FindsBottomUpDarkY_AndAlwaysPasses()
    {
        var img = Build(90, 60, (x, y) => (x == 30 && (y == 40 || y == 10)) || (x == 60 && y == 25));
        var r = new BottomProbeMeasurement().Run(img, Ctx(new Roi { Threshold = 128, Min = 1000, Max = 2000 }));
        Assert.Equal(40, r.Value);
        Assert.Equal(25, r.Value2);
        Assert.True(r.Pass);
    }

    [Fact]
    public void BottomProbe_NothingDark_StillPasses()
    {
        var img = Build(90, 60, (_, _) => false);
        var r = new BottomProbeMeasurement().Run(img, Ctx());
        Assert.True(r.Pass);
        Assert.Equal(-1, r.Value);
        Assert.Equal(-1, r.Value2);
    }

    [Fact]
    public void Difference_AbsOfPreviousValues()
    {
        var roi = new Roi { Threshold = 128, Params = new() { ["A"] = "ROI1", ["B"] = "ROI2" } };
        var prev = new Dictionary<string, MeasurementResult>
        {
            ["ROI1"] = new() { Value = 7 },
            ["ROI2"] = new() { Value = 10 }
        };
        var r = new DifferenceMeasurement().Run(Build(1, 1, (_, _) => false), Ctx(roi, prev));
        Assert.Equal(3, r.Value);
        Assert.True(r.Pass);
    }

    [Fact]
    public void Difference_MissingRoi_FailsWithText()
    {
        var roi = new Roi { Threshold = 128, Params = new() { ["A"] = "ROI1", ["B"] = "ROI2" } };
        var prev = new Dictionary<string, MeasurementResult> { ["ROI1"] = new() { Value = 7 } };
        var r = new DifferenceMeasurement().Run(Build(1, 1, (_, _) => false), Ctx(roi, prev));
        Assert.False(r.Pass);
        Assert.False(string.IsNullOrEmpty(r.Text));
    }
}
