using MYG.VisionQC.Core.Camera;
using MYG.VisionQC.Core.Imaging;

namespace MYG.VisionQC.Camera;

/// <summary>
/// Wraps a camera so that a still image (operator "Test image") replaces the live grab while one is set.
/// The provider is queried on every call, so switching back to live needs no new source.
/// </summary>
public sealed class StillImageCameraSource : ICameraSource
{
    private readonly ICameraSource _inner;
    private readonly Func<GrayImage?> _stillImage;

    public StillImageCameraSource(ICameraSource inner, Func<GrayImage?> stillImage)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _stillImage = stillImage ?? throw new ArgumentNullException(nameof(stillImage));
    }

    public int Index => _inner.Index;

    public bool IsRunning => _stillImage() is not null || _inner.IsRunning;

    /// <summary>Does not open the real camera while a still image is set (works without a camera).</summary>
    public Task StartAsync() => _stillImage() is null ? _inner.StartAsync() : Task.CompletedTask;

    public Task StopAsync() => _inner.StopAsync();

    public Task<GrayImage> GrabFreshAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return _stillImage() is { } still ? Task.FromResult(still) : _inner.GrabFreshAsync(ct);
    }

    public event EventHandler<GrayImage> FrameArrived
    {
        add => _inner.FrameArrived += value;
        remove => _inner.FrameArrived -= value;
    }
}
