using System.Diagnostics;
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

    [ObservableProperty]
    private ImageSource? _customerLogoSource;

    [ObservableProperty]
    private string _connectedText = string.Empty;

    [ObservableProperty]
    private string _cycleTimeText = string.Empty;

    [ObservableProperty]
    private string _notchText = string.Empty;

    [ObservableProperty]
    private string _cameraLabel = string.Empty;

    [ObservableProperty]
    private string _emailText = string.Empty;

    [ObservableProperty]
    private string _websiteText = string.Empty;

    [ObservableProperty]
    private string _copyrightText = string.Empty;

    /// <summary>Still image that replaces the live camera for display and cycles; null = live.</summary>
    [ObservableProperty]
    private GrayImage? _testImage;

    private long _cycleStart;

    /// <summary>NotchLength results of the running cycle; touched only on the engine thread.</summary>
    private readonly List<string> _notchParts = new();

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
        _notchTimer?.Stop();
        _engine.StateChanged -= OnEngineStateChanged;
        _engine.RoiResultProduced -= OnRoiResultProduced;
        _io.StatusChanged -= OnIoStatusChanged;
    }

    /// <summary>(Re)loads footer texts and the customer logo (branding/customer.png next to the exe).</summary>
    public void RefreshBranding(BrandingSettings? branding)
    {
        EmailText = branding?.Email ?? string.Empty;
        WebsiteText = branding?.Website ?? string.Empty;
        CustomerLogoSource = LoadLogo(Path.Combine(AppContext.BaseDirectory, "branding", "customer.png"));
    }

    private void OnEngineStateChanged(object? sender, EventArgs e)
    {
        MeasureCycle(_engine.State);
        _dispatcher.BeginInvoke(new Action(RefreshBanner));
    }

    /// <summary>Cycle time from Started to Ok/Nok. Runs on the raising thread so queued UI work does not skew it.</summary>
    private void MeasureCycle(EngineState state)
    {
        if (state is EngineState.Started)
        {
            _cycleStart = Stopwatch.GetTimestamp();
            _notchParts.Clear();
            return;
        }

        if (_cycleStart == 0 || state is EngineState.Scanning or EngineState.Waiting)
            return;

        if (state is EngineState.Ok or EngineState.Nok)
        {
            long ms = (long)Stopwatch.GetElapsedTime(_cycleStart).TotalMilliseconds;
            string text = $"{Loc.T("ui.cycle_time")}: {ms} ms";
            _dispatcher.BeginInvoke(new Action(() => CycleTimeText = text));
        }

        _cycleStart = 0;
    }

    private void OnRoiResultProduced(Roi roi, GrayImage image, MeasurementResult result)
    {
        if (roi.Function is MeasurementFunction.NotchLength && !string.IsNullOrEmpty(result.Text))
        {
            // UI spec U1: "Sağ kol: 116.0 - Sol kol: 115.8" (ROI names, all arms of the cycle) for 10 s.
            _notchParts.Add($"{roi.Name}: {result.Text.Replace(" mm", string.Empty)}");
            string notch = string.Join(" - ", _notchParts);
            _dispatcher.BeginInvoke(new Action(() => ShowNotch(notch)));
            return;
        }

        if (roi.Function is not (MeasurementFunction.Qr or MeasurementFunction.ExternalQr))
            return;
        if (string.IsNullOrEmpty(result.Text))
            return;

        string text = result.Text;
        _dispatcher.BeginInvoke(new Action(() => QrText = text));
    }

    private DispatcherTimer? _notchTimer;

    /// <summary>Shows <paramref name="text"/> in the status strip and clears it after 10 s.</summary>
    private void ShowNotch(string text)
    {
        _notchTimer?.Stop();
        NotchText = text;
        _notchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _notchTimer.Tick += (_, _) =>
        {
            _notchTimer?.Stop();
            NotchText = string.Empty;
        };
        _notchTimer.Start();
    }

    private void OnIoStatusChanged(object? sender, EventArgs e) =>
        _dispatcher.BeginInvoke(new Action(RefreshStatus));

    private void OnClockTick(object? sender, EventArgs e) => UpdateClock();

    private void UpdateClock()
    {
        DateTime now = DateTime.Now;
        ClockText = now.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        CopyrightText = $"© {now.Year} MYG Tech — {Loc.T("ui.rights")}";
    }

    private void RefreshBanner()
    {
        EngineState state = _engine.State;
        BannerText = LocalizeBanner(state, _engine.BannerText);
        BannerBrush = state switch
        {
            EngineState.Ready => Resource("BrushOrange"),
            EngineState.Ok => Resource("BrushOk"),
            EngineState.Nok or EngineState.NoPart => Resource("BrushNok"),
            _ => Resource("BrushBusy"),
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

        ConnectedText = _io.IsConnected
            ? string.Join(", ", _io.Devices
                .Select(d => d switch { S7Device => "ui.plc_connected", UartDevice => "ui.uart_connected", _ => null })
                .OfType<string>()
                .Select(Loc.T))
            : string.Empty;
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
        if (raw == InspectionEngine.TextRecipeEmpty) return Loc.T("banner.recipe_empty");
        if (raw == InspectionEngine.TextOutputDown) return Loc.T("banner.output_down");
        if (raw == InspectionEngine.TextStampFailed) return Loc.T("banner.stamp_failed");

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

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception)
        {
            return null; // a broken logo file must not stop the operator screen
        }
    }
}
