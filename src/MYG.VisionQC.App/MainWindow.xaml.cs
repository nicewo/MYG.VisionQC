using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using MYG.VisionQC.App.Services;
using MYG.VisionQC.App.ViewModels;
using MYG.VisionQC.Camera;
using MYG.VisionQC.Core.Camera;
using MYG.VisionQC.Core.Engine;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;
using MYG.VisionQC.Core.Storage;

namespace MYG.VisionQC.App;

/// <summary>
/// Operator screen (SPEC S5). Keys: Space start, R reset (both via <see cref="KeyboardScannerInput"/>,
/// so scanner bursts containing them are not treated as operator keys), F2 settings, F11 fullscreen.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly KeyboardScannerInput _input;
    private readonly CameraManager _cameras;
    private readonly InspectionEngine _engine;
    private readonly AppSettings _settings;
    private readonly Recipe _recipe;
    private readonly Func<SettingsViewModel> _createSettingsViewModel;
    private readonly List<int> _cameraIndexes;
    private readonly object _outcomeGate = new();
    private readonly List<RoiOutcome> _outcomes = new();
    private int _activePosition;
    private SettingsWindow? _settingsWindow;
    private RoiPickService? _picker;

    public MainWindow(MainViewModel vm, KeyboardScannerInput input, CameraManager cameras,
        InspectionEngine engine, AppSettings settings, Recipe recipe,
        Func<SettingsViewModel> createSettingsViewModel)
    {
        _createSettingsViewModel = createSettingsViewModel ?? throw new ArgumentNullException(nameof(createSettingsViewModel));
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _cameras = cameras ?? throw new ArgumentNullException(nameof(cameras));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _recipe = recipe ?? throw new ArgumentNullException(nameof(recipe));
        InitializeComponent();
        DataContext = _vm;

        TextInput += (_, e) => _input.HandleText(e.Text.Length > 0 ? e.Text[0] : '\0');

        _cameraIndexes = _cameras.Sources.Select(s => s.Index).OrderBy(i => i).ToList();
        foreach (ICameraSource source in _cameras.Sources)
            source.FrameArrived += OnFrameArrived;
        _engine.RoiResultProduced += OnRoiResultProduced;
        _engine.StateChanged += OnEngineStateChanged;
        ApplyActiveCamera();
        _vm.RefreshBranding(_settings.Branding);
        ApplyProductName(_recipe);

        Closed += (_, _) =>
        {
            foreach (ICameraSource source in _cameras.Sources)
                source.FrameArrived -= OnFrameArrived;
            _engine.RoiResultProduced -= OnRoiResultProduced;
            _engine.StateChanged -= OnEngineStateChanged;
            _vm.Dispose();
        };
    }

    private int ActiveCameraIndex => _cameraIndexes.Count > 0 ? _cameraIndexes[_activePosition] : 0;

    private void ApplyActiveCamera()
    {
        int index = ActiveCameraIndex;
        // While Settings is open the overlay belongs to the ROI editor.
        if (_picker is null)
        {
            CameraHost.Rois = _engine.Recipe.Rois.Where(r => r.CameraIndex == index).ToList();
            CameraHost.SetResults(null);
        }
        CameraHost.SetFrame(null);
        CameraHost.Refresh();
        _vm.CameraLabel = _cameraIndexes.Count > 1
            ? $"{Loc.T("ui.camera")} {_activePosition + 1}/{_cameraIndexes.Count}"
            : string.Empty;
    }

    private void OnFrameArrived(object? sender, GrayImage frame)
    {
        if (sender is ICameraSource source && source.Index == ActiveCameraIndex)
            CameraHost.SetFrame(frame);
    }

    private void OnRoiResultProduced(Roi roi, GrayImage image, MeasurementResult result)
    {
        IReadOnlyList<RoiOutcome> snapshot;
        lock (_outcomeGate)
        {
            _outcomes.Add(new RoiOutcome(roi, result, 0));
            snapshot = _outcomes.Where(o => o.Roi.CameraIndex == ActiveCameraIndex).ToList();
        }

        if (_picker is null)
            CameraHost.SetResults(snapshot);
    }

    private void OnEngineStateChanged(object? sender, EventArgs e)
    {
        // A new cycle starts from a clean overlay; results stay visible until the next start.
        if (_engine.State is EngineState.Started)
        {
            lock (_outcomeGate) _outcomes.Clear();
            CameraHost.SetResults(null);
        }
    }

    /// <summary>Clock click cycles the active camera (SPEC S5).</summary>
    private void Clock_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_cameraIndexes.Count < 2 || _picker is not null)
            return;

        _activePosition = (_activePosition + 1) % _cameraIndexes.Count;
        ApplyActiveCamera();
    }

    private async void Photo_Click(object sender, RoutedEventArgs e)
    {
        ICameraSource? source = _cameras.Get(ActiveCameraIndex);
        if (source is null)
            return;

        try
        {
            // Save what is on screen: the test image while one is loaded.
            GrayImage? frame = _vm.TestImage ?? await GetLatestFrame(source);
            if (frame is null)
            {
                _vm.SetCameraStatus($"{Loc.T("ui.photo")}: {Loc.T("ui.camera")} {source.Index} {Loc.T("ui.timeout")}");
                return;
            }

            string path = Path.Combine(AppContext.BaseDirectory, "captures",
                $"{DateTime.Now:yyyyMMdd_HHmmss}_cam{source.Index}.png");
            SavePng(frame, path);
            _vm.SetCameraStatus(string.Empty);
        }
        catch (Exception ex)
        {
            AppErrors.Add($"{Loc.T("ui.photo")}: {ex.Message}");
            _vm.SetCameraStatus($"{Loc.T("ui.photo")}: {ex.Message}");
        }
    }

    /// <summary>Loads a PNG that replaces the live camera (display and cycles) until "Live" is pressed.</summary>
    private void TestImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = $"{Loc.T("ui.image_files")} (*.png)|*.png" };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            _vm.TestImage = LoadImage(dialog.FileName);
            ClearResults();
            _vm.SetCameraStatus(string.Empty);
        }
        catch (Exception ex)
        {
            AppErrors.Add($"{Loc.T("ui.test_image")}: {ex.Message}");
            _vm.SetCameraStatus($"{Loc.T("ui.test_image")}: {ex.Message}");
        }
    }

    private void Live_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.TestImage is null)
            return;

        _vm.TestImage = null;
        ClearResults();
    }

    private void ClearResults()
    {
        lock (_outcomeGate) _outcomes.Clear();
        CameraHost.SetResults(null);
    }

    private static GrayImage LoadImage(string path)
    {
        using FileStream stream = File.OpenRead(path);
        BitmapFrame decoded = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var converted = new FormatConvertedBitmap(decoded, PixelFormats.Rgb24, null, 0);
        var rgb = new byte[converted.PixelWidth * converted.PixelHeight * 3];
        converted.CopyPixels(rgb, converted.PixelWidth * 3, 0);
        return GrayImage.FromRgb24(converted.PixelWidth, converted.PixelHeight, rgb);
    }

    /// <summary>Fresh frame of <paramref name="source"/> or null after a 2 s timeout.</summary>
    private static async Task<GrayImage?> GetLatestFrame(ICameraSource source)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            return await source.GrabFreshAsync(cts.Token);
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
        {
            return null;
        }
    }

    private static void SavePng(GrayImage image, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        BitmapSource bitmap = image.Rgb is { } rgb
            ? BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Rgb24, null, rgb, image.Width * 3)
            : BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Gray8, null, image.Pixels, image.Width);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>
    /// Asks for the admin password; unlocks admin features (Photo) for this session on success.
    /// No password set = nothing is asked.
    /// </summary>
    private bool PromptAdminPassword()
    {
        if (_vm.IsAdmin)
            return true;

        if (!_settings.HasAdminPassword)
        {
            _vm.IsAdmin = true;
            return true;
        }

        var dialog = new Window
        {
            Title = Loc.T("set.pw.title"),
            Width = 400,
            Height = 200,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = (Brush)FindResource("BrushPanel"),
        };

        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock { Text = Loc.T("set.pw.prompt"), FontSize = 16, Margin = new Thickness(0, 0, 0, 8) });
        var box = new PasswordBox { FontSize = 18, Margin = new Thickness(0, 0, 0, 8) };
        panel.Children.Add(box);
        var error = new TextBlock { Foreground = (Brush)FindResource("BrushNok"), Margin = new Thickness(0, 0, 0, 8) };
        panel.Children.Add(error);

        var ok = new Button { Content = Loc.T("set.ok"), MinWidth = 100, IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right };
        ok.Click += (_, _) =>
        {
            if (PasswordHasher.Verify(box.Password, _settings.AdminPasswordHash))
            {
                dialog.DialogResult = true;
            }
            else
            {
                error.Text = Loc.T("set.pw.wrong");
                box.Clear();
            }
        };
        panel.Children.Add(ok);

        dialog.Content = panel;
        dialog.Loaded += (_, _) => box.Focus();
        if (dialog.ShowDialog() != true)
            return false;

        _vm.IsAdmin = true;
        return true;
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                // Completes a scanner line; not handled so other controls still see Enter.
                _input.HandleEnter();
                return;
            case Key.F2:
                if (PromptAdminPassword())
                    OpenSettings();
                break;
            case Key.Escape:
                // Cancels a pending ROI "AL"; otherwise Esc does nothing.
                _picker?.Cancel();
                break;
            case Key.F11:
                ToggleFullscreen();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void TopBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleFullscreen();
            return;
        }

        if (WindowState == WindowState.Maximized)
            WindowState = WindowState.Normal;

        DragMove();
    }

    private void Logo_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Logo click is an operator start trigger (SPEC S1 step 1); do not start a window drag from it.
        e.Handled = true;
        _vm.StartCycleCommand.Execute(null);
    }

    private void ToggleFullscreen()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    /// <summary>
    /// Opens the non-modal Settings window (UI spec U2), or activates the open one.
    /// Caller has already verified the admin password (if one is set).
    /// </summary>
    private void OpenSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        SettingsViewModel? viewModel = null;
        try
        {
            viewModel = _createSettingsViewModel();
            viewModel.Saved += OnSettingsSaved;
            _picker = new RoiPickService(CameraHost, () => _vm.TestImage, _cameras.Get, ShowCameraForEdit);
            var window = new SettingsWindow(viewModel, _picker) { Owner = this };
            window.Icon = App.TryLoadAppIcon();
            window.Closed += (_, _) => OnSettingsClosed();
            _settingsWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            _picker?.Stop();
            viewModel?.Dispose();
            OnSettingsClosed();
            AppErrors.Add($"Settings: {ex.Message}");
            MessageBox.Show(
                $"{Loc.T("ui.settings_failed")}\n\n{ex}",
                $"MYG VisionQC — {Loc.T("ui.settings_title")}",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void OnSettingsClosed()
    {
        _settingsWindow = null;
        _picker = null;
        ApplyActiveCamera();
        _vm.RefreshBranding(_settings.Branding);
    }

    private void OnSettingsSaved()
    {
        _vm.RefreshBranding(_settings.Branding);
        ApplyProductName(_engine.Recipe);
        ClearResults();
    }

    private void ApplyProductName(Recipe recipe)
    {
        string name = string.IsNullOrWhiteSpace(recipe.DisplayName) ? recipe.Name : recipe.DisplayName;
        if (!string.IsNullOrWhiteSpace(name))
            _vm.ProductName = name;
    }

    /// <summary>Shows the camera whose ROIs are being edited.</summary>
    private void ShowCameraForEdit(int index)
    {
        int position = _cameraIndexes.IndexOf(index);
        if (position < 0 || position == _activePosition)
            return;

        _activePosition = position;
        ApplyActiveCamera();
    }
}
