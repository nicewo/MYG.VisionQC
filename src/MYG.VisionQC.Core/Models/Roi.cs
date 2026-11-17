namespace MYG.VisionQC.Core.Models;

/// <summary>Region of interest with its measurement and pass window (SPEC S2).</summary>
public class Roi
{
    private Dictionary<string, string> _params = new();

    public string Name { get; set; } = string.Empty;
    public int CameraIndex { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public MeasurementFunction Function { get; set; } = MeasurementFunction.DarkCount;

    /// <summary>Pixel class threshold (0-255): dark if gray &lt; Threshold.</summary>
    public int Threshold { get; set; } = 128;

    /// <summary>Pass rule: Min &lt;= Value &lt;= Max.</summary>
    public double Min { get; set; } = 0;
    public double Max { get; set; } = int.MaxValue;

    public bool StopOnFail { get; set; }

    /// <summary>Function-specific parameters. Never null.</summary>
    public Dictionary<string, string> Params
    {
        get => _params;
        set => _params = value ?? new Dictionary<string, string>();
    }
}
