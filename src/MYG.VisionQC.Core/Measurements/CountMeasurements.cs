using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Core.Measurements;

/// <summary>Shared helpers for count/edge measurements. Bright = not dark (gray >= threshold).</summary>
internal static class CountHelper
{
    public static MeasurementResult Finish(MeasurementResult r, MeasurementContext ctx) =>
        r.Evaluate(ctx.Roi.Min, ctx.Roi.Max);

    public static int CountClass(GrayImage img, int thr, bool dark)
    {
        int n = 0;
        foreach (byte p in img.Pixels)
            if ((p < thr) == dark) n++;
        return n;
    }
}

/// <summary>Number of dark pixels (gray &lt; Threshold).</summary>
public sealed class DarkCountMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.DarkCount;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        var r = new MeasurementResult { Value = CountHelper.CountClass(crop, ctx.Roi.Threshold, dark: true) };
        return CountHelper.Finish(r, ctx);
    }
}

/// <summary>Number of bright pixels (gray &gt;= Threshold).</summary>
public sealed class BrightCountMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.BrightCount;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        var r = new MeasurementResult { Value = CountHelper.CountClass(crop, ctx.Roi.Threshold, dark: false) };
        return CountHelper.Finish(r, ctx);
    }
}

/// <summary>Counts pixels with R &gt; Threshold and R &gt; G+30 and R &gt; B+30. Requires the Rgb buffer; 0 without it.</summary>
public sealed class RedCountMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.RedCount;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        var r = new MeasurementResult();
        var rgb = crop.Rgb;
        if (rgb is null)
        {
            r.Text = "no color data";
            return CountHelper.Finish(r, ctx);
        }

        int thr = ctx.Roi.Threshold;
        int n = 0;
        for (int i = 0, p = 0; i < crop.Pixels.Length; i++, p += 3)
        {
            int red = rgb[p], g = rgb[p + 1], b = rgb[p + 2];
            if (red > thr && red > g + 30 && red > b + 30) n++;
        }

        r.Value = n;
        return CountHelper.Finish(r, ctx);
    }
}

/// <summary>Longest horizontal run of consecutive bright pixels over all rows.</summary>
public sealed class MaxBrightRunMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.MaxBrightRun;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        int thr = ctx.Roi.Threshold;
        int best = 0, bestRow = 0, bestEnd = -1;

        for (int y = 0; y < crop.Height; y++)
        {
            int run = 0;
            for (int x = 0; x < crop.Width; x++)
            {
                if (!crop.IsDark(x, y, thr))
                {
                    run++;
                    if (run > best) { best = run; bestRow = y; bestEnd = x; }
                }
                else run = 0;
            }
        }

        var r = new MeasurementResult { Value = best };
        if (best > 0)
        {
            int start = bestEnd - best + 1;
            r.Overlay.Add(new OLine(start, bestRow, bestEnd, bestRow, OverlayColor.Info));
            r.Overlay.Add(new OPoint(bestEnd, bestRow, OverlayColor.Edge));
        }
        return CountHelper.Finish(r, ctx);
    }
}

/// <summary>On the middle row: length of the run from x=0 while the pixel class equals the class at x=0.</summary>
public sealed class LeftEdgeRunMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.LeftEdgeRun;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        var r = new MeasurementResult();
        if (crop.Width == 0 || crop.Height == 0)
            return CountHelper.Finish(r, ctx);

        int thr = ctx.Roi.Threshold;
        int y = crop.Height / 2;
        bool cls = crop.IsDark(0, y, thr);
        int run = 1;
        while (run < crop.Width && crop.IsDark(run, y, thr) == cls) run++;

        r.Value = run;
        r.Overlay.Add(new OLine(0, y, crop.Width - 1, y, OverlayColor.Info));
        r.Overlay.Add(new OPoint(run < crop.Width ? run : crop.Width - 1, y, OverlayColor.Edge));
        return CountHelper.Finish(r, ctx);
    }
}

/// <summary>On the middle column: length of the run from y=0 while the pixel class equals the class at y=0.</summary>
public sealed class TopEdgeRunMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.TopEdgeRun;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        var r = new MeasurementResult();
        if (crop.Width == 0 || crop.Height == 0)
            return CountHelper.Finish(r, ctx);

        int thr = ctx.Roi.Threshold;
        int x = crop.Width / 2;
        bool cls = crop.IsDark(x, 0, thr);
        int run = 1;
        while (run < crop.Height && crop.IsDark(x, run, thr) == cls) run++;

        r.Value = run;
        r.Overlay.Add(new OLine(x, 0, x, crop.Height - 1, OverlayColor.Info));
        r.Overlay.Add(new OPoint(x, run < crop.Height ? run : crop.Height - 1, OverlayColor.Edge));
        return CountHelper.Finish(r, ctx);
    }
}
