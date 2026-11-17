using System.Drawing;

namespace MYG.VisionQC.Core.Imaging;

/// <summary>2D point with double precision.</summary>
public readonly record struct Pt(double X, double Y);

/// <summary>
/// Similarity transform (rotation + uniform scale + translation):
/// x' = A*x - B*y + Tx, y' = B*x + A*y + Ty, where A = s*cos(θ), B = s*sin(θ).
/// </summary>
public sealed class SimilarityTransform
{
    public SimilarityTransform(double a, double b, double tx, double ty)
    {
        A = a; B = b; Tx = tx; Ty = ty;
    }

    public double A { get; }
    public double B { get; }
    public double Tx { get; }
    public double Ty { get; }

    public static SimilarityTransform Identity { get; } = new(1, 0, 0, 0);

    /// <summary>Uniform scale factor.</summary>
    public double Scale => Math.Sqrt(A * A + B * B);

    /// <summary>Rotation angle in radians.</summary>
    public double Rotation => Math.Atan2(B, A);

    /// <summary>
    /// Transform that maps a1→b1 and a2→b2. Throws <see cref="ArgumentException"/> when a1 and a2 coincide.
    /// </summary>
    public static SimilarityTransform FromPointPairs(Pt a1, Pt b1, Pt a2, Pt b2)
    {
        double dax = a2.X - a1.X, day = a2.Y - a1.Y;
        double dbx = b2.X - b1.X, dby = b2.Y - b1.Y;
        double den = dax * dax + day * day;
        if (den <= 0) throw new ArgumentException("Source points must be distinct.", nameof(a2));

        // (dbx + i*dby) / (dax + i*day) = A + i*B
        double a = (dbx * dax + dby * day) / den;
        double b = (dby * dax - dbx * day) / den;
        double tx = b1.X - (a * a1.X - b * a1.Y);
        double ty = b1.Y - (b * a1.X + a * a1.Y);
        return new SimilarityTransform(a, b, tx, ty);
    }

    public Pt Apply(Pt p) => new(A * p.X - B * p.Y + Tx, B * p.X + A * p.Y + Ty);

    public PointF Apply(PointF p)
    {
        var r = Apply(new Pt(p.X, p.Y));
        return new PointF((float)r.X, (float)r.Y);
    }
}
