using MYG.VisionQC.Core.Imaging;

namespace MYG.VisionQC.Core.Camera;

/// <summary>A camera (real or demo) delivering <see cref="GrayImage"/> frames.</summary>
public interface ICameraSource
{
    int Index { get; }
    bool IsRunning { get; }

    Task StartAsync();
    Task StopAsync();

    /// <summary>Waits for the next frame captured after the call. Throws <see cref="TimeoutException"/> after 2 s.</summary>
    Task<GrayImage> GrabFreshAsync(CancellationToken ct);

    event EventHandler<GrayImage> FrameArrived;
}
