namespace MYG.VisionQC.Core.Models;

/// <summary>Camera configuration inside a recipe.</summary>
public class CameraConfig
{
    public int Index { get; set; }
    public int Width { get; set; } = 640;
    public int Height { get; set; } = 480;

    /// <summary>Exposure value for the camera driver; null = driver default.</summary>
    public int? Exposure { get; set; }
}

/// <summary>Product recipe, stored as recipes/&lt;name&gt;.json (SPEC S2).</summary>
public class Recipe
{
    private List<CameraConfig> _cameras = new();
    private List<Roi> _rois = new();

    public string Name { get; set; } = string.Empty;

    public List<CameraConfig> Cameras
    {
        get => _cameras;
        set => _cameras = value ?? new List<CameraConfig>();
    }

    public List<Roi> Rois
    {
        get => _rois;
        set => _rois = value ?? new List<Roi>();
    }
}
