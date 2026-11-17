using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
    private readonly RecipeStore _store;
    private List<(Roi Roi, int X, int Y, int W, int H)>? _roiSnapshot;
    private readonly List<int> _cameraIndexes;
    private readonly object _outcomeGate = new();
    private readonly List<RoiOutcome> _outcomes = new();
    private int _activePosition;

    public MainWindow(MainViewModel vm, KeyboardScannerInput input, CameraManager cameras,
        InspectionEngine engine, AppSettings settings, Recipe recipe, RecipeStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _cameras = cameras ?? throw new ArgumentNullException(nameof(cameras));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _recipe = recipe ?? throw new ArgumentNullException(nameof(recipe));
        InitializeComponent();
        RoiEditButton.Content = Loc.T("ui.roi_edit");

        DataContext = _vm;

        TextInput += (_, e) => _input.HandleText(e.Text.Length > 0 ? e.Text[0] : '\0');

        _cameraIndexes = _cameras.Sources.Select(s => s.Index).OrderBy(i => i).ToList();
        foreach (ICameraSource source in _cameras.Sources)
            source.FrameArrived += OnFrameArrived;
        _engine.RoiResultProduced += OnRoiResultProduced;
        _engine.StateChanged += OnEngineStateChanged;
        ApplyActiveCamera();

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
        CameraHost.Rois = _recipe.Rois.Where(r => r.CameraIndex == index).ToList();
        CameraHost.SetFrame(null);
        CameraHost.SetResults(null);
        CameraHost.Refresh();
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
        if (_cameraIndexes.Count < 2)
            return;

        _activePosition = (_activePosition + 1) % _cameraIndexes.Count;
        ApplyActiveCamera();
    }

    /// <summary>
    /// Admin ROI edit toggle. On → drag/resize enabled (geometry snapshot taken). Off → confirm dialog;
    /// Yes saves the active recipe, No restores the snapshot.
    /// </summary>
    private void RoiEdit_Click(object sender, RoutedEventArgs e)
    {
        bool on = RoiEditButton.IsChecked == true;
        if (on)
        {
            if (_engine.State is not EngineState.Ready)
            {
                RoiEditButton.IsChecked = false;
                _vm.SetCameraStatus(Loc.T("ui.roi_save_busy"));
                return;
            }

            _roiSnapshot = _recipe.Rois.Select(r => (r, r.X, r.Y, r.W, r.H)).ToList();
            CameraHost.IsEditMode = true;
            RoiEditButton.Content = Loc.T("ui.roi_edit_done");
            return;
        }

        if (_engine.State is not EngineState.Ready)
        {
            // Keep editing; saving mid-cycle is not allowed.
            RoiEditButton.IsChecked = true;
            _vm.SetCameraStatus(Loc.T("ui.roi_save_busy"));
            return;
        }

        MessageBoxResult answer = MessageBox.Show(this, Loc.T("ui.roi_save_confirm"), Loc.T("ui.roi_save_title"),
            MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (answer == MessageBoxResult.Yes)
        {
            try
            {
                if (string.IsNullOrEmpty(_recipe.Name))
                    _recipe.Name = _settings.ActiveRecipe;
                _store.Save(_recipe);
                _vm.SetCameraStatus(string.Empty);
            }
            catch (Exception ex)
            {
                // Keep the edits on screen so nothing is lost; operator can retry.
                RoiEditButton.IsChecked = true;
                _vm.SetCameraStatus($"{Loc.T("ui.roi_save_failed")}: {ex.Message}");
                return;
            }
        }
        else if (_roiSnapshot is not null)
        {
            foreach (var (roi, x, y, w, h) in _roiSnapshot)
            {
                roi.X = x;
                roi.Y = y;
                roi.W = w;
                roi.H = h;
            }
        }

        _roiSnapshot = null;
        CameraHost.IsEditMode = false;
        CameraHost.Refresh();
        RoiEditButton.Content = Loc.T("ui.roi_edit");
    }

    private async void Photo_Click(object sender, RoutedEventArgs e)
    {
        ICameraSource? source = _cameras.Get(ActiveCameraIndex);
        if (source is null)
            return;

        try
        {
            GrayImage? frame = await GetLatestFrame(source);
            if (frame is null)
            {
                _vm.SetCameraStatus($"Photo: camera {source.Index} timeout");
                return;
            }

            string path = Path.Combine(AppContext.BaseDirectory, "captures",
                $"{DateTime.Now:yyyyMMdd_HHmmss}_cam{source.Index}.png");
            SavePng(frame, path);
            _vm.SetCameraStatus(string.Empty);
        }
        catch (Exception ex)
        {
            _vm.SetCameraStatus($"Photo: {ex.Message}");
        }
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

    /// <summary>Asks for the admin password; unlocks admin features (Photo) for this session on success.</summary>
    private bool PromptAdminPassword()
    {
        if (_vm.IsAdmin)
            return true;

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
                    OpenSettingsStub();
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

    /// <summary>Stub until the password-protected Settings window (SPEC S5) is implemented.</summary>
    private void OpenSettingsStub()
    {
        var dialog = new Window
        {
            Title = Loc.T("ui.settings_title"),
            Width = 480,
            Height = 220,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = (Brush)FindResource("BrushPanel"),
        };

        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock
        {
            Text = Loc.T("ui.settings_stub"),
            TextWrapping = TextWrapping.Wrap,
            FontSize = 18,
            Margin = new Thickness(0, 0, 0, 24),
        });

        var close = new Button
        {
            Content = Loc.T("ui.close"),
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 120,
            IsCancel = true,
            IsDefault = true,
        };
        close.Click += (_, _) => dialog.Close();
        panel.Children.Add(close);

        dialog.Content = panel;
        dialog.ShowDialog();
    }
}
