using System.IO.Ports;
using MYG.VisionQC.Core.Io;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Io;

/// <summary>
/// Serial output device. Sends the outputs as ONE byte (bit i = output i).
/// Incoming bytes: '1' = start trigger, '2' = reset trigger (SPEC S3).
/// </summary>
public sealed class UartDevice : IOutputDevice, IDisconnectable, IDisposable
{
    private readonly UartSettings _settings;
    private readonly object _sync = new();
    private SerialPort? _port;

    public UartDevice(UartSettings settings)
    {
        _settings = settings;
    }

    public string Name => $"UART {_settings.Port}";

    public bool IsConnected
    {
        get
        {
            lock (_sync)
                return _port is { IsOpen: true };
        }
    }

    public event EventHandler? StartPressed;
    public event EventHandler? ResetPressed;

    /// <summary>Raised with every raw chunk received (diagnostics). May fire on a port thread.</summary>
    public event Action<byte[]>? BytesReceived;

    /// <summary>Closes the port. Safe when already closed.</summary>
    public void Disconnect()
    {
        lock (_sync)
            ClosePortLocked();
    }

    /// <summary>Sends raw bytes (diagnostics). False when not connected or the write failed.</summary>
    public bool TrySend(byte[] data)
    {
        lock (_sync)
        {
            if (_port is not { IsOpen: true } port)
                return false;

            try
            {
                port.Write(data, 0, data.Length);
                return true;
            }
            catch (Exception)
            {
                ClosePortLocked();
                return false;
            }
        }
    }

    /// <summary>Byte sent for the given outputs, using the configured bit indexes.</summary>
    public static byte ToByte(Outputs o, UartSettings settings) =>
        OutputBitMap.ToByte(o, settings.LampBit, settings.PistonBit, settings.StampBit, settings.AuxBit);

    public Task<bool> ConnectAsync() => Task.Run(() =>
    {
        lock (_sync)
        {
            if (_port is { IsOpen: true })
                return true;

            try
            {
                ClosePortLocked();
                var port = new SerialPort(_settings.Port, _settings.Baud, Parity.None, 8, StopBits.One);
                port.DataReceived += OnDataReceived;
                port.Open();
                _port = port;
                return true;
            }
            catch (Exception)
            {
                ClosePortLocked();
                return false;
            }
        }
    });

    public Task WriteAsync(Outputs o) => Task.Run(() =>
    {
        lock (_sync)
        {
            if (_port is not { IsOpen: true } port)
                return;

            try
            {
                port.Write(new[] { ToByte(o, _settings) }, 0, 1);
            }
            catch (Exception)
            {
                // Link lost: drop it so the IoManager reconnect loop reopens the port.
                ClosePortLocked();
            }
        }
    });

    private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        byte[] data;
        try
        {
            if (sender is not SerialPort port || !port.IsOpen)
                return;
            data = new byte[port.BytesToRead];
            int n = port.Read(data, 0, data.Length);
            if (n < data.Length)
                Array.Resize(ref data, n);
        }
        catch (Exception)
        {
            return;
        }

        if (data.Length == 0)
            return;

        BytesReceived?.Invoke(data);

        foreach (byte b in data)
        {
            switch ((char)b)
            {
                case '1':
                    StartPressed?.Invoke(this, EventArgs.Empty);
                    break;
                case '2':
                    ResetPressed?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }
    }

    private void ClosePortLocked()
    {
        if (_port is null)
            return;

        _port.DataReceived -= OnDataReceived;
        try
        {
            if (_port.IsOpen)
                _port.Close();
        }
        catch (Exception)
        {
            // Ignore close errors; the port is discarded either way.
        }
        _port.Dispose();
        _port = null;
    }

    public void Dispose()
    {
        lock (_sync)
            ClosePortLocked();
    }
}
