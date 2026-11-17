using MYG.VisionQC.Core.Io;
using MYG.VisionQC.Core.Models;
using MYG.VisionQC.Io;
using Xunit;

namespace MYG.VisionQC.Tests;

public class IoTests
{
    private sealed class FakeDevice : IOutputDevice
    {
        public string Name => "Fake";
        public bool IsConnected { get; set; } = true;
        public int ConnectCalls { get; private set; }
        public Outputs? LastWrite { get; private set; }

        public event EventHandler? StartPressed;
        public event EventHandler? ResetPressed;

        public Task<bool> ConnectAsync()
        {
            ConnectCalls++;
            IsConnected = true;
            return Task.FromResult(true);
        }

        public Task WriteAsync(Outputs o)
        {
            LastWrite = o;
            return Task.CompletedTask;
        }

        public void RaiseStart() => StartPressed?.Invoke(this, EventArgs.Empty);
        public void RaiseReset() => ResetPressed?.Invoke(this, EventArgs.Empty);
    }

    [Fact]
    public void UartToByte_DefaultBits_PacksLampAndStamp()
    {
        var settings = new UartSettings(); // Lamp=0, Piston=1, Stamp=2, Aux=3
        var o = new Outputs(Lamp: true, Piston: false, Stamp: true, Aux: false);

        Assert.Equal(0b0000_0101, UartDevice.ToByte(o, settings));
    }

    [Fact]
    public void UartToByte_AllOff_IsZero_AllOn_IsLow4Bits()
    {
        var settings = new UartSettings();

        Assert.Equal(0, UartDevice.ToByte(new Outputs(false, false, false, false), settings));
        Assert.Equal(0x0F, UartDevice.ToByte(new Outputs(true, true, true, true), settings));
    }

    [Fact]
    public void UartToByte_CustomBitIndexes_AreHonoured()
    {
        var settings = new UartSettings { LampBit = 7, PistonBit = 4, StampBit = 0, AuxBit = 5 };
        var o = new Outputs(Lamp: true, Piston: true, Stamp: false, Aux: true);

        Assert.Equal(0b1011_0000, UartDevice.ToByte(o, settings));
    }

    [Fact]
    public void UartToByte_BitIndexOutOfRange_Throws()
    {
        var settings = new UartSettings { AuxBit = 8 };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            UartDevice.ToByte(new Outputs(false, false, false, true), settings));
    }

    [Theory]
    [InlineData(0b0000_0000, 0b0000_0001, 0b0000_0001)] // 0 -> 1 is a rising edge
    [InlineData(0b0000_0001, 0b0000_0001, 0b0000_0000)] // held high: no edge
    [InlineData(0b0000_0001, 0b0000_0000, 0b0000_0000)] // falling edge: not reported
    [InlineData(0b0000_0010, 0b0000_0101, 0b0000_0101)] // multiple bits rising at once
    public void RisingBits_ReportsOnlyZeroToOneTransitions(byte previous, byte current, byte expected)
    {
        Assert.Equal(expected, InputEdges.RisingBits(previous, current));
    }

    [Fact]
    public void IsSet_ChecksBitIndex()
    {
        Assert.True(InputEdges.IsSet(0b0000_0010, 1));
        Assert.False(InputEdges.IsSet(0b0000_0010, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => InputEdges.IsSet(0, 8));
    }

    [Fact]
    public void IoManager_MergesStartAndResetEventsFromDevices()
    {
        var a = new FakeDevice();
        var b = new FakeDevice();
        using var manager = new IoManager(new IOutputDevice[] { a, b });
        int starts = 0, resets = 0;
        manager.StartPressed += (_, _) => starts++;
        manager.ResetPressed += (_, _) => resets++;

        a.RaiseStart();
        b.RaiseStart();
        b.RaiseReset();

        Assert.Equal(2, starts);
        Assert.Equal(1, resets);
    }

    [Fact]
    public async Task IoManager_WriteAsync_FansOutToAllDevices()
    {
        var a = new FakeDevice();
        var b = new FakeDevice();
        using var manager = new IoManager(new IOutputDevice[] { a, b });
        var o = new Outputs(true, true, false, false);

        await manager.WriteAsync(o);

        Assert.Equal(o, a.LastWrite);
        Assert.Equal(o, b.LastWrite);
    }

    [Fact]
    public async Task IoManager_StatusText_ReflectsDisconnectedDevice()
    {
        var a = new FakeDevice();
        var b = new FakeDevice { IsConnected = false };
        using var manager = new IoManager(new IOutputDevice[] { a, b });
        int changes = 0;
        manager.StatusChanged += (_, _) => changes++;

        Assert.Equal(IoManager.DisconnectedStatusKey, manager.StatusText);
        Assert.False(manager.IsConnected);

        await manager.ReconnectPassAsync();

        Assert.Equal(1, b.ConnectCalls);
        Assert.Equal(string.Empty, manager.StatusText);
        Assert.True(manager.IsConnected);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task IoManager_ReconnectPass_SkipsConnectedDevices()
    {
        var a = new FakeDevice();
        using var manager = new IoManager(new IOutputDevice[] { a });

        await manager.ReconnectPassAsync();

        Assert.Equal(0, a.ConnectCalls);
    }

    [Fact]
    public void IoManager_NoEnabledDevices_IsConnectedWithoutStatusError()
    {
        using var manager = new IoManager(new AppSettings());

        Assert.Single(manager.Devices);
        Assert.IsType<NullDevice>(manager.Devices[0]);
        Assert.True(manager.IsConnected);
        Assert.Equal(string.Empty, manager.StatusText);
    }
}
