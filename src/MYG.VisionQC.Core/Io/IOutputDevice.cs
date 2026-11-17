namespace MYG.VisionQC.Core.Io;

/// <summary>
/// An external output/input device (UART, S7 PLC, or null).
/// Implementations must not throw from <see cref="WriteAsync"/> on link loss; they report it via <see cref="IsConnected"/>.
/// </summary>
public interface IOutputDevice
{
    string Name { get; }

    bool IsConnected { get; }

    /// <summary>Attempts to (re)open the link. Returns true when connected.</summary>
    Task<bool> ConnectAsync();

    /// <summary>Writes the output state. No-op when not connected.</summary>
    Task WriteAsync(Outputs o);

    /// <summary>Raised on the operator start trigger (input edge).</summary>
    event EventHandler? StartPressed;

    /// <summary>Raised on the operator reset trigger (input edge).</summary>
    event EventHandler? ResetPressed;
}
