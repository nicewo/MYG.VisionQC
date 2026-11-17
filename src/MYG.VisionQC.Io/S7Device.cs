using MYG.VisionQC.Core.Io;
using MYG.VisionQC.Core.Models;
using Sharp7;

namespace MYG.VisionQC.Io;

/// <summary>Bit helpers for polled inputs.</summary>
public static class InputEdges
{
    /// <summary>Bits that went 0 → 1 between two samples of the same byte.</summary>
    public static byte RisingBits(byte previous, byte current) => (byte)(~previous & current);

    /// <summary>True when <paramref name="bit"/> (0..7) is set in <paramref name="bits"/>.</summary>
    public static bool IsSet(byte bits, int bit)
    {
        if (bit < 0 || bit > 7)
            throw new ArgumentOutOfRangeException(nameof(bit), bit, "Bit index must be 0..7.");
        return (bits & (1 << bit)) != 0;
    }
}

/// <summary>
/// Siemens S7 output/input device via Sharp7.
/// Outputs: read-modify-write of Db.OutByte (only the four configured bits change).
/// Inputs: InByte polled every 100 ms; rising edges raise StartPressed / ResetPressed.
/// </summary>
public sealed class S7Device : IOutputDevice, IDisconnectable, IDisposable
{
    private const int PollIntervalMs = 100;

    private readonly PlcSettings _settings;
    private readonly object _sync = new();
    private S7Client? _client;
    private CancellationTokenSource? _pollCts;
    private byte? _lastInput;

    public S7Device(PlcSettings settings)
    {
        _settings = settings;
    }

    public string Name => $"S7 {_settings.Ip}";

    public bool IsConnected
    {
        get
        {
            lock (_sync)
                return _client is not null;
        }
    }

    public event EventHandler? StartPressed;
    public event EventHandler? ResetPressed;

    public Task<bool> ConnectAsync() => Task.Run(() =>
    {
        lock (_sync)
        {
            if (_client is not null)
                return true;

            var client = new S7Client();
            if (client.ConnectTo(_settings.Ip, _settings.Rack, _settings.Slot) != 0)
            {
                client.Disconnect();
                return false;
            }

            _client = client;
            _lastInput = null;
            _pollCts = new CancellationTokenSource();
            var ct = _pollCts.Token;
            _ = Task.Run(() => PollAsync(ct));
            return true;
        }
    });

    public Task WriteAsync(Outputs o) => Task.Run(() =>
    {
        lock (_sync)
        {
            if (_client is null)
                return;

            var buf = new byte[1];
            if (_client.DBRead(_settings.Db, _settings.OutByte, 1, buf) != 0)
            {
                CloseLocked();
                return;
            }

            byte ownMask = ToByte(new Outputs(true, true, true, true), _settings);
            byte bits = ToByte(o, _settings);
            buf[0] = (byte)((buf[0] & ~ownMask) | bits);

            if (_client.DBWrite(_settings.Db, _settings.OutByte, 1, buf) != 0)
                CloseLocked();
        }
    });

    /// <summary>Closes the link (stops polling). Safe when already closed.</summary>
    public void Disconnect()
    {
        lock (_sync)
            CloseLocked();
    }

    /// <summary>Reads the current output and input bytes (diagnostics). False when not connected or the read failed.</summary>
    public bool TryReadBytes(out byte outByte, out byte inByte)
    {
        outByte = inByte = 0;
        lock (_sync)
        {
            if (_client is null)
                return false;

            var buf = new byte[1];
            if (_client.DBRead(_settings.Db, _settings.OutByte, 1, buf) != 0)
            {
                CloseLocked();
                return false;
            }
            outByte = buf[0];

            if (_client.DBRead(_settings.Db, _settings.InByte, 1, buf) != 0)
            {
                CloseLocked();
                return false;
            }
            inByte = buf[0];
            return true;
        }
    }

    /// <summary>Byte bits for the outputs, using the configured PLC bit indexes.</summary>
    public static byte ToByte(Outputs o, PlcSettings settings) =>
        OutputBitMap.ToByte(o, settings.LampBit, settings.PistonBit, settings.StampBit, settings.AuxBit);

    private async Task PollAsync(CancellationToken ct)
    {
        var buf = new byte[1];
        while (!ct.IsCancellationRequested)
        {
            byte current;
            lock (_sync)
            {
                if (_client is null || ct.IsCancellationRequested)
                    return;

                if (_client.DBRead(_settings.Db, _settings.InByte, 1, buf) != 0)
                {
                    CloseLocked();
                    return;
                }
                current = buf[0];
            }

            if (_lastInput is byte previous)
            {
                byte rising = InputEdges.RisingBits(previous, current);
                if (InputEdges.IsSet(rising, _settings.StartBit))
                    StartPressed?.Invoke(this, EventArgs.Empty);
                if (InputEdges.IsSet(rising, _settings.ResetBit))
                    ResetPressed?.Invoke(this, EventArgs.Empty);
            }
            _lastInput = current;

            try
            {
                await Task.Delay(PollIntervalMs, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Caller must hold <see cref="_sync"/>.</summary>
    private void CloseLocked()
    {
        _pollCts?.Cancel();
        _pollCts?.Dispose();
        _pollCts = null;

        if (_client is not null)
        {
            _client.Disconnect();
            _client = null;
        }
    }

    public void Dispose()
    {
        lock (_sync)
            CloseLocked();
    }
}
