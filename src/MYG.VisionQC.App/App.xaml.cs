using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MYG.VisionQC.App.Services;
using MYG.VisionQC.App.ViewModels;
using MYG.VisionQC.Camera;
using MYG.VisionQC.Core.Engine;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Io;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;
using MYG.VisionQC.Core.Storage;
using MYG.VisionQC.Io;

namespace MYG.VisionQC.App;

/// <summary>Composition root: Generic Host DI, startup of the operator screen.</summary>
public partial class App : Application
{
    private const string LogoFileName = "myg-logo.png";

    private IHost? _host;
    private UpdateService? _updates;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CrashLog.Install(this, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MYG", "VisionQC"));

        _updates = new UpdateService();

        string baseDir = AppContext.BaseDirectory;
        string logoPath = Path.Combine(baseDir, "Assets", LogoFileName);
        EnsureLogo(logoPath);

        _host = Host.CreateDefaultBuilder()
            .ConfigureServices(services => ConfigureServices(services, baseDir, logoPath))
            .Build();
        _host.Start();

        IServiceProvider services = _host.Services;
        Loc.Language = services.GetRequiredService<AppSettings>().Language;
        IoManager io = services.GetRequiredService<IoManager>();
        io.StatusChanged += (_, _) => AppErrors.Add(Loc.T(io.IsConnected ? "set.conn.ok" : io.StatusText));
        io.Start();

        var mainWindow = services.GetRequiredService<MainWindow>();
        MainViewModel vm = services.GetRequiredService<MainViewModel>();
        CameraManager cameras = services.GetRequiredService<CameraManager>();

        // Fire-and-forget: a dead camera must not block the operator screen.
        _ = Task.Run(async () =>
        {
            try
            {
                await cameras.StartAllAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                AppErrors.Add($"Camera: {ex.Message}");
                vm.SetCameraStatus($"Camera: {ex.Message}");
            }
        });

        mainWindow.Icon = TryLoadAppIcon();
        MainWindow = mainWindow;
        MainWindow.ContentRendered += async (_, _) =>
        {
            if (_updates is null || !_updates.IsInstalled)
                return;

            if (!await _updates.CheckAndDownloadAsync())
                return;

            var answer = MessageBox.Show(
                $"MYG VisionQC v{_updates.PendingVersion} indirildi.\n\nŞimdi kurulup uygulama yeniden başlatılsın mı?\nHayır derseniz güncelleme uygulama kapatıldığında kurulur.",
                "MYG VisionQC — Güncelleme",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (answer == MessageBoxResult.Yes)
            {
                _updates.ApplyAndRestart();
                return;
            }

            _updates.ApplyOnExit();
        };
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
            ShutdownHardware(_host.Services);

        _host?.Dispose();
        base.OnExit(e);
    }

    /// <summary>
    /// Graceful shutdown: stop the engine (no new cycles), drive all outputs to 0, stop the cameras.
    /// Runs on a worker thread with a bounded wait so a dead device cannot hang the window close.
    /// </summary>
    private static void ShutdownHardware(IServiceProvider services)
    {
        try
        {
            Task.Run(async () =>
            {
                services.GetService<InspectionEngine>()?.Dispose();
                await services.GetRequiredService<IoManager>()
                    .WriteAsync(new Outputs(false, false, false, false)).ConfigureAwait(false);
                await services.GetRequiredService<CameraManager>().StopAllAsync().ConfigureAwait(false);
            }).Wait(TimeSpan.FromSeconds(5));
        }
        catch (Exception ex)
        {
            AppErrors.Add($"Shutdown: {ex.Message}");
            // Best effort during exit; the host disposal follows.
        }
    }

    private static void ConfigureServices(IServiceCollection services, string baseDir, string logoPath)
    {
        string settingsPath = Path.Combine(baseDir, "settings.json");
        string recipesDir = Path.Combine(baseDir, RecipeStore.DefaultFolder);
        string samplesDir = Path.Combine(baseDir, "samples");

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(_ => LoadSettings(settingsPath));
        services.AddSingleton(_ => new RecipeStore(recipesDir));
        services.AddSingleton(_ => MeasurementRegistry.CreateDefault());

        // Active recipe is loaded once at startup; the camera manager and engine are built from it.
        services.AddSingleton(sp => LoadActiveRecipe(
            sp.GetRequiredService<RecipeStore>(), sp.GetRequiredService<AppSettings>()));
        services.AddSingleton(sp => new CameraManager(
            sp.GetRequiredService<Recipe>(),
            sp.GetRequiredService<AppSettings>().CameraMode,
            Path.Combine(samplesDir, sp.GetRequiredService<AppSettings>().ActiveRecipe)));

        services.AddSingleton(sp => new IoManager(sp.GetRequiredService<AppSettings>()));
        services.AddSingleton<IOutputDevice>(sp => new IoManagerOutput(sp.GetRequiredService<IoManager>()));

        services.AddSingleton<KeyboardScannerInput>();
        services.AddSingleton<IExternalInput>(sp => sp.GetRequiredService<KeyboardScannerInput>());

        services.AddSingleton(_ => new ResultLogger(baseDir, SavePng));

        services.AddSingleton(sp =>
        {
            CameraManager cameras = sp.GetRequiredService<CameraManager>();
            return new InspectionEngine(
                index => new StillImageCameraSource(
                    cameras.Get(index)
                        ?? throw new InvalidOperationException($"Camera {index} is not part of the active recipe."),
                    // Resolved per grab: MainViewModel depends on the engine, so it cannot be injected here.
                    () => sp.GetRequiredService<MainViewModel>().TestImage),
                sp.GetRequiredService<IOutputDevice>(),
                sp.GetRequiredService<MeasurementRegistry>(),
                sp.GetRequiredService<AppSettings>(),
                sp.GetRequiredService<IExternalInput>(),
                sp.GetRequiredService<ResultLogger>(),
                sp.GetRequiredService<TimeProvider>())
            {
                Recipe = sp.GetRequiredService<Recipe>(),
            };
        });

        services.AddSingleton(sp => new MainViewModel(
            sp.GetRequiredService<InspectionEngine>(),
            sp.GetRequiredService<IoManager>(),
            sp.GetRequiredService<KeyboardScannerInput>(),
            sp.GetRequiredService<Recipe>(),
            logoPath));
        // A fresh SettingsViewModel per opening; SettingsWindow disposes it on close.
        services.AddSingleton<Func<SettingsViewModel>>(sp => () => new SettingsViewModel(
            sp.GetRequiredService<AppSettings>(),
            settingsPath,
            sp.GetRequiredService<RecipeStore>(),
            sp.GetRequiredService<InspectionEngine>(),
            sp.GetRequiredService<IoManager>(),
            sp.GetRequiredService<ResultLogger>(),
            sp.GetRequiredService<CameraManager>()));
        services.AddSingleton<MainWindow>();
    }

    /// <summary>
    /// Loads the active recipe. Missing/unreadable file or zero cameras falls back to "Demo"; if that is
    /// unusable too, an in-memory recipe with camera 0 and no ROIs is used so the app still opens.
    /// On fallback <see cref="AppSettings.ActiveRecipe"/> is updated in memory only (not saved).
    /// </summary>
    private static Recipe LoadActiveRecipe(RecipeStore store, AppSettings settings)
    {
        const string fallbackName = "Demo";

        Recipe? recipe = TryLoad(store, settings.ActiveRecipe);
        if (recipe is not null)
            return recipe;

        settings.ActiveRecipe = fallbackName;
        recipe = TryLoad(store, fallbackName);
        if (recipe is not null)
            return recipe;

        return new Recipe
        {
            Name = fallbackName,
            Cameras = new List<CameraConfig> { new() { Index = 0 } },
        };
    }

    private static Recipe? TryLoad(RecipeStore store, string name)
    {
        try
        {
            Recipe recipe = store.Load(name);
            return recipe.Cameras.Count > 0 ? recipe : null;
        }
        catch (Exception ex)
        {
            AppErrors.Add($"{name}: {ex.Message}");
            return null;
        }
    }

    internal static ImageSource? TryLoadAppIcon()
    {
        try
        {
            var resource = Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/myg-visionqc.ico", UriKind.Absolute));
            if (resource is null)
                return null;

            using Stream stream = resource.Stream;
            BitmapFrame icon = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            icon.Freeze();
            return icon;
        }
        catch (Exception ex)
        {
            AppErrors.Add($"Icon: {ex.Message}");
            // A missing optional icon must never prevent the operator or settings window from opening.
            return null;
        }
    }

    /// <summary>Loads settings.json; writes the defaults to disk when the file does not exist yet.</summary>
    private static AppSettings LoadSettings(string path)
    {
        AppSettings settings = JsonStore.Load<AppSettings>(path);
        if (!File.Exists(path))
            JsonStore.Save(path, settings);
        return settings;
    }

    /// <summary>Writes a grayscale or RGB24 frame as PNG (used by the result logger for NOK frames).</summary>
    private static void SavePng(GrayImage image, string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        BitmapSource bitmap = image.Rgb is { } rgb
            ? BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Rgb24, null, rgb, image.Width * 3)
            : BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Gray8, null, image.Pixels, image.Width);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>Creates the placeholder logo (256x256 PNG) on first run when it is missing.</summary>
    private static void EnsureLogo(string path)
    {
        if (File.Exists(path))
            return;

        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0x2D, 0x8C, 0xFF)), null,
                new Rect(0, 0, 256, 256), 40, 40);

            var text = new FormattedText("MYG", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 88, Brushes.White, 1.0);
            dc.DrawText(text, new Point((256 - text.Width) / 2, (256 - text.Height) / 2));
        }

        var bitmap = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream stream = File.Create(path);
        encoder.Save(stream);
    }
}

/// <summary>Adapts <see cref="IoManager"/> to the engine's <see cref="IOutputDevice"/> contract.</summary>
internal sealed class IoManagerOutput : IOutputDevice
{
    private readonly IoManager _io;

    public IoManagerOutput(IoManager io)
    {
        _io = io ?? throw new ArgumentNullException(nameof(io));
        _io.StartPressed += (_, e) => StartPressed?.Invoke(this, e);
        _io.ResetPressed += (_, e) => ResetPressed?.Invoke(this, e);
    }

    public string Name => "IoManager";

    public bool IsConnected => _io.IsConnected;

    public async Task<bool> ConnectAsync()
    {
        await _io.ReconnectPassAsync().ConfigureAwait(false);
        return _io.IsConnected;
    }

    public Task WriteAsync(Outputs o) => _io.WriteAsync(o);

    public event EventHandler? StartPressed;

    public event EventHandler? ResetPressed;
}
