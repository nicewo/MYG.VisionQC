using System.Diagnostics;
using MYG.VisionQC.Core.Camera;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Io;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Core.Engine;

/// <summary>
/// Operator cycle state machine (SPEC S1). One cycle at a time; start is ignored while running.
/// Reset cancels the running cycle (CancellationToken) and puts outputs in the safe state.
/// </summary>
public sealed class InspectionEngine : IDisposable
{
    public const string TextReady = "HAZIR";
    public const string TextStarted = "İŞLEM BAŞLADI";
    public const string TextScanning = "TARANIYOR";
    public const string TextWaiting = "BEKLENİYOR";
    public const string TextOk = "ONAYLANDI";
    public const string TextNokSuffix = "HATASI";
    public const string TextNoPart = "PARÇA BULUNAMADI";

    public const string TextRecipeEmpty = "REÇETE BOŞ";
    public const string TextOutputDown = "ÇIKIŞ CİHAZI BAĞLI DEĞİL";
    public const string TextStampFailed = "KAŞE VURULAMADI";

    private const int MaxWrongScans = 20;

    private static readonly Outputs SafeOutputs = new(true, false, false, false);

    private readonly Func<int, ICameraSource> _cameraFactory;
    private readonly IOutputDevice _output;
    private readonly MeasurementRegistry _registry;
    private readonly AppSettings _settings;
    private readonly IExternalInput _input;
    private readonly ResultLogger _logger;
    private readonly TimeProvider _time;
    private readonly Dictionary<int, ICameraSource> _cameras = new();
    private readonly object _gate = new();

    private CancellationTokenSource? _cts;
    private bool _running;
    private TaskCompletionSource? _buttonTcs;

    public InspectionEngine(
        Func<int, ICameraSource> cameraFactory,
        IOutputDevice output,
        MeasurementRegistry registry,
        AppSettings settings,
        IExternalInput input,
        ResultLogger logger,
        TimeProvider time)
    {
        _cameraFactory = cameraFactory ?? throw new ArgumentNullException(nameof(cameraFactory));
        _output = output ?? throw new ArgumentNullException(nameof(output));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _time = time ?? throw new ArgumentNullException(nameof(time));

        _output.StartPressed += OnStartSignal;
        _output.ResetPressed += OnResetSignal;
        _input.StartRequested += OnStartSignal;
        _input.ResetRequested += OnResetSignal;
    }

    public Recipe Recipe { get; set; } = new();

    public EngineState State { get; private set; } = EngineState.Ready;

    public string BannerText { get; private set; } = TextReady;

    /// <summary>Result of the last finished cycle (null before the first one).</summary>
    public CycleResult? LastCycle { get; private set; }

    public event EventHandler? StateChanged;

    /// <summary>Raised after each ROI: (ROI with this cycle's alignment shift applied, crop, result). For live overlay.</summary>
    public event Action<Roi, GrayImage, MeasurementResult>? RoiResultProduced;

    public void Dispose()
    {
        _output.StartPressed -= OnStartSignal;
        _output.ResetPressed -= OnResetSignal;
        _input.StartRequested -= OnStartSignal;
        _input.ResetRequested -= OnResetSignal;
    }

    private void OnStartSignal(object? sender, EventArgs e) => _ = StartSafeAsync();

    private void OnResetSignal(object? sender, EventArgs e) => Reset();

    private async Task StartSafeAsync()
    {
        try { await StartAsync().ConfigureAwait(false); }
        catch { /* the cycle reports its own problems via state/banner */ }
    }

    /// <summary>
    /// Runs one cycle. Completes when the cycle is finished. Ignored while a cycle is running
    /// (except that it releases a pending ButtonWait) or while a NOK is held until Reset.
    /// </summary>
    public async Task StartAsync()
    {
        CancellationToken ct;
        lock (_gate)
        {
            if (_buttonTcs is { } tcs)
            {
                tcs.TrySetResult();
                return;
            }

            if (_running || State is EngineState.Nok) return;
            _running = true;
            _cts = new CancellationTokenSource();
            ct = _cts.Token;
        }

        try
        {
            await RunCycleAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await WriteAsync(SafeOutputs).ConfigureAwait(false);
            SetState(EngineState.Ready, TextReady);
        }
        finally
        {
            lock (_gate)
            {
                _running = false;
                _cts?.Dispose();
                _cts = null;
            }
        }
    }

    /// <summary>Aborts the running cycle / clears a held NOK; outputs go to the safe state; state becomes Ready.</summary>
    public void Reset()
    {
        CancellationTokenSource? cts;
        bool running;
        lock (_gate)
        {
            cts = _cts;
            running = _running;
        }

        if (running)
        {
            // The cycle's cancel handler writes safe outputs and sets Ready.
            try { cts?.Cancel(); } catch (ObjectDisposedException) { }
            return;
        }

        _ = ResetIdleAsync();
    }

    private async Task ResetIdleAsync()
    {
        await WriteAsync(SafeOutputs).ConfigureAwait(false);
        SetState(EngineState.Ready, TextReady);
    }

    private async Task RunCycleAsync(CancellationToken ct)
    {
        var d = _settings.Delays;
        var recipe = Recipe;
        var outcomes = new List<RoiOutcome>();
        var previous = new Dictionary<string, MeasurementResult>();
        var frames = new Dictionary<int, GrayImage>();
        var transforms = new Dictionary<int, SimilarityTransform>();
        var timestamp = _time.GetLocalNow().DateTime;

        if (recipe.Rois.Count == 0)
        {
            await HoldBlockedAsync(TextRecipeEmpty).ConfigureAwait(false);
            return;
        }

        if (!_output.IsConnected)
        {
            await HoldBlockedAsync(TextOutputDown).ConfigureAwait(false);
            return;
        }

        SetState(EngineState.Started, TextStarted);
        await WriteAsync(new Outputs(true, true, false, false)).ConfigureAwait(false);
        await DelayAsync(d.PreScanMs, ct).ConfigureAwait(false);

        SetState(EngineState.Scanning, TextScanning);

        foreach (var camIndex in CameraOrder(recipe))
        {
            foreach (var roi in recipe.Rois.Where(r => r.CameraIndex == camIndex))
            {
                ct.ThrowIfCancellationRequested();
                var sw = Stopwatch.StartNew();
                Roi effective = roi;
                GrayImage crop = new(0, 0, Array.Empty<byte>());
                MeasurementResult result;

                switch (roi.Function)
                {
                    case MeasurementFunction.ExternalQr:
                        result = await RunExternalQrAsync(roi, ct).ConfigureAwait(false);
                        break;

                    case MeasurementFunction.ButtonWait:
                        result = await RunButtonWaitAsync(roi, ct).ConfigureAwait(false);
                        break;

                    default:
                        GrayImage frame;
                        try
                        {
                            await DelayAsync(d.CaptureSettleMs, ct).ConfigureAwait(false);
                            var cam = await GetCameraAsync(camIndex).ConfigureAwait(false);
                            frame = await cam.GrabFreshAsync(ct).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception)
                        {
                            await FinishNoPartAsync(outcomes, recipe, timestamp, ct).ConfigureAwait(false);
                            return;
                        }

                        frames[camIndex] = frame;
                        if (transforms.TryGetValue(camIndex, out var tf))
                            effective = Shift(roi, tf, frame.Width, frame.Height);

                        crop = frame.Crop(effective.X, effective.Y, effective.W, effective.H);
                        result = RunMeasurement(effective, crop, previous);
                        if (result.Payload is SimilarityTransform t)
                            transforms[camIndex] = t;
                        break;
                }

                sw.Stop();
                previous[roi.Name] = result;
                outcomes.Add(new RoiOutcome(effective, result, sw.ElapsedMilliseconds));
                RoiResultProduced?.Invoke(effective, crop, result);

                SetState(EngineState.Scanning, TextScanning);
                await DelayAsync(d.ScanStepMs, ct).ConfigureAwait(false);
            }
        }

        await DelayAsync(d.ResultMs, ct).ConfigureAwait(false);

        var cycle = new CycleResult
        {
            Timestamp = timestamp,
            RecipeName = recipe.Name,
            Outcomes = outcomes,
            Completed = true
        };
        LastCycle = cycle;
        _logger.Log(cycle, frames);

        var failed = cycle.Failed.ToList();
        if (failed.Count > 0)
        {
            SetState(EngineState.Nok, string.Join(", ", failed.Select(f => f.Roi.Name)) + " " + TextNokSuffix);
            await WriteAsync(SafeOutputs).ConfigureAwait(false);
            await DelayAsync(d.NokHoldMs, ct).ConfigureAwait(false);

            // SPEC S1.4: any failed ROI with StopOnFail=false -> auto reset; otherwise hold until Reset.
            if (failed.All(f => f.Roi.StopOnFail))
                return; // stay Nok until Reset

            SetState(EngineState.Ready, TextReady);
            return;
        }

        SetState(EngineState.Ok, TextOk);
        await DelayAsync(d.OkBeforeStampMs, ct).ConfigureAwait(false);
        if (!_output.IsConnected)
        {
            await HoldStampFailedAsync().ConfigureAwait(false);
            return;
        }

        await WriteAsync(new Outputs(true, true, true, true)).ConfigureAwait(false);
        if (!_output.IsConnected)
        {
            await HoldStampFailedAsync().ConfigureAwait(false);
            return;
        }

        await DelayAsync(d.StampHoldMs, ct).ConfigureAwait(false);
        await WriteAsync(new Outputs(true, true, false, false)).ConfigureAwait(false);
        await DelayAsync(d.AfterStampMs, ct).ConfigureAwait(false);
        SetState(EngineState.Ready, TextReady);
    }

    /// <summary>Stamp could not be confirmed: show NOK and hold until Reset.</summary>
    private async Task HoldStampFailedAsync()
    {
        SetState(EngineState.Nok, TextStampFailed);
        await WriteAsync(SafeOutputs).ConfigureAwait(false);
    }

    private async Task HoldBlockedAsync(string banner)
    {
        SetState(EngineState.Nok, banner);
        await WriteAsync(SafeOutputs).ConfigureAwait(false);
    }

    private async Task FinishNoPartAsync(List<RoiOutcome> outcomes, Recipe recipe, DateTime ts, CancellationToken ct)
    {
        LastCycle = new CycleResult { Timestamp = ts, RecipeName = recipe.Name, Outcomes = outcomes, Completed = false };
        SetState(EngineState.NoPart, TextNoPart);
        await WriteAsync(SafeOutputs).ConfigureAwait(false);
        await DelayAsync(_settings.Delays.NokHoldMs, ct).ConfigureAwait(false);
        SetState(EngineState.Ready, TextReady);
    }

    private MeasurementResult RunMeasurement(Roi roi, GrayImage crop, Dictionary<string, MeasurementResult> previous)
    {
        try
        {
            var m = _registry.Get(roi.Function);
            return m.Run(crop, new MeasurementContext(roi, previous));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new MeasurementResult { Pass = false, Text = ex.Message };
        }
    }

    private async Task<MeasurementResult> RunExternalQrAsync(Roi roi, CancellationToken ct)
    {
        roi.Params.TryGetValue("Expected", out var expected);
        expected ??= string.Empty;

        SetState(EngineState.Waiting, TextWaiting);
        await WriteAsync(new Outputs(true, true, false, true)).ConfigureAwait(false);

        var timeout = TimeSpan.FromSeconds(Math.Max(0, _settings.Delays.ExternalQrTimeoutS));
        var deadline = _time.GetUtcNow() + timeout;
        var result = new MeasurementResult { Pass = false, Text = "timeout" };
        int wrong = 0;

        while (true)
        {
            var remaining = deadline - _time.GetUtcNow();
            if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;

            var line = await _input.ReadScannerLineAsync(remaining, ct).ConfigureAwait(false);
            if (line is null) break;

            if (line.Contains(expected, StringComparison.Ordinal))
            {
                result.Pass = true;
                result.Text = line;
                break;
            }

            wrong++;
            result.Text = line;
            if (wrong > MaxWrongScans) break;
        }

        result.Value = result.Pass ? 1 : 0;
        result.Value2 = wrong;
        await WriteAsync(new Outputs(true, true, false, false)).ConfigureAwait(false);
        return result;
    }

    private async Task<MeasurementResult> RunButtonWaitAsync(Roi roi, CancellationToken ct)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate) _buttonTcs = tcs;

        try
        {
            SetState(EngineState.Waiting, TextWaiting);
            await WriteAsync(new Outputs(true, true, false, true)).ConfigureAwait(false);

            var timeout = TimeSpan.FromSeconds(Math.Max(0, roi.Threshold));
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var delay = Task.Delay(timeout, _time, timeoutCts.Token);
            var winner = await Task.WhenAny(tcs.Task, delay).ConfigureAwait(false);
            timeoutCts.Cancel();
            ct.ThrowIfCancellationRequested();

            bool pressed = winner == tcs.Task;
            return new MeasurementResult
            {
                Pass = pressed,
                Value = pressed ? 1 : 0,
                Text = pressed ? null : "timeout"
            };
        }
        finally
        {
            lock (_gate) _buttonTcs = null;
            await WriteAsync(new Outputs(true, true, false, false)).ConfigureAwait(false);
        }
    }

    private static Roi Shift(Roi roi, SimilarityTransform tf, int imgW, int imgH)
    {
        var c = new Pt(roi.X + roi.W / 2.0, roi.Y + roi.H / 2.0);
        var c2 = tf.Apply(c);
        int x = (int)Math.Round(roi.X + (c2.X - c.X));
        int y = (int)Math.Round(roi.Y + (c2.Y - c.Y));
        x = Math.Clamp(x, 0, Math.Max(0, imgW - roi.W));
        y = Math.Clamp(y, 0, Math.Max(0, imgH - roi.H));

        return new Roi
        {
            Name = roi.Name,
            CameraIndex = roi.CameraIndex,
            X = x,
            Y = y,
            W = roi.W,
            H = roi.H,
            Function = roi.Function,
            Threshold = roi.Threshold,
            Min = roi.Min,
            Max = roi.Max,
            StopOnFail = roi.StopOnFail,
            Params = new Dictionary<string, string>(roi.Params)
        };
    }

    private static IEnumerable<int> CameraOrder(Recipe recipe)
    {
        var order = recipe.Cameras.Select(c => c.Index).ToList();
        foreach (var r in recipe.Rois)
            if (!order.Contains(r.CameraIndex)) order.Add(r.CameraIndex);
        return order.Distinct();
    }

    private async Task<ICameraSource> GetCameraAsync(int index)
    {
        if (!_cameras.TryGetValue(index, out var cam))
        {
            cam = _cameraFactory(index);
            _cameras[index] = cam;
        }

        if (!cam.IsRunning) await cam.StartAsync().ConfigureAwait(false);
        return cam;
    }

    private Task DelayAsync(int ms, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ms <= 0 ? Task.CompletedTask : Task.Delay(TimeSpan.FromMilliseconds(ms), _time, ct);
    }

    private async Task WriteAsync(Outputs o)
    {
        try { await _output.WriteAsync(o).ConfigureAwait(false); }
        catch { /* devices must not throw; never let an output glitch kill the cycle */ }
    }

    private void SetState(EngineState state, string banner)
    {
        bool changed = State != state || BannerText != banner;
        State = state;
        BannerText = banner;
        if (changed) StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
