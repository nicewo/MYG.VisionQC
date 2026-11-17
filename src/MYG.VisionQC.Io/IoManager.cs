using MYG.VisionQC.Core.Io;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Io;

/// <summary>
/// Aggregates the enabled output devices: fans out writes, merges input events,
/// and keeps disconnected devices reconnecting every 2 s.
/// </summary>
public sealed class IoManager : IDisposable
{
    /// <summary>Loc key shown in red when a configured device is down (SPEC S1 step 8).</summary>
    public const string DisconnectedStatusKey = "io.status.disconnected";

    private static readonly TimeSpan ReconnectInterval = TimeSpan.FromSeconds(2);

    private readonly IReadOnlyList<IOutputDevice> _devices;
    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;
    private string _lastStatus = string.Empty;
    private volatile bool _autoReconnectSuspended;

    /// <summary>Builds the manager from settings: enabled UART and/or PLC, else a <see cref="NullDevice"/>.</summary>
    public IoManager(AppSettings settings)
        : this(CreateDevices(settings))
    {
    }

    /// <summary>For tests and custom wiring.</summary>
    public IoManager(IEnumerable<IOutputDevice> devices)
    {
        _devices = devices.ToList();
        if (_devices.Count == 0)
            _devices = new IOutputDevice[] { new NullDevice() };

        foreach (var device in _devices)
        {
            device.StartPressed += (_, _) => StartPressed?.Invoke(this, EventArgs.Empty);
            device.ResetPressed += (_, _) => ResetPressed?.Invoke(this, EventArgs.Empty);
        }

        _lastStatus = StatusText;
    }

    public IReadOnlyList<IOutputDevice> Devices => _devices;

    /// <summary>True when every aggregated device is connected.</summary>
    public bool IsConnected => _devices.All(d => d.IsConnected);

    /// <summary>
    /// Loc key for the connection status line: <see cref="DisconnectedStatusKey"/> when any device is down,
    /// otherwise empty.
    /// </summary>
    public string StatusText => IsConnected ? string.Empty : DisconnectedStatusKey;

    /// <summary>Raised when an input start edge arrives from any device.</summary>
    public event EventHandler? StartPressed;

    /// <summary>Raised when an input reset edge arrives from any device.</summary>
    public event EventHandler? ResetPressed;

    /// <summary>Raised when <see cref="StatusText"/> changes.</summary>
    public event EventHandler? StatusChanged;

    /// <summary>Starts the background reconnect loop (first attempt immediately).</summary>
    public void Start()
    {
        if (_loopTask is not null)
            return;

        _loopCts = new CancellationTokenSource();
        _loopTask = Task.Run(() => ReconnectLoopAsync(_loopCts.Token));
    }

    /// <summary>Writes the outputs to every device. A failing device does not block the others.</summary>
    public async Task WriteAsync(Outputs o)
    {
        foreach (var device in _devices)
        {
            try
            {
                await device.WriteAsync(o);
            }
            catch (Exception)
            {
                // Device reports its own link state via IsConnected; keep writing to the rest.
            }
        }
        RaiseStatusIfChanged();
    }

    /// <summary>
    /// Manual disconnect (Settings): closes every <see cref="IDisconnectable"/> device and pauses the
    /// 2 s auto-reconnect until the next <see cref="ReconnectPassAsync"/> (Connect button).
    /// </summary>
    public void Disconnect()
    {
        _autoReconnectSuspended = true;
        foreach (var device in _devices)
            (device as IDisconnectable)?.Disconnect();
        RaiseStatusIfChanged();
    }

    /// <summary>One reconnect pass: tries to connect every device that is down. Also resumes auto-reconnect.</summary>
    public Task ReconnectPassAsync()
    {
        _autoReconnectSuspended = false;
        return ReconnectCoreAsync();
    }

    private async Task ReconnectCoreAsync()
    {
        foreach (var device in _devices)
        {
            if (device.IsConnected)
                continue;
            try
            {
                await device.ConnectAsync();
            }
            catch (Exception)
            {
                // Still down; retried on the next pass.
            }
        }
        RaiseStatusIfChanged();
    }

    private async Task ReconnectLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            if (!_autoReconnectSuspended)
                await ReconnectCoreAsync();
            try
            {
                await Task.Delay(ReconnectInterval, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private void RaiseStatusIfChanged()
    {
        string status = StatusText;
        if (status == _lastStatus)
            return;
        _lastStatus = status;
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private static IEnumerable<IOutputDevice> CreateDevices(AppSettings settings)
    {
        if (settings.Uart.Enabled)
            yield return new UartDevice(settings.Uart);
        if (settings.Plc.Enabled)
            yield return new S7Device(settings.Plc);
    }

    public void Dispose()
    {
        _loopCts?.Cancel();
        _loopCts?.Dispose();
        _loopCts = null;

        foreach (var device in _devices)
            (device as IDisposable)?.Dispose();
    }
}
