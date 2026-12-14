using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MYG.VisionQC.Core.Engine;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.App.Controls;

/// <summary>
/// Live camera frame with ROI overlay and optional ROI editor (SPEC S5).
/// <see cref="SetFrame"/> / <see cref="SetResults"/> are thread-safe; rendering is throttled to 20 fps.
/// </summary>
public partial class CameraView : UserControl
{
    public static readonly DependencyProperty IsEditModeProperty = DependencyProperty.Register(
        nameof(IsEditMode), typeof(bool), typeof(CameraView),
        new PropertyMetadata(false, (d, e) => ((CameraView)d).OnEditModeChanged((bool)e.NewValue)));

    public static readonly DependencyProperty RoisProperty = DependencyProperty.Register(
        nameof(Rois), typeof(IList<Roi>), typeof(CameraView),
        new PropertyMetadata(null, (d, e) => ((CameraView)d).Adorner.Rois = (IList<Roi>?)e.NewValue));

    public static readonly DependencyProperty SelectedRoiProperty = DependencyProperty.Register(
        nameof(SelectedRoi), typeof(Roi), typeof(CameraView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, e) => ((CameraView)d).Adorner.SelectedRoi = (Roi?)e.NewValue));

    public static readonly DependencyProperty StillImageProperty = DependencyProperty.Register(
        nameof(StillImage), typeof(GrayImage), typeof(CameraView),
        new PropertyMetadata(null, (d, e) => ((CameraView)d).OnStillImageChanged()));

    private readonly DispatcherTimer _timer;
    private bool _stillPending;
    private readonly object _gate = new();
    private GrayImage? _pendingFrame;
    private IReadOnlyList<RoiOutcome>? _pendingResults;
    private bool _resultsPending;
    private WriteableBitmap? _bitmap;

    public CameraView()
    {
        InitializeComponent();

        Adorner.RoiChanged += (_, roi) => RoiChanged?.Invoke(this, roi);
        Adorner.SelectionChanged += (_, roi) => SetCurrentValue(SelectedRoiProperty, roi);
        Adorner.ImagePointChanged += (_, p) =>
            PosText.Text = IsEditMode && p is { } pt ? $"x: {(int)pt.X}  y: {(int)pt.Y}" : string.Empty;

        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) };
        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    /// <summary>Raised after the user finished moving/resizing a ROI (on mouse release).</summary>
    public event EventHandler<Roi>? RoiChanged;

    public bool IsEditMode
    {
        get => (bool)GetValue(IsEditModeProperty);
        set => SetValue(IsEditModeProperty, value);
    }

    /// <summary>ROIs to draw (typically the ones of this camera). Call <see cref="Refresh"/> after external edits.</summary>
    public IList<Roi>? Rois
    {
        get => (IList<Roi>?)GetValue(RoisProperty);
        set => SetValue(RoisProperty, value);
    }

    public Roi? SelectedRoi
    {
        get => (Roi?)GetValue(SelectedRoiProperty);
        set => SetValue(SelectedRoiProperty, value);
    }

    /// <summary>When set, this image is shown and live frames are ignored.</summary>
    public GrayImage? StillImage
    {
        get => (GrayImage?)GetValue(StillImageProperty);
        set => SetValue(StillImageProperty, value);
    }

    private void OnEditModeChanged(bool editing)
    {
        Adorner.IsEditMode = editing;
        // The position readout belongs to ROI editing; the operator screen shows none.
        if (!editing) PosText.Text = string.Empty;
    }

    private void OnStillImageChanged()
    {
        _stillPending = StillImage is not null;
        // Back to live: drop the still picture at once, even if the camera delivers nothing.
        if (StillImage is null) FrameImage.Source = null;
    }

    /// <summary>Queues the latest frame for display. Thread-safe; older unrendered frames are dropped.</summary>
    public void SetFrame(GrayImage? frame)
    {
        lock (_gate) _pendingFrame = frame;
    }

    /// <summary>Queues the latest cycle outcomes (null clears them to idle). Thread-safe.</summary>
    public void SetResults(IReadOnlyList<RoiOutcome>? outcomes)
    {
        lock (_gate)
        {
            _pendingResults = outcomes;
            _resultsPending = true;
        }
    }

    /// <summary>Requests a redraw of the overlay (e.g. ROI values edited elsewhere).</summary>
    public void Refresh() => Adorner.MarkDirty();

    private void Tick()
    {
        GrayImage? frame;
        IReadOnlyList<RoiOutcome>? results = null;
        bool hasResults;
        lock (_gate)
        {
            frame = _pendingFrame;
            _pendingFrame = null;
            hasResults = _resultsPending;
            if (hasResults) results = _pendingResults;
            _resultsPending = false;
        }

        if (StillImage is { } still)
        {
            frame = _stillPending ? still : null;
            _stillPending = false;
        }

        if (frame is not null)
        {
            _bitmap = GrayImageConverter.ToBitmap(frame, _bitmap);
            if (!ReferenceEquals(FrameImage.Source, _bitmap))
                FrameImage.Source = _bitmap;
            Adorner.SetImageSize(frame.Width, frame.Height);
        }

        if (hasResults) Adorner.Results = results;
        Adorner.FlushIfDirty();
    }
}
