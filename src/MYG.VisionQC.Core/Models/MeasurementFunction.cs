namespace MYG.VisionQC.Core.Models;

/// <summary>Measurement functions available to a ROI. Order matches SPEC S4.</summary>
public enum MeasurementFunction
{
    DarkCount,
    BrightCount,
    RedCount,
    MaxBrightRun,
    LeftEdgeRun,
    TopEdgeRun,
    EdgeAngleH,
    EdgeAngleV,
    TiltX100,
    SideAngleL,
    SideAngleR,
    GapRunL,
    GapRunR,
    VerticalGapMm,
    NotchLength,
    BottomProbe,
    Difference,
    ReferenceAlign,
    Qr,
    ExternalQr,
    ButtonWait
}
