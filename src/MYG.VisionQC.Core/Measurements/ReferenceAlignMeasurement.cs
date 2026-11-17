using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Core.Measurements;

/// <summary>
/// Finds the first dark y (top-down) on columns W/3 and 2W/3 and builds the similarity transform from the
/// taught points (Params RefY1, RefY2, ROI coordinates) to the found points, in image coordinates.
/// Value/Value2 = found y's (ROI coordinates); the transform is returned in <see cref="MeasurementResult.Payload"/>.
/// Pass=false (Text "referans bulunamadı") when a point is not found. Missing RefY params yield the identity transform.
/// </summary>
public sealed class ReferenceAlignMeasurement : IMeasurement
{
    public MeasurementFunction Function => MeasurementFunction.ReferenceAlign;

    public MeasurementResult Run(GrayImage crop, MeasurementContext ctx)
    {
        if (crop.Width == 0 || crop.Height == 0) return DistanceHelper.Fail("empty image");

        int thr = ctx.Roi.Threshold;
        int xL = crop.Width / 3, xR = 2 * crop.Width / 3;
        int yL = DistanceHelper.FirstDarkYTopDown(crop, xL, thr);
        int yR = DistanceHelper.FirstDarkYTopDown(crop, xR, thr);

        var r = new MeasurementResult { Pass = false, Value = yL, Value2 = yR };
        if (yL >= 0) r.Overlay.Add(new OPoint(xL, yL, OverlayColor.Edge));
        if (yR >= 0) r.Overlay.Add(new OPoint(xR, yR, OverlayColor.Edge));
        if (yL < 0 || yR < 0 || xL == xR)
        {
            r.Text = "referans bulunamadı";
            return r;
        }

        double ref1 = DistanceHelper.Param(ctx.Roi, "RefY1", yL);
        double ref2 = DistanceHelper.Param(ctx.Roi, "RefY2", yR);
        double ox = ctx.Roi.X, oy = ctx.Roi.Y;

        r.Payload = SimilarityTransform.FromPointPairs(
            new Pt(ox + xL, oy + ref1), new Pt(ox + xL, oy + yL),
            new Pt(ox + xR, oy + ref2), new Pt(ox + xR, oy + yR));
        r.Pass = true;
        return r;
    }
}
