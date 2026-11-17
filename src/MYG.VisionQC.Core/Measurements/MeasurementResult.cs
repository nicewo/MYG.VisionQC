namespace MYG.VisionQC.Core.Measurements;

/// <summary>Output of a single measurement run on one ROI.</summary>
public sealed class MeasurementResult
{
    /// <summary>Primary measured value.</summary>
    public int Value { get; set; }

    /// <summary>Optional secondary value (e.g. right side of a two-sided measurement).</summary>
    public int? Value2 { get; set; }

    /// <summary>Pass/fail verdict. Set by <see cref="Evaluate"/> or by the measurement itself.</summary>
    public bool Pass { get; set; }

    /// <summary>Optional human-readable detail.</summary>
    public string? Text { get; set; }

    /// <summary>Optional function-specific payload (e.g. a SimilarityTransform from ReferenceAlign).</summary>
    public object? Payload { get; set; }

    /// <summary>Overlay primitives (OLine, OPoint, OText) in ROI coordinates.</summary>
    public List<object> Overlay { get; set; } = new();

    /// <summary>Sets <see cref="Pass"/> to true when min &lt;= Value &lt;= max. Returns this for chaining.</summary>
    public MeasurementResult Evaluate(double min, double max)
    {
        Pass = Value >= min && Value <= max;
        return this;
    }
}
