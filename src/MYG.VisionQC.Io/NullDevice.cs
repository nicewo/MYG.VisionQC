using MYG.VisionQC.Core.Io;

namespace MYG.VisionQC.Io;

/// <summary>
/// Placeholder used when no output device is enabled. Always "connected", writes nothing, raises no events.
/// </summary>
public sealed class NullDevice : IOutputDevice
{
    public string Name => "None";

    public bool IsConnected => true;

    // Never raised: there is no input source.
    public event EventHandler? StartPressed { add { } remove { } }
    public event EventHandler? ResetPressed { add { } remove { } }

    public Task<bool> ConnectAsync() => Task.FromResult(true);

    public Task WriteAsync(Outputs o) => Task.CompletedTask;
}
