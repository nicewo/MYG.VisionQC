using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using MYG.VisionQC.App.Controls;
using MYG.VisionQC.App.ViewModels;
using MYG.VisionQC.Core.Camera;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.App.Services;

/// <summary>
/// ROI editing on the operator camera view while Settings is open: numbered overlay, drag/resize and
/// "AL" (ROI follows the mouse until clicked; Esc cancels). The overlay uses proxy ROIs so the labels can
/// carry the row number; every change is copied back to the settings row.
/// </summary>
public sealed class RoiPickService
{
    private readonly CameraView _view;
    private readonly Func<GrayImage?> _testImage;
    private readonly Func<int, ICameraSource?> _camera;
    private readonly Action<int> _showCamera;
    private readonly List<(Roi Proxy, RoiRowViewModel Row)> _items = new();

    private RoiRowViewModel? _picking;
    private (int X, int Y) _original;
    private bool _active;

    public RoiPickService(CameraView view, Func<GrayImage?> testImage, Func<int, ICameraSource?> camera,
        Action<int> showCamera)
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));
        _testImage = testImage ?? throw new ArgumentNullException(nameof(testImage));
        _camera = camera ?? throw new ArgumentNullException(nameof(camera));
        _showCamera = showCamera ?? throw new ArgumentNullException(nameof(showCamera));
    }

    /// <summary>The user selected a ROI on the camera image.</summary>
    public event Action<RoiRowViewModel>? Selected;

    public bool IsPicking => _picking is not null;

    /// <summary>Pixel size of the picture on the operator view, or null before the first frame.</summary>
    public (int Width, int Height)? ImageSize =>
        _view.FrameImage.Source is BitmapSource b ? (b.PixelWidth, b.PixelHeight) : null;

    public void Start()
    {
        if (_active) return;
        _active = true;
        _view.IsEditMode = true;
        _view.SetResults(null);
        _view.PreviewMouseLeftButtonDown += OnPreviewMouseDown;
        // handledEventsToo: these run after the adorner has processed its own drag.
        _view.AddHandler(UIElement.MouseMoveEvent, (MouseEventHandler)OnMouseMove, true);
        _view.AddHandler(UIElement.MouseLeftButtonDownEvent, (MouseButtonEventHandler)OnMouseDown, true);
        _view.RoiChanged += OnRoiChanged;
    }

    public void Stop()
    {
        if (!_active) return;
        Cancel();
        _active = false;
        _view.PreviewMouseLeftButtonDown -= OnPreviewMouseDown;
        _view.RemoveHandler(UIElement.MouseMoveEvent, (MouseEventHandler)OnMouseMove);
        _view.RemoveHandler(UIElement.MouseLeftButtonDownEvent, (MouseButtonEventHandler)OnMouseDown);
        _view.RoiChanged -= OnRoiChanged;
        _items.Clear();
        _view.SelectedRoi = null;
        _view.Rois = null;
        _view.IsEditMode = false;
    }

    /// <summary>Replaces the overlay with the ROIs of one camera.</summary>
    public void Show(int cameraIndex, IEnumerable<RoiRowViewModel> rows, RoiRowViewModel? selected)
    {
        if (!_active) return;
        _showCamera(cameraIndex);
        _items.Clear();
        foreach (RoiRowViewModel row in rows)
            _items.Add((new Roi(), row));
        Sync();
        _view.Rois = _items.Select(i => i.Proxy).ToList();
        Select(selected);
    }

    public void Select(RoiRowViewModel? row)
    {
        if (!_active) return;
        _view.SelectedRoi = _items.FirstOrDefault(i => ReferenceEquals(i.Row, row)).Proxy;
        _view.Refresh();
    }

    /// <summary>Copies row values into the overlay (after edits in the settings window).</summary>
    public void Sync()
    {
        foreach (var (proxy, row) in _items)
        {
            proxy.Name = $"{row.No} {row.Name}";
            proxy.X = row.X;
            proxy.Y = row.Y;
            proxy.W = row.Width;
            proxy.H = row.Height;
        }
        _view.Refresh();
    }

    public void BeginPick(RoiRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        Cancel();
        _picking = row;
        _original = (row.X, row.Y);
        row.IsPicking = true;
        Select(row);
    }

    /// <summary>Esc: stops following and restores the old X/Y.</summary>
    public void Cancel()
    {
        if (_picking is not { } row) return;
        _picking = null;
        row.IsPicking = false;
        row.X = _original.X;
        row.Y = _original.Y;
        Sync();
    }

    /// <summary>Test image if one is loaded, else a fresh frame of the camera; null on timeout or unknown camera.</summary>
    public async Task<GrayImage?> GrabFrameAsync(int cameraIndex)
    {
        if (_testImage() is { } still) return still;
        if (_camera(cameraIndex) is not { IsRunning: true } source) return null;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            return await source.GrabFreshAsync(cts.Token);
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException or InvalidOperationException)
        {
            AppErrors.Add($"Camera {cameraIndex}: {ex.Message}");
            return null;
        }
    }

    private void Follow(MouseEventArgs e)
    {
        if (_picking is not { } row || ImageSize is not { } size) return;

        double aw = _view.Adorner.ActualWidth, ah = _view.Adorner.ActualHeight;
        if (aw <= 0 || ah <= 0) return;

        // Same Uniform fit as the image and the adorner.
        double scale = Math.Min(aw / size.Width, ah / size.Height);
        Point p = e.GetPosition(_view.Adorner);
        double ix = (p.X - (aw - size.Width * scale) / 2) / scale;
        double iy = (p.Y - (ah - size.Height * scale) / 2) / scale;

        row.X = Math.Clamp((int)Math.Round(ix - row.Width / 2.0), 0, Math.Max(0, size.Width - row.Width));
        row.Y = Math.Clamp((int)Math.Round(iy - row.Height / 2.0), 0, Math.Max(0, size.Height - row.Height));
        Sync();
    }

    private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_picking is not { } row) return;
        Follow(e);
        _picking = null;
        row.IsPicking = false;
        e.Handled = true;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        var (proxy, row) = _items.FirstOrDefault(i => ReferenceEquals(i.Proxy, _view.SelectedRoi));
        if (proxy is not null)
            Selected?.Invoke(row);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_picking is not null)
            Follow(e);
        else if (e.LeftButton == MouseButtonState.Pressed)
            CopyBack();
    }

    private void OnRoiChanged(object? sender, Roi roi) => CopyBack();

    /// <summary>Writes the geometry of the dragged proxy back into its row.</summary>
    private void CopyBack()
    {
        var (proxy, row) = _items.FirstOrDefault(i => ReferenceEquals(i.Proxy, _view.SelectedRoi));
        if (proxy is null) return;
        if (proxy.X == row.X && proxy.Y == row.Y && proxy.W == row.Width && proxy.H == row.Height) return;

        row.SetBounds(proxy.X, proxy.Y, proxy.W, proxy.H);
    }
}
