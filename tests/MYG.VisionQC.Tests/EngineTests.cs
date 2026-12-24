using MYG.VisionQC.Core.Camera;
using MYG.VisionQC.Core.Engine;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Io;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Tests;

public class EngineTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vqc_engine_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    private sealed class FakeCamera : ICameraSource
    {
        private readonly GrayImage _img;
        public FakeCamera(int index, GrayImage img) { Index = index; _img = img; }
        public bool Block { get; set; }
        public int Index { get; }
        public bool IsRunning => true;
        public Task StartAsync() => Task.CompletedTask;
        public Task StopAsync() => Task.CompletedTask;
        public event EventHandler<GrayImage>? FrameArrived { add { } remove { } }

        public async Task<GrayImage> GrabFreshAsync(CancellationToken ct)
        {
            if (Block) await Task.Delay(Timeout.Infinite, ct);
            return _img;
        }
    }

    private sealed class FakeOutput : IOutputDevice
    {
        public List<Outputs> Writes { get; } = new();
        public string Name => "Fake";
        public bool IsConnected { get; set; } = true;
        public bool DisconnectOnStamp { get; set; }
        public Task<bool> ConnectAsync() => Task.FromResult(true);
        public Task WriteAsync(Outputs o)
        {
            lock (Writes) Writes.Add(o);
            if (DisconnectOnStamp && o.Stamp) IsConnected = false;
            return Task.CompletedTask;
        }
        public event EventHandler? StartPressed { add { } remove { } }
        public event EventHandler? ResetPressed { add { } remove { } }
    }

    private sealed class FakeInput : IExternalInput
    {
        public Queue<string?> Lines { get; } = new();
        public event EventHandler? StartRequested;
        public event EventHandler? ResetRequested;
        public void RaiseStart() => StartRequested?.Invoke(this, EventArgs.Empty);
        public Task<string?> ReadScannerLineAsync(TimeSpan timeout, CancellationToken ct) =>
            Task.FromResult(Lines.Count > 0 ? Lines.Dequeue() : null);
    }

    private static AppSettings ZeroDelays()
    {
        var s = new AppSettings();
        var d = s.Delays;
        d.PreScanMs = d.CaptureSettleMs = d.ScanStepMs = d.ResultMs = 0;
        d.OkBeforeStampMs = d.StampHoldMs = d.AfterStampMs = d.NokHoldMs = 0;
        d.ExternalQrTimeoutS = 0;
        return s;
    }

    /// <summary>20x10 image: left 10x10 dark (0), right 10x10 bright (255).</summary>
    private static GrayImage TestImage()
    {
        var px = new byte[20 * 10];
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 20; x++)
                px[y * 20 + x] = x < 10 ? (byte)0 : (byte)255;
        return new GrayImage(20, 10, px);
    }

    private static Roi Dark(string name, int x, double min, double max, bool stop = false) => new()
    {
        Name = name, CameraIndex = 0, X = x, Y = 0, W = 10, H = 10,
        Function = MeasurementFunction.DarkCount, Threshold = 128, Min = min, Max = max, StopOnFail = stop
    };

    private (InspectionEngine engine, FakeOutput output, FakeInput input, FakeCamera cam) Create(params Roi[] rois)
    {
        var cam = new FakeCamera(0, TestImage());
        var output = new FakeOutput();
        var input = new FakeInput();
        var logger = new ResultLogger(_dir, (_, p) => File.WriteAllText(p, "png"));
        var engine = new InspectionEngine(_ => cam, output, MeasurementRegistry.CreateDefault(), ZeroDelays(),
            input, logger, TimeProvider.System)
        {
            Recipe = new Recipe
            {
                Name = "t",
                Cameras = { new CameraConfig { Index = 0, Width = 20, Height = 10 } },
                Rois = rois.ToList()
            }
        };
        return (engine, output, input, cam);
    }

    [Fact]
    public async Task AllPass_EndsWithStampPulse()
    {
        var (e, o, _, _) = Create(Dark("A", 0, 100, 100), Dark("B", 10, 0, 0));

        await e.StartAsync();

        Assert.Equal(EngineState.Ready, e.State);
        Assert.Equal(new Outputs(true, true, false, false), o.Writes[0]);
        var n = o.Writes.Count;
        Assert.Equal(new Outputs(true, true, true, true), o.Writes[n - 2]);
        Assert.Equal(new Outputs(true, true, false, false), o.Writes[n - 1]);
        Assert.True(e.LastCycle!.AllPassed);
        Assert.True(File.Exists(Path.Combine(_dir, "results.db")));
    }

    [Fact]
    public async Task EmptyRecipe_DoesNotRunOrStamp_ResetReturnsToReady()
    {
        var (e, o, _, _) = Create();

        await e.StartAsync();

        Assert.Equal(EngineState.Nok, e.State);
        Assert.Equal(InspectionEngine.TextRecipeEmpty, e.BannerText);
        Assert.DoesNotContain(o.Writes, w => w.Stamp || w.Piston);

        e.Reset();
        Assert.Equal(EngineState.Ready, e.State);
    }

    [Fact]
    public async Task DisconnectedAtStart_DoesNotRun()
    {
        var (e, o, _, _) = Create(Dark("A", 0, 100, 100));
        o.IsConnected = false;

        await e.StartAsync();

        Assert.Equal(EngineState.Nok, e.State);
        Assert.Equal(InspectionEngine.TextOutputDown, e.BannerText);
        Assert.DoesNotContain(o.Writes, w => w.Stamp || w.Piston);
        Assert.Null(e.LastCycle);

        o.IsConnected = true;
        e.Reset();
        Assert.Equal(EngineState.Ready, e.State);
    }

    [Fact]
    public async Task DisconnectDuringStamp_ShowsStampFailedUntilReset()
    {
        var (e, o, _, _) = Create(Dark("A", 0, 100, 100));
        o.DisconnectOnStamp = true;

        await e.StartAsync();

        Assert.Equal(EngineState.Nok, e.State);
        Assert.Equal(InspectionEngine.TextStampFailed, e.BannerText);

        await e.StartAsync(); // ignored while held
        Assert.Equal(EngineState.Nok, e.State);

        o.IsConnected = true;
        e.Reset();
        Assert.Equal(EngineState.Ready, e.State);
    }

    [Fact]
    public async Task Fail_StopOnFailFalse_AutoReturnsToReady()
    {
        var (e, o, _, _) = Create(Dark("A", 0, 0, 0, stop: false)); // value 100 -> fail
        var banners = new List<string>();
        e.StateChanged += (_, _) => banners.Add(e.BannerText);

        await e.StartAsync();

        Assert.Equal(EngineState.Ready, e.State);
        Assert.Contains("A HATASI", banners);
        Assert.DoesNotContain(o.Writes, w => w.Stamp);
        Assert.Equal(1, Directory.GetFiles(Path.Combine(_dir, "nok"), "*_cam0.png", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public async Task Fail_StopOnFailTrue_StaysNokUntilReset()
    {
        var (e, o, _, _) = Create(Dark("A", 0, 0, 0, stop: true));

        await e.StartAsync();
        Assert.Equal(EngineState.Nok, e.State);

        await e.StartAsync(); // ignored while Nok is held
        Assert.Equal(EngineState.Nok, e.State);

        e.Reset();
        Assert.Equal(EngineState.Ready, e.State);
        Assert.Equal(new Outputs(true, false, false, false), o.Writes[^1]);
    }

    [Fact]
    public async Task Difference_UsesPreviousResults()
    {
        var diff = new Roi
        {
            Name = "D", CameraIndex = 0, W = 10, H = 10, Function = MeasurementFunction.Difference,
            Min = 100, Max = 100,
            Params = { ["A"] = "A", ["B"] = "B" }
        };
        var (e, _, _, _) = Create(Dark("A", 0, 0, 1000), Dark("B", 10, 0, 1000), diff);

        await e.StartAsync();

        Assert.Equal(100, e.LastCycle!.Outcomes[2].Result.Value);
        Assert.True(e.LastCycle.AllPassed);
    }

    [Fact]
    public async Task Reset_AbortsRunningCycle()
    {
        var (e, o, _, cam) = Create(Dark("A", 0, 0, 1000));
        cam.Block = true;

        var task = e.StartAsync();
        Assert.False(task.IsCompleted);
        e.Reset();
        await task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(EngineState.Ready, e.State);
        Assert.Equal(new Outputs(true, false, false, false), o.Writes[^1]);
        Assert.DoesNotContain(o.Writes, w => w.Stamp);
    }

    [Fact]
    public async Task ExternalQr_MatchingLine_Passes()
    {
        var qr = new Roi
        {
            Name = "Q", CameraIndex = 0, Function = MeasurementFunction.ExternalQr,
            Params = { ["Expected"] = "ABC" }
        };
        var (e, o, i, _) = Create(qr);
        i.Lines.Enqueue("xxx");
        i.Lines.Enqueue("12ABC34");

        await e.StartAsync();

        Assert.True(e.LastCycle!.AllPassed);
        Assert.Contains(o.Writes, w => w.Aux && !w.Stamp); // Aux while waiting
    }

    [Fact]
    public async Task ButtonWait_ReleasedByStart()
    {
        var bw = new Roi { Name = "B", CameraIndex = 0, Function = MeasurementFunction.ButtonWait, Threshold = 5 };
        var (e, _, i, _) = Create(bw);

        var task = e.StartAsync();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (e.State != EngineState.Waiting && sw.Elapsed < TimeSpan.FromSeconds(5)) await Task.Delay(5);
        Assert.Equal(EngineState.Waiting, e.State);

        i.RaiseStart();
        await task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(e.LastCycle!.AllPassed);
    }
}
