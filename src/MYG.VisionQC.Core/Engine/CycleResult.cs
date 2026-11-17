using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Core.Engine;

/// <summary>Result of one ROI inside a cycle.</summary>
public sealed record RoiOutcome(Roi Roi, MeasurementResult Result, long ElapsedMs);

/// <summary>Result of a whole inspection cycle.</summary>
public sealed class CycleResult
{
    public DateTime Timestamp { get; init; }
    public string RecipeName { get; init; } = string.Empty;
    public List<RoiOutcome> Outcomes { get; init; } = new();

    /// <summary>True when the cycle ran to the end (not aborted by Reset / camera failure).</summary>
    public bool Completed { get; init; }

    public bool AllPassed => Completed && Outcomes.All(o => o.Result.Pass);

    public IEnumerable<RoiOutcome> Failed => Outcomes.Where(o => !o.Result.Pass);
}
