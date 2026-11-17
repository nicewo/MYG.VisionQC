namespace MYG.VisionQC.Core.Engine;

/// <summary>Operator inputs that do not come from the output device: keyboard, logo click, keyboard-wedge scanner.</summary>
public interface IExternalInput
{
    event EventHandler? StartRequested;
    event EventHandler? ResetRequested;

    /// <summary>
    /// Waits for one scanner line. Returns null on timeout. Throws <see cref="OperationCanceledException"/> on cancel.
    /// </summary>
    Task<string?> ReadScannerLineAsync(TimeSpan timeout, CancellationToken ct);
}
