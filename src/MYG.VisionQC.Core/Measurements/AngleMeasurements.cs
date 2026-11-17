using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Core.Measurements;

/// <summary>Shared edge-scan helpers for the angle measurements.</summary>
internal static class AngleHelper
{
    public const string NotFound = "edge not found";

    public static MeasurementResult Fail(MeasurementContext ctx)
    {
        var r = new MeasurementResult { Pass = false, Text = NotFound };
        return r;
    }

    /// <summary>First y (top-down) on column x where a dark pixel is followed by a bright one; returns the bright y, or -1.</summary>
    public static int FirstDarkToBrightY(GrayImage img, int x, int thr)
    {
        for (int y = 1; y < img.Height; y++)
            if (img.IsDark(x, y - 1, thr) && !img.IsDark(x, y, thr)) return y;
        return -1;
    }

    /// <summary>First x (left→right) on row y where a dark pixel is followed by a bright one; returns the bright x, or -1.</summary>
    public static int FirstDarkToBrightX(GrayImage img, int y, int thr)
    {
        for (int x = 1; x < img.Width; x++)
            if (img.IsDark(x - 1, y, thr) && !img.IsDark(x, y, thr)) return x;
        return -1;
    }

    /// <summary>x of the last bright pixel before the first dark pixel scanning from the left; -1 if the row starts dark or has no dark pixel.</summary>
    public static int LastBrightBeforeDark(GrayImage img, int y, int thr)
    {
        for (int x = 0; x < img.Width; x++)
            if (img.IsDark(x, y, thr)) return x > 0 ? x - 1 : -1;
        return -1;
    }

    /// <summary>First dark x scanning from the left; -1 if none.</summary>
    public static int FirstDarkFromLeft(GrayImage img, int y, int thr)
    {
        for (int x = 0; x < img.Width; x++)
            if (img.IsDark(x, y, thr)) return x;
        return -1;
    }

    /// <summary>First dark x scanning from the right; -1 if none.</summary>
    public static int FirstDarkFromRight(GrayImage img, int y, int thr)
    {
        for (int x = img.Width - 1; x >= 0; x--)
            if (img.IsDark(x, y, thr)) return x;
        return -1;
    }

    public static MeasurementResult WithLine(MeasurementResult r, int x1, int y1, int x2, int y2)
    {
        r.Overlay.Add(new OLine(x1, y1, x2, y2, OverlayColor.Info));
        r.Overlay.Add(new OPoint(x1, y1, OverlayColor.Edge));
        r.Overlay.Add(new OPoint(x2, y2, OverlayColor.Edge));
        return r;
    }

    public static MeasurementResult Done(MeasurementResult r, MeasurementContext ctx) =>
        r.Evaluate(ctx.Roi.Min, ctx.Roi.Max);
}

/// <summary>Edge angle from horizontal: columns xL=10 and xR=W-10, first dark→bright y (top-down).</summary>
public sealed class EdgeAngleHMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.EdgeAngleH;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        int xL = 10, xR = crop.Width - 10;
        if (xR <= xL) return AngleHelper.Fail(ctx);

        int thr = ctx.Roi.Threshold;
        int yL = AngleHelper.FirstDarkToBrightY(crop, xL, thr);
        int yR = AngleHelper.FirstDarkToBrightY(crop, xR, thr);
        if (yL < 0 || yR < 0) return AngleHelper.Fail(ctx);

        var r = new MeasurementResult
        {
            Value = (int)Math.Round(Math.Atan((double)Math.Abs(yR - yL) / (xR - xL)) * 180.0 / Math.PI)
        };
        AngleHelper.WithLine(r, xL, yL, xR, yR);
        return AngleHelper.Done(r, ctx);
    }
}

/// <summary>Edge angle from vertical: rows yT=10 and yB=H-10, first dark→bright x (left→right).</summary>
public sealed class EdgeAngleVMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.EdgeAngleV;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        int yT = 10, yB = crop.Height - 10;
        if (yB <= yT) return AngleHelper.Fail(ctx);

        int thr = ctx.Roi.Threshold;
        int xT = AngleHelper.FirstDarkToBrightX(crop, yT, thr);
        int xB = AngleHelper.FirstDarkToBrightX(crop, yB, thr);
        if (xT < 0 || xB < 0) return AngleHelper.Fail(ctx);

        var r = new MeasurementResult
        {
            Value = (int)Math.Round(Math.Atan((double)Math.Abs(xB - xT) / (yB - yT)) * 180.0 / Math.PI)
        };
        AngleHelper.WithLine(r, xT, yT, xB, yB);
        return AngleHelper.Done(r, ctx);
    }
}

/// <summary>Tilt in 1/100 degree: rows H/3 and 2H/3, x of last bright pixel before the first dark from the left.</summary>
public sealed class TiltX100Measurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.TiltX100;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        int y1 = crop.Height / 3, y2 = 2 * crop.Height / 3;
        int dy = crop.Height / 3;
        if (dy <= 0) return AngleHelper.Fail(ctx);

        int thr = ctx.Roi.Threshold;
        int x1 = AngleHelper.LastBrightBeforeDark(crop, y1, thr);
        int x2 = AngleHelper.LastBrightBeforeDark(crop, y2, thr);
        if (x1 < 0 || x2 < 0) return AngleHelper.Fail(ctx);

        double dx = x2 - x1;
        double hyp = Math.Sqrt(dx * dx + (double)dy * dy);
        var r = new MeasurementResult
        {
            Value = Math.Abs((int)Math.Round(Math.Asin(dx / hyp) * 180.0 / Math.PI * 100.0))
        };
        AngleHelper.WithLine(r, x1, y1, x2, y2);
        return AngleHelper.Done(r, ctx);
    }
}

/// <summary>Base for SideAngleL/R: rows H/4 and 3H/4, dy=H/2; 90 = vertical edge.</summary>
public abstract class SideAngleMeasurement : IMeasurement
{
    public abstract MeasurementFunction Function { get; }

    protected abstract int Scan(GrayImage img, int y, int thr);

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        int y1 = crop.Height / 4, y2 = 3 * crop.Height / 4;
        int dy = crop.Height / 2;
        if (dy <= 0) return AngleHelper.Fail(ctx);

        int thr = ctx.Roi.Threshold;
        int x1 = Scan(crop, y1, thr);
        int x2 = Scan(crop, y2, thr);
        if (x1 < 0 || x2 < 0) return AngleHelper.Fail(ctx);

        double dx = x2 - x1;
        double hyp = Math.Sqrt(dx * dx + (double)dy * dy);
        var r = new MeasurementResult
        {
            Value = (int)Math.Round(Math.Asin(dy / hyp) * 180.0 / Math.PI)
        };
        AngleHelper.WithLine(r, x1, y1, x2, y2);
        return AngleHelper.Done(r, ctx);
    }
}

/// <summary>Side angle, left part: first dark x scanning from the right.</summary>
public sealed class SideAngleLMeasurement : SideAngleMeasurement
{
    public override MeasurementFunction Function => MeasurementFunction.SideAngleL;
    protected override int Scan(GrayImage img, int y, int thr) => AngleHelper.FirstDarkFromRight(img, y, thr);
}

/// <summary>Side angle, right part: first dark x scanning from the left.</summary>
public sealed class SideAngleRMeasurement : SideAngleMeasurement
{
    public override MeasurementFunction Function => MeasurementFunction.SideAngleR;
    protected override int Scan(GrayImage img, int y, int thr) => AngleHelper.FirstDarkFromLeft(img, y, thr);
}
