using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;
using Xunit;

namespace MYG.VisionQC.Tests;

public class ReferenceAlignTests
{
    private static GrayImage EdgeImage(int w, int h, Func<int, int> edgeY)
    {
        var px = new byte[w * h];
        Array.Fill(px, (byte)255);
        for (int x = 0; x < w; x++)
            for (int y = Math.Max(0, edgeY(x)); y < h; y++)
                px[y * w + x] = 0;
        return new GrayImage(w, h, px);
    }

    private static MeasurementContext Ctx(Roi roi) =>
        new(roi, new Dictionary<string, MeasurementResult>());

    [Fact]
    public void PureTranslation_MapsCornerByOffset()
    {
        var img = EdgeImage(300, 100, _ => 30); // edge at y=30, taught at 20 → shift +10
        var roi = new Roi
        {
            X = 50, Y = 40, W = 300, H = 100, Function = MeasurementFunction.ReferenceAlign,
            Params = new() { ["RefY1"] = "20", ["RefY2"] = "20" }
        };

        var r = new ReferenceAlignMeasurement().Run(img, Ctx(roi));

        Assert.True(r.Pass);
        Assert.Equal(30, r.Value);
        Assert.Equal(30, r.Value2);
        var t = Assert.IsType<SimilarityTransform>(r.Payload);
        var p = t.Apply(new Pt(120, 200));
        Assert.Equal(120, p.X, 6);
        Assert.Equal(210, p.Y, 6);
        Assert.Equal(1.0, t.Scale, 6);
    }

    [Fact]
    public void NoDarkPixel_Fails()
    {
        var img = new GrayImage(30, 30, Enumerable.Repeat((byte)255, 900).ToArray());
        var r = new ReferenceAlignMeasurement().Run(img, Ctx(new Roi { W = 30, H = 30 }));
        Assert.False(r.Pass);
        Assert.Equal("referans bulunamadı", r.Text);
        Assert.Null(r.Payload);
    }

    [Fact]
    public void Rotation5Deg_TransformedCornerWithin1Px()
    {
        double th = 5 * Math.PI / 180;
        double cos = Math.Cos(th), sin = Math.Sin(th);
        var c = new Pt(400, 300); // rotation centre
        Pt Rot(Pt p) => new(
            c.X + (p.X - c.X) * cos - (p.Y - c.Y) * sin,
            c.Y + (p.X - c.X) * sin + (p.Y - c.Y) * cos);

        var a1 = new Pt(100, 50);
        var a2 = new Pt(300, 50);
        var t = SimilarityTransform.FromPointPairs(a1, Rot(a1), a2, Rot(a2));

        var corner = new Pt(600, 450);
        var expected = Rot(corner);
        var got = t.Apply(corner);
        Assert.InRange(Math.Abs(got.X - expected.X), 0, 1);
        Assert.InRange(Math.Abs(got.Y - expected.Y), 0, 1);
        Assert.Equal(th, t.Rotation, 6);

        var pf = t.Apply(new System.Drawing.PointF(600, 450));
        Assert.InRange(Math.Abs(pf.X - expected.X), 0, 1);
    }

    [Fact]
    public void Rotation5Deg_FromImage_CornerWithin1Px()
    {
        // Tilted edge: y = 40 + tan(5°) * (x - 100); taught flat edge at y=40 on both columns.
        double tan = Math.Tan(5 * Math.PI / 180);
        var img = EdgeImage(300, 120, x => (int)Math.Round(40 + tan * (x - 100)));
        var roi = new Roi
        {
            X = 0, Y = 0, W = 300, H = 120, Function = MeasurementFunction.ReferenceAlign,
            Params = new() { ["RefY1"] = "40", ["RefY2"] = "40" }
        };

        var r = new ReferenceAlignMeasurement().Run(img, Ctx(roi));
        var t = Assert.IsType<SimilarityTransform>(r.Payload);

        // Taught points map onto found points.
        var f1 = t.Apply(new Pt(100, 40));
        var f2 = t.Apply(new Pt(200, 40));
        Assert.InRange(Math.Abs(f1.Y - r.Value), 0, 1e-6);
        Assert.InRange(Math.Abs(f2.Y - r.Value2!.Value), 0, 1e-6);
        Assert.InRange(Math.Abs(t.Rotation - 5 * Math.PI / 180), 0, 0.01);
    }
}
