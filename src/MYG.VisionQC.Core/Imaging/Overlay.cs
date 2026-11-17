namespace MYG.VisionQC.Core.Imaging;

/// <summary>Semantic overlay color; the UI maps these to theme brushes.</summary>
public enum OverlayColor
{
    Ok,
    Nok,
    Info,
    Edge
}

/// <summary>Line primitive in ROI pixel space.</summary>
public sealed record OLine(int X1, int Y1, int X2, int Y2, OverlayColor Color);

/// <summary>Point primitive in ROI pixel space.</summary>
public sealed record OPoint(int X, int Y, OverlayColor Color);

/// <summary>Text primitive in ROI pixel space.</summary>
public sealed record OText(int X, int Y, string Text, OverlayColor Color);
