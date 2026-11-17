using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;
using Xunit;

namespace MYG.VisionQC.Tests;

public class AngleMeasurementTests
{
    private static MeasurementContext Ctx(double min = 0, double max = int.MaxValue) =>
        new(new Roi { Threshold = 128, Min = min, Max = max }, new Dictionary<string, MeasurementResult>());

    /// <summary>Rasterises a half-plane: pixels where <paramref name="dark"/> is true are 0, others 255.</summary>
    private static GrayImage HalfPlane(int w, int h, Func<int, int, bool> dark)
    {
        var px = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = dark(x, y) ? (byte)0 : (byte)255;
        return new GrayImage(w, h, px);
    }

    private static double Tan(double deg) => Math.Tan(deg * Math.PI / 180.0);

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(10)]
    public void EdgeAngleH_MatchesSlope(double deg)
    {
        double k = Tan(deg);
        var img = HalfPlane(300, 200, (x, y) => y < 60 + k * x);
        var r = new EdgeAngleHMeasurement().Run(img, Ctx());
        Assert.InRange(r.Value, deg - 1, deg + 1);
        Assert.True(r.Pass);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(10)]
    public void EdgeAngleV_MatchesSlope(double deg)
    {
        double k = Tan(deg);
        var img = HalfPlane(300, 200, (x, y) => x < 50 + k * y);
        var r = new EdgeAngleVMeasurement().Run(img, Ctx());
        Assert.InRange(r.Value, deg - 1, deg + 1);
        Assert.True(r.Pass);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(10)]
    public void TiltX100_MatchesSlope(double deg)
    {
        double k = Tan(deg);
        var img = HalfPlane(300, 600, (x, y) => x >= 50 + k * y);
        var r = new TiltX100Measurement().Run(img, Ctx());
        Assert.InRange(r.Value, deg * 100 - 100, deg * 100 + 100);
        Assert.True(r.Pass);
    }

    [Theory]
    [InlineData(0, 90)]
    [InlineData(10, 80)]
    [InlineData(20, 70)]
    public void SideAngleL_90IsVertical(double tilt, int expected)
    {
        double k = Tan(tilt);
        var img = HalfPlane(300, 400, (x, y) => x <= 100 + k * y);
        var r = new SideAngleLMeasurement().Run(img, Ctx());
        Assert.InRange(r.Value, expected - 1, expected + 1);
        Assert.True(r.Pass);
    }

    [Theory]
    [InlineData(0, 90)]
    [InlineData(10, 80)]
    [InlineData(20, 70)]
    public void SideAngleR_90IsVertical(double tilt, int expected)
    {
        double k = Tan(tilt);
        var img = HalfPlane(300, 400, (x, y) => x >= 100 + k * y);
        var r = new SideAngleRMeasurement().Run(img, Ctx());
        Assert.InRange(r.Value, expected - 1, expected + 1);
        Assert.True(r.Pass);
    }

    [Fact]
    public void PassWindowIsApplied()
    {
        var img = HalfPlane(300, 200, (x, y) => y < 60 + Tan(5) * x);
        Assert.False(new EdgeAngleHMeasurement().Run(img, Ctx(8, 12)).Pass);
    }

    public static IEnumerable<object[]> Measurements() => new[]
    {
        new object[] { new EdgeAngleHMeasurement() },
        new object[] { new EdgeAngleVMeasurement() },
        new object[] { new TiltX100Measurement() },
        new object[] { new SideAngleLMeasurement() },
        new object[] { new SideAngleRMeasurement() },
    };

    [Theory]
    [MemberData(nameof(Measurements))]
    public void NoEdge_Fails(IMeasurement m)
    {
        var allBright = HalfPlane(100, 100, (_, _) => false);
        var r = m.Run(allBright, Ctx());
        Assert.False(r.Pass);
        Assert.Equal("edge not found", r.Text);
    }

    [Theory]
    [MemberData(nameof(Measurements))]
    public void EmptyImage_Fails(IMeasurement m)
    {
        var r = m.Run(new GrayImage(0, 0, Array.Empty<byte>()), Ctx());
        Assert.False(r.Pass);
        Assert.Equal("edge not found", r.Text);
    }
}
