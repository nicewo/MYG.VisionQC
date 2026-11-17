using MYG.VisionQC.Core.Camera;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;
using OpenCvSharp;

namespace MYG.VisionQC.Camera;

/// <summary>Real camera via OpenCV VideoCapture (DirectShow) with a background grab thread.</summary>
public sealed class OpenCvCameraSource : ICameraSource, IDisposable
{
    private static readonly TimeSpan GrabTimeout = TimeSpan.FromSeconds(2);

    private readonly CameraConfig _config;
    private readonly object _lock = new();
    private readonly List<TaskCompletionSource<GrayImage>> _waiters = new();
    private VideoCapture? _capture;
    private Thread? _thread;
    private volatile bool _stop;
    private GrayImage? _latest;

    public OpenCvCameraSource(CameraConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public int Index => _config.Index;
    public bool IsRunning { get; private set; }

    public event EventHandler<GrayImage>? FrameArrived;

    public Task StartAsync()
    {
        if (IsRunning) return Task.CompletedTask;

        var cap = new VideoCapture(_config.Index, VideoCaptureAPIs.DSHOW);
        if (!cap.IsOpened())
        {
            cap.Dispose();
            throw new InvalidOperationException($"Camera {_config.Index} could not be opened.");
        }

        cap.Set(VideoCaptureProperties.FrameWidth, _config.Width);
        cap.Set(VideoCaptureProperties.FrameHeight, _config.Height);
        if (_config.Exposure is int exp)
            cap.Set(VideoCaptureProperties.Exposure, exp);

        _capture = cap;
        _stop = false;
        IsRunning = true;
        _thread = new Thread(GrabLoop) { IsBackground = true, Name = $"Camera{Index}" };
        _thread.Start();
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        if (!IsRunning) return Task.CompletedTask;
        _stop = true;
        _thread?.Join(2000);
        _thread = null;
        _capture?.Dispose();
        _capture = null;
        IsRunning = false;

        lock (_lock)
        {
            foreach (var w in _waiters) w.TrySetCanceled();
            _waiters.Clear();
        }
        return Task.CompletedTask;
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

    /// <summary>Most recent frame, or null if none yet.</summary>
    public GrayImage? Latest
    {
        get { lock (_lock) return _latest; }
    }

    private void GrabLoop()
    {
        using var mat = new Mat();
        using var rgbMat = new Mat();
        while (!_stop)
        {
            try
            {
                if (_capture is null || !_capture.Read(mat) || mat.Empty())
                {
                    Thread.Sleep(10);
                    continue;
                }

                var frame = ToGrayImage(mat, rgbMat);

                List<TaskCompletionSource<GrayImage>> waiters;
                lock (_lock)
                {
                    _latest = frame;
                    waiters = new List<TaskCompletionSource<GrayImage>>(_waiters);
                    _waiters.Clear();
                }
                foreach (var w in waiters) w.TrySetResult(frame);

                FrameArrived?.Invoke(this, frame);
            }
            catch (Exception)
            {
                if (_stop) break;
                Thread.Sleep(50);
            }
        }
    }

    internal static GrayImage ToGrayImage(Mat src, Mat rgbMat)
    {
        int w = src.Width, h = src.Height;
        if (src.Channels() == 1)
            Cv2.CvtColor(src, rgbMat, ColorConversionCodes.GRAY2RGB);
        else if (src.Channels() == 4)
            Cv2.CvtColor(src, rgbMat, ColorConversionCodes.BGRA2RGB);
        else
            Cv2.CvtColor(src, rgbMat, ColorConversionCodes.BGR2RGB);

        var rgb = new byte[w * h * 3];
        System.Runtime.InteropServices.Marshal.Copy(rgbMat.Data, rgb, 0, rgb.Length);
        return GrayImage.FromRgb24(w, h, rgb);
    }

    public void Dispose() => StopAsync().GetAwaiter().GetResult();
}
