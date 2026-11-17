using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Core.Measurements;

/// <summary>Input context for a measurement: the ROI being measured and results of earlier ROIs in the same run.</summary>
public sealed record MeasurementContext(Roi Roi, IReadOnlyDictionary<string, MeasurementResult> Previous);
