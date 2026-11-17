using System.Diagnostics;
using System.Text;
using System.Threading.Channels;
using System.Windows.Input;
using System.Windows.Threading;
using MYG.VisionQC.Core.Engine;

namespace MYG.VisionQC.App.Services;

/// <summary>
/// Operator input for the operator screen.
/// <list type="bullet">
/// <item>Keyboard-wedge scanner: a burst of characters whose gaps are below <see cref="BurstGap"/>,
/// terminated by Enter, is delivered as one scanner line (<see cref="IExternalInput.ReadScannerLineAsync"/>).</item>
/// <item>Space = start, R = reset. A lone Space/R that is not followed by more characters within
/// <see cref="BurstGap"/> is an operator key; otherwise it is part of the scanned line.</item>
/// </list>
/// Feed it from the window: <see cref="HandleText"/> for text input, <see cref="HandleEnter"/> for Enter.
/// All calls must come from the UI thread.
/// </summary>
public sealed class KeyboardScannerInput : IExternalInput
{
    /// <summary>Maximum gap between two keystrokes of one scanner burst.</summary>
    public static readonly TimeSpan BurstGap = TimeSpan.FromMilliseconds(50);

    private const int MaxLineLength = 256;

    private readonly Channel<string> _lines = Channel.CreateUnbounded<string>();
    private readonly StringBuilder _line = new();
    private readonly DispatcherTimer _operatorKeyTimer;
    private char? _pendingOperatorKey;
    private long _lastCharTimestamp;

    public KeyboardScannerInput()
    {
        _operatorKeyTimer = new DispatcherTimer { Interval = BurstGap };
        _operatorKeyTimer.Tick += (_, _) =>
        {
            _operatorKeyTimer.Stop();
            FlushPendingOperatorKey();
        };
    }

    public event EventHandler? StartRequested;

    public event EventHandler? ResetRequested;

    /// <summary>Requests a cycle start (Space key, logo click).</summary>
    public void RequestStart() => StartRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Requests a reset (R key).</summary>
    public void RequestReset() => ResetRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Handles one text character from the keyboard. Control characters are ignored.</summary>
    public void HandleText(char c)
    {
        if (char.IsControl(c))
            return;

        long now = Stopwatch.GetTimestamp();
        bool stale = _line.Length > 0 && Stopwatch.GetElapsedTime(_lastCharTimestamp, now) >= BurstGap;
        if (stale)
            _line.Clear();

        _operatorKeyTimer.Stop();
        if (_pendingOperatorKey is { } pending)
        {
            // The pending operator key was followed by another character within the burst window: it is scanner data.
            _pendingOperatorKey = null;
            _line.Append(pending);
        }

        _lastCharTimestamp = now;

        if ((c is ' ' or 'r' or 'R') && _line.Length == 0)
        {
            _pendingOperatorKey = c;
            _operatorKeyTimer.Start();
            return;
        }

        if (_line.Length < MaxLineLength)
            _line.Append(c);
    }

    /// <summary>
    /// Handles Enter. Completes the scanner line when it belongs to a fast burst; returns true when a line was produced.
    /// </summary>
    public bool HandleEnter()
    {
        long now = Stopwatch.GetTimestamp();
        _operatorKeyTimer.Stop();

        if (_pendingOperatorKey is { } pending)
        {
            _pendingOperatorKey = null;
            _line.Append(pending);
        }

        bool stale = _line.Length > 0 && Stopwatch.GetElapsedTime(_lastCharTimestamp, now) >= BurstGap;
        if (_line.Length == 0 || stale)
        {
            _line.Clear();
            return false;
        }

        _lines.Writer.TryWrite(_line.ToString());
        _line.Clear();
        return true;
    }

    /// <inheritdoc/>
    public async Task<string?> ReadScannerLineAsync(TimeSpan timeout, CancellationToken ct)
    {
        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
        try
        {
            return await _lines.Reader.ReadAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null; // timeout
        }
    }

    private void FlushPendingOperatorKey()
    {
        if (_pendingOperatorKey is not { } key)
            return;

        _pendingOperatorKey = null;
        if (key == ' ')
            RequestStart();
        else
            RequestReset();
    }
}
