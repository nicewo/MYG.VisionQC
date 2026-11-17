using MYG.VisionQC.Core.Camera;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;
using OpenCvSharp;

namespace MYG.VisionQC.Camera;

/// <summary>Demo camera: cycles PNG files from a folder at ~10 fps so the app runs without hardware.</summary>
public sealed class DemoCameraSource : ICameraSource, IDisposable
{
    private static readonly TimeSpan GrabTimeout = TimeSpan.FromSeconds(2);
    private const int FrameIntervalMs = 100;

    private readonly CameraConfig _config;
    private readonly string _folder;
    private readonly object _lock = new();
    private readonly List<TaskCompletionSource<GrayImage>> _waiters = new();
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public DemoCameraSource(CameraConfig config, string folder)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _folder = folder ?? string.Empty;
    }

    public int Index => _config.Index;
    public bool IsRunning { get; private set; }

    public event EventHandler<GrayImage>? FrameArrived;

    public Task StartAsync()
    {
        if (IsRunning) return Task.CompletedTask;
        var files = Directory.Exists(_folder)
            ? Directory.GetFiles(_folder, "*.png").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray()
            : Array.Empty<string>();

        _cts = new CancellationTokenSource();
        IsRunning = true;
        var token = _cts.Token;
        _loop = Task.Run(() => Loop(files, token));
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;
        IsRunning = false;
        _cts?.Cancel();
        if (_loop is not null)
        {
            try { await _loop.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
        _cts?.Dispose();
        _cts = null;
        _loop = null;
        lock (_lock)
        {
            foreach (var w in _waiters) w.TrySetCanceled();
            _waiters.Clear();
        }
    }

    public async Task<GrayImage> GrabFreshAsync(CancellationToken ct)
    {
        if (!IsRunning) throw new InvalidOperationException("Camera is not running.");

        var tcs = new TaskCompletionSource<GrayImage>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_lock) _waiters.Add(tcs);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(GrabTimeout);
        using var reg = timeout.Token.Register(() => tcs.TrySetCanceled(timeout.Token));
        try
        {
            return await tcs.Task.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Camera {Index}: no frame within {GrabTimeout.TotalSeconds:0} s.");
        }
        finally
        {
            lock (_lock) _waiters.Remove(tcs);
        }
    }

    private async Task Loop(string[] files, CancellationToken ct)
    {
        int i = 0;
        var cache = new GrayImage?[files.Length];
        while (!ct.IsCancellationRequested)
        {
            GrayImage frame;
            if (files.Length == 0)
            {
                frame = Synthetic(i);
            }
            else
            {
                int k = i % files.Length;
                cache[k] ??= Load(files[k]) ?? Synthetic(i);
                frame = cache[k]!;
            }
            i++;

            List<TaskCompletionSource<GrayImage>> waiters;
            lock (_lock)
            {
                waiters = new List<TaskCompletionSource<GrayImage>>(_waiters);
                _waiters.Clear();
            }
            foreach (var w in waiters) w.TrySetResult(frame);
            FrameArrived?.Invoke(this, frame);

            try { await Task.Delay(FrameIntervalMs, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private static GrayImage? Load(string path)
    {
        using var mat = Cv2.ImRead(path, ImreadModes.Color);
        if (mat.Empty()) return null;
        using var rgbMat = new Mat();
        return OpenCvCameraSource.ToGrayImage(mat, rgbMat);
    }

    /// <summary>Horizontal gradient shifting with the frame number; used when the folder has no PNGs.</summary>
    private GrayImage Synthetic(int n)
    {
        int w = Math.Max(1, _config.Width), h = Math.Max(1, _config.Height);
        var px = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = (byte)((x * 255 / w + n * 4) & 0xFF);
        return new GrayImage(w, h, px);
    }

    public void Dispose() => StopAsync().GetAwaiter().GetResult();
}
