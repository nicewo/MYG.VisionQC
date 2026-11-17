using System.Globalization;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Core.Measurements;

/// <summary>Shared helpers for the distance measurements.</summary>
internal static class DistanceHelper
{
    public static MeasurementResult Fail(string text) => new() { Pass = false, Text = text };

    /// <summary>Parses a ROI parameter with the invariant culture; returns <paramref name="def"/> when missing or invalid.</summary>
    public static double Param(Roi roi, string key, double def)
    {
        if (roi.Params.TryGetValue(key, out var s) &&
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) &&
            double.IsFinite(v))
            return v;
        return def;
    }

    public static MeasurementResult Done(MeasurementResult r, MeasurementContext ctx) =>
        r.Evaluate(ctx.Roi.Min, ctx.Roi.Max);

    /// <summary>First dark y scanning top-down on column x; -1 if none.</summary>
    public static int FirstDarkYTopDown(GrayImage img, int x, int thr)
    {
        for (int y = 0; y < img.Height; y++)
            if (img.IsDark(x, y, thr)) return y;
        return -1;
    }

    /// <summary>First dark y scanning bottom-up on column x; -1 if none.</summary>
    public static int FirstDarkYBottomUp(GrayImage img, int x, int thr)
    {
        for (int y = img.Height - 1; y >= 0; y--)
            if (img.IsDark(x, y, thr)) return y;
        return -1;
    }
}

/// <summary>Base for GapRunL/R: first dark y on the edge column, then bright run length from that side on row y+5.</summary>
public abstract class GapRunMeasurement : IMeasurement
{
    private const int RowOffset = 5;

    public abstract MeasurementFunction Function { get; }

    /// <summary>True when scanning starts at the right side (GapRunL).</summary>
    protected abstract bool FromRight { get; }

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        if (crop.Width == 0 || crop.Height == 0) return DistanceHelper.Fail("empty image");

        int thr = ctx.Roi.Threshold;
        int edgeX = FromRight ? crop.Width - 1 : 0;
        int y = DistanceHelper.FirstDarkYTopDown(crop, edgeX, thr);
        if (y < 0) return DistanceHelper.Fail("edge not found");

        int row = y + RowOffset;
        if (row >= crop.Height) return DistanceHelper.Fail("edge not found");

        int count = 0;
        if (FromRight)
        {
            for (int x = crop.Width - 1; x >= 0 && !crop.IsDark(x, row, thr); x--) count++;
        }
        else
        {
            for (int x = 0; x < crop.Width && !crop.IsDark(x, row, thr); x++) count++;
        }

        var r = new MeasurementResult { Value = count };
        int endX = FromRight ? crop.Width - 1 - count : count;
        r.Overlay.Add(new OLine(edgeX, row, Math.Clamp(endX, 0, crop.Width - 1), row, OverlayColor.Info));
        r.Overlay.Add(new OPoint(edgeX, y, OverlayColor.Edge));
        return DistanceHelper.Done(r, ctx);
    }
}

/// <summary>Gap run measured from the right side.</summary>
public sealed class GapRunLMeasurement : GapRunMeasurement
{
    public override MeasurementFunction Function => MeasurementFunction.GapRunL;
    protected override bool FromRight => true;
}

/// <summary>Gap run measured from the left side.</summary>
public sealed class GapRunRMeasurement : GapRunMeasurement
{
    public override MeasurementFunction Function => MeasurementFunction.GapRunR;
    protected override bool FromRight => false;
}

/// <summary>Vertical gap in mm: Value = RefMm - (minBrightPerColumn - OffsetPx) / PxPerMm.</summary>
public sealed class VerticalGapMmMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.VerticalGapMm;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        if (crop.Width == 0 || crop.Height == 0) return DistanceHelper.Fail("empty image");

        double refMm = DistanceHelper.Param(ctx.Roi, "RefMm", 198);
        double offsetPx = DistanceHelper.Param(ctx.Roi, "OffsetPx", 32);
        double pxPerMm = DistanceHelper.Param(ctx.Roi, "PxPerMm", 4.41);
        if (pxPerMm <= 0) pxPerMm = 4.41;

        int thr = ctx.Roi.Threshold;
        int min = int.MaxValue, minX = 0;
        for (int x = 0; x < crop.Width; x++)
        {
            int c = 0;
            for (int y = 0; y < crop.Height; y++)
                if (!crop.IsDark(x, y, thr)) c++;
            if (c < min) { min = c; minX = x; }
        }

        var r = new MeasurementResult
        {
            Value = (int)Math.Round(refMm - (min - offsetPx) / pxPerMm)
        };
        r.Overlay.Add(new OLine(minX, crop.Height - min, minX, crop.Height - 1, OverlayColor.Info));
        r.Overlay.Add(new OPoint(minX, crop.Height - min, OverlayColor.Edge));
        return DistanceHelper.Done(r, ctx);
    }
}

/// <summary>
/// Notch length in µm from the left/right arm start rows.
/// Part edges: from the centre outward on the first 15 rows, the first bright pixel followed by 30 bright px outside.
/// yL: first row (from y=10) where the 14 px just inside the left edge are all bright.
/// yR: first row (from y=10) where the 14 px just outside the right edge are all dark.
/// </summary>
public sealed class NotchLengthMeasurement : IMeasurement
{
    private const int EdgeRows = 15;
    private const int EdgeConfirm = 30;
    private const int StartRow = 10;
    private const int Probe = 14;

    public MeasurementFunction Function => MeasurementFunction.NotchLength;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        const string notFound = "edge not found";
        if (crop.Width == 0 || crop.Height == 0) return DistanceHelper.Fail("empty image");

        int thr = ctx.Roi.Threshold;
        double baseMm = DistanceHelper.Param(ctx.Roi, "Base", 0);
        double umPerPx = DistanceHelper.Param(ctx.Roi, "UmPerPx", 78);

        int cx = crop.Width / 2;
        int left = -1, right = -1;
        for (int y = 0; y < Math.Min(EdgeRows, crop.Height) && (left < 0 || right < 0); y++)
        {
            if (left < 0) left = FindEdge(crop, y, cx, -1, thr);
            if (right < 0) right = FindEdge(crop, y, cx, +1, thr);
        }
        if (left < 0 || right < 0) return DistanceHelper.Fail(notFound);

        int yL = -1, yR = -1;
        for (int y = StartRow; y < crop.Height && (yL < 0 || yR < 0); y++)
        {
            if (yL < 0 && AllClass(crop, y, left + 1, left + Probe, thr, dark: false)) yL = y;
            if (yR < 0 && AllClass(crop, y, right, right + Probe - 1, thr, dark: true)) yR = y;
        }
        if (yL < 0 || yR < 0) return DistanceHelper.Fail(notFound);

        double um = baseMm * 1000.0 - (yL - yR) * umPerPx;
        var r = new MeasurementResult
        {
            Value = (int)Math.Round(um),
            Text = (um / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " mm"
        };
        r.Overlay.Add(new OLine(left, yL, left + Probe, yL, OverlayColor.Info));
        r.Overlay.Add(new OLine(right, yR, right + Probe - 1, yR, OverlayColor.Info));
        r.Overlay.Add(new OPoint(left, yL, OverlayColor.Edge));
        r.Overlay.Add(new OPoint(right, yR, OverlayColor.Edge));
        return DistanceHelper.Done(r, ctx);
    }

    /// <summary>
    /// Scans from <paramref name="cx"/> in direction <paramref name="dir"/> for the first bright pixel that is
    /// followed outward by <see cref="EdgeConfirm"/> consecutive bright pixels (itself included). Returns its x or -1.
    /// </summary>
    private static int FindEdge(GrayImage img, int y, int cx, int dir, int thr)
    {
        int run = 0, start = -1;
        for (int x = cx; x >= 0 && x < img.Width; x += dir)
        {
            if (img.IsDark(x, y, thr)) { run = 0; start = -1; continue; }
            if (run == 0) start = x;
            if (++run >= EdgeConfirm) return start;
        }
        return -1;
    }

    private static bool AllClass(GrayImage img, int y, int x0, int x1, int thr, bool dark)
    {
        if (x0 < 0 || x1 >= img.Width) return false;
        for (int x = x0; x <= x1; x++)
            if (img.IsDark(x, y, thr) != dark) return false;
        return true;
    }
}

/// <summary>Helper: first dark y (bottom-up) on columns W/3 and 2W/3. Always passes; -1 when no dark pixel is found.</summary>
public sealed class BottomProbeMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.BottomProbe;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        var r = new MeasurementResult { Pass = true, Value = -1, Value2 = -1 };
        if (crop.Width == 0 || crop.Height == 0) { r.Text = "empty image"; return r; }

        int thr = ctx.Roi.Threshold;
        int xL = crop.Width / 3, xR = 2 * crop.Width / 3;
        int yL = DistanceHelper.FirstDarkYBottomUp(crop, xL, thr);
        int yR = DistanceHelper.FirstDarkYBottomUp(crop, xR, thr);
        r.Value = yL;
        r.Value2 = yR;
        if (yL < 0 || yR < 0) r.Text = "edge not found";
        if (yL >= 0) r.Overlay.Add(new OPoint(xL, yL, OverlayColor.Edge));
        if (yR >= 0) r.Overlay.Add(new OPoint(xR, yR, OverlayColor.Edge));
        return r;
    }
}

/// <summary>Value = |A.Value - B.Value| where A and B are names of ROIs measured earlier in the cycle.</summary>
public sealed class DifferenceMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.Difference;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        ctx.Roi.Params.TryGetValue("A", out var a);
        ctx.Roi.Params.TryGetValue("B", out var b);
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
            return DistanceHelper.Fail("missing parameter A/B");

        if (!ctx.Previous.TryGetValue(a, out var ra))
            return DistanceHelper.Fail($"ROI not measured: {a}");
        if (!ctx.Previous.TryGetValue(b, out var rb))
            return DistanceHelper.Fail($"ROI not measured: {b}");

        var r = new MeasurementResult { Value = Math.Abs(ra.Value - rb.Value) };
        return DistanceHelper.Done(r, ctx);
    }
}
