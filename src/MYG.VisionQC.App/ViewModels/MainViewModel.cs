using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MYG.VisionQC.Core.Engine;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.App.Services;
using MYG.VisionQC.Core.Models;
using MYG.VisionQC.Io;

namespace MYG.VisionQC.App.ViewModels;

/// <summary>Operator screen state: banner, product, clock, QR text, connection status.</summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly InspectionEngine _engine;
    private readonly IoManager _io;
    private readonly KeyboardScannerInput _input;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _clock;

    [ObservableProperty]
    private string _bannerText = string.Empty;

    [ObservableProperty]
    private Brush _bannerBrush = Brushes.Orange;

    [ObservableProperty]
    private string _productName = string.Empty;

    [ObservableProperty]
    private string _clockText = string.Empty;

    [ObservableProperty]
    private string _qrText = string.Empty;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private ImageSource? _logoSource;

    public MainViewModel(InspectionEngine engine, IoManager io, KeyboardScannerInput input, Recipe recipe, string logoPath)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _io = io ?? throw new ArgumentNullException(nameof(io));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        ArgumentNullException.ThrowIfNull(recipe);
        _dispatcher = Application.Current.Dispatcher;

        ProductName = string.IsNullOrWhiteSpace(recipe.Name) ? Loc.T("ui.no_recipe") : recipe.Name;
        LogoSource = LoadLogo(logoPath);

        _engine.StateChanged += OnEngineStateChanged;
        _engine.RoiResultProduced += OnRoiResultProduced;
        _io.StatusChanged += OnIoStatusChanged;

        _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clock.Tick += OnClockTick;
        _clock.Start();

        UpdateClock();
        RefreshBanner();
        RefreshStatus();
    }

    /// <summary>Operator start trigger: Space key, logo click (SPEC S1 step 1).</summary>
    [RelayCommand]
    private void StartCycle() => _input.RequestStart();

    /// <summary>Operator reset trigger: R key (SPEC S1 step 7).</summary>
    [RelayCommand]
    private void Reset() => _input.RequestReset();

    public void Dispose()
    {
        _clock.Stop();
        _clock.Tick -= OnClockTick;
        _tempTimer?.Stop();
        _engine.StateChanged -= OnEngineStateChanged;
        _engine.RoiResultProduced -= OnRoiResultProduced;
        _io.StatusChanged -= OnIoStatusChanged;
    }

    private void OnEngineStateChanged(object? sender, EventArgs e) =>
        _dispatcher.BeginInvoke(new Action(RefreshBanner));

    private void OnRoiResultProduced(Roi roi, GrayImage image, MeasurementResult result)
    {
        if (roi.Function is MeasurementFunction.NotchLength && !string.IsNullOrEmpty(result.Text))
        {
            // SPEC S4 NotchLength: show "Sol/Sağ kol: x.x mm" for 10 s.
            string notch = $"{Loc.T("ui.notch_arm")}: {result.Text}";
            _dispatcher.BeginInvoke(new Action(() => ShowTemporary(notch, TimeSpan.FromSeconds(10))));
            return;
        }

        if (roi.Function is not (MeasurementFunction.Qr or MeasurementFunction.ExternalQr))
            return;
        if (string.IsNullOrEmpty(result.Text))
            return;

        string text = result.Text;
        _dispatcher.BeginInvoke(new Action(() => QrText = text));
    }

    private DispatcherTimer? _tempTimer;

    /// <summary>Shows <paramref name="text"/> on the QR text line and clears it after <paramref name="duration"/>.</summary>
    private void ShowTemporary(string text, TimeSpan duration)
    {
        _tempTimer?.Stop();
        QrText = text;
        _tempTimer = new DispatcherTimer { Interval = duration };
        _tempTimer.Tick += (_, _) =>
        {
            _tempTimer?.Stop();
            if (QrText == text) QrText = string.Empty;
        };
        _tempTimer.Start();
    }

    private void OnIoStatusChanged(object? sender, EventArgs e) =>
        _dispatcher.BeginInvoke(new Action(RefreshStatus));

    private void OnClockTick(object? sender, EventArgs e) => UpdateClock();

    private void UpdateClock() =>
        ClockText = DateTime.Now.ToString("dd.MM.yyyy  HH:mm:ss", CultureInfo.InvariantCulture);

    private void RefreshBanner()
    {
        EngineState state = _engine.State;
        BannerText = LocalizeBanner(state, _engine.BannerText);
        BannerBrush = state switch
        {
            EngineState.Ready => Resource("BrushOrange"),
            EngineState.Ok => Resource("BrushOk"),
            EngineState.Nok or EngineState.NoPart => Resource("BrushNok"),
            _ => Resource("BrushAccent"),
        };
    }

    private string _cameraStatus = string.Empty;

    /// <summary>Admin unlocked in this session (shows the Photo button). Never persisted.</summary>
    [ObservableProperty]
    private bool _isAdmin;

    /// <summary>Sets the camera start-up status line (empty clears it). Thread-safe.</summary>
    public void SetCameraStatus(string text) =>
        _dispatcher.BeginInvoke(new Action(() =>
        {
            _cameraStatus = text;
            RefreshStatus();
        }));

    private void RefreshStatus()
    {
        string key = _io.StatusText;
        string io = string.IsNullOrEmpty(key) ? string.Empty : Loc.T(key);
        StatusText = string.IsNullOrEmpty(_cameraStatus) ? io
            : string.IsNullOrEmpty(io) ? _cameraStatus
            : $"{io} | {_cameraStatus}";
    }

    /// <summary>Maps the engine banner to the active language. NOK keeps the ROI names from the engine.</summary>
    private static string LocalizeBanner(EngineState state, string raw) => state switch
    {
        EngineState.Ready => Loc.T("banner.ready"),
        EngineState.Started => Loc.T("banner.started"),
        EngineState.Scanning => Loc.T("banner.scanning"),
        EngineState.Waiting => Loc.T("banner.waiting"),
        EngineState.Ok => Loc.T("banner.ok"),
        EngineState.NoPart => Loc.T("banner.nopart"),
        EngineState.Nok => LocalizeNok(raw),
        _ => raw,
    };

    private static string LocalizeNok(string raw)
    {
        string suffix = InspectionEngine.TextNokSuffix;
        string names = raw.EndsWith(suffix, StringComparison.Ordinal)
            ? raw[..^suffix.Length].TrimEnd()
            : raw;
        return $"{names} {Loc.T("banner.nok_suffix")}";
    }

    private static Brush Resource(string key) => (Brush)Application.Current.FindResource(key);

    private static ImageSource? LoadLogo(string path)
    {
        if (!File.Exists(path))
            return null;

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(path, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
