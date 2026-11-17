using MYG.VisionQC.Core.Camera;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Camera;

/// <summary>Owns the camera sources of the active recipe.</summary>
public sealed class CameraManager : IDisposable
{
    private readonly Dictionary<int, ICameraSource> _sources = new();

    public CameraManager(Recipe recipe, CameraMode mode, string demoFolder = "demo")
    {
        ArgumentNullException.ThrowIfNull(recipe);
        foreach (var cfg in recipe.Cameras)
        {
            ICameraSource src = mode == CameraMode.Demo
                ? new DemoCameraSource(cfg, demoFolder)
                : new OpenCvCameraSource(cfg);
            _sources[cfg.Index] = src;
        }
    }

    public IReadOnlyCollection<ICameraSource> Sources => _sources.Values;

    /// <summary>Returns the source with the given camera index, or null if the recipe has none.</summary>
    public ICameraSource? Get(int index) => _sources.TryGetValue(index, out var s) ? s : null;

    public async Task StartAllAsync()
    {
        foreach (var s in _sources.Values)
            await s.StartAsync().ConfigureAwait(false);
    }

    public async Task StopAllAsync()
    {
        foreach (var s in _sources.Values)
            await s.StopAsync().ConfigureAwait(false);
    }

    public void Dispose()
    {
        foreach (var s in _sources.Values)
            (s as IDisposable)?.Dispose();
        _sources.Clear();
    }
}
