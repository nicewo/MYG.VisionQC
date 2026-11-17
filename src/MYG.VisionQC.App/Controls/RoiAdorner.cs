using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MYG.VisionQC.Core.Engine;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.App.Controls;

/// <summary>
/// Transparent layer drawn over the camera image: ROI rectangles, labels, measurement overlays,
/// and (in edit mode) selection, move and 8-handle resize. Redraws are requested via <see cref="MarkDirty"/>
/// and executed by the owning <see cref="CameraView"/> timer (throttle).
/// </summary>
public sealed class RoiAdorner : FrameworkElement
{
    public const int MinRoiSize = 8;
    private const double HandleSize = 8;

    // Handle order: TL, T, TR, R, BR, B, BL, L. Values are fractions of the rectangle.
    private static readonly (double Fx, double Fy)[] HandleDefs =
    {
        (0, 0), (0.5, 0), (1, 0), (1, 0.5), (1, 1), (0.5, 1), (0, 1), (0, 0.5),
    };

    private static readonly Brush FallbackOk = Frozen(0x2E, 0xCC, 0x71);
    private static readonly Brush FallbackNok = Frozen(0xE7, 0x4C, 0x3C);
    private static readonly Brush FallbackIdle = Frozen(0x2D, 0x8C, 0xFF);
    private static readonly Brush FallbackOrange = Frozen(0xFF, 0x8A, 0x00);
    private static readonly Brush LabelBack = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0));

    private IList<Roi>? _rois;
    private IReadOnlyList<RoiOutcome>? _results;
    private int _imgW;
    private int _imgH;
    private bool _isEditMode;
    private Roi? _selected;
    private volatile bool _dirty = true;

    // Drag state.
    private Roi? _dragRoi;
    private int _dragHandle = -1; // -1 = move
    private Point _dragStart;
    private (int X, int Y, int W, int H) _dragOrig;
    private bool _dragChanged;

    public RoiAdorner()
    {
        ClipToBounds = true;
        Focusable = false;
        IsHitTestVisible = true;
    }

    public event EventHandler<Roi>? RoiChanged;
    public event EventHandler<Roi?>? SelectionChanged;

    /// <summary>Mouse position in image pixels, or null when outside the image / left the control.</summary>
    public event EventHandler<Point?>? ImagePointChanged;

    public IList<Roi>? Rois
    {
        get => _rois;
        set { _rois = value; MarkDirty(); }
    }

    public IReadOnlyList<RoiOutcome>? Results
    {
        get => _results;
        set { _results = value; MarkDirty(); }
    }

    public bool IsEditMode
    {
        get => _isEditMode;
        set
        {
            _isEditMode = value;
            if (!value) { EndDrag(); Cursor = null; }
            MarkDirty();
        }
    }

    public Roi? SelectedRoi
    {
        get => _selected;
        set { if (!ReferenceEquals(_selected, value)) { _selected = value; MarkDirty(); } }
    }

    public void SetImageSize(int w, int h)
    {
        if (w == _imgW && h == _imgH) return;
        _imgW = w;
        _imgH = h;
        MarkDirty();
    }

    public void MarkDirty() => _dirty = true;

    /// <summary>Invalidates the visual when something changed since the last call. Call from the UI thread.</summary>
    public void FlushIfDirty()
    {
        if (!_dirty) return;
        _dirty = false;
        InvalidateVisual();
    }

    // ---- geometry ----

    private (double Scale, double Ox, double Oy) Fit()
    {
        if (_imgW <= 0 || _imgH <= 0 || ActualWidth <= 0 || ActualHeight <= 0) return (0, 0, 0);
        double s = Math.Min(ActualWidth / _imgW, ActualHeight / _imgH);
        return (s, (ActualWidth - _imgW * s) / 2, (ActualHeight - _imgH * s) / 2);
    }

    private Point ToImage(Point p)
    {
        var (s, ox, oy) = Fit();
        return s <= 0 ? new Point(-1, -1) : new Point((p.X - ox) / s, (p.Y - oy) / s);
    }

    private Rect ToScreen(double x, double y, double w, double h)
    {
        var (s, ox, oy) = Fit();
        return new Rect(ox + x * s, oy + y * s, w * s, h * s);
    }

    private Rect RoiRect(Roi r) => ToScreen(r.X, r.Y, r.W, r.H);

    private static Rect HandleRect(Rect rc, int i)
    {
        var (fx, fy) = HandleDefs[i];
        return new Rect(rc.X + rc.Width * fx - HandleSize / 2, rc.Y + rc.Height * fy - HandleSize / 2, HandleSize, HandleSize);
    }

    // ---- rendering ----

    private Brush Res(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

    private Brush ColorBrush(OverlayColor c) => c switch
    {
        OverlayColor.Ok => Res("BrushOk", FallbackOk),
        OverlayColor.Nok => Res("BrushNok", FallbackNok),
        OverlayColor.Edge => Res("BrushOrange", FallbackOrange),
        _ => Res("BrushAccent", FallbackIdle),
    };

    protected override void OnRender(DrawingContext dc)
    {
        var rois = _rois;
        var (scale, ox, oy) = Fit();
        if (rois is null || scale <= 0) return;

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var results = _results;

        foreach (var roi in rois.ToArray())
        {
            RoiOutcome? outcome = results?.FirstOrDefault(o => ReferenceEquals(o.Roi, roi));
            Brush brush = outcome is null
                ? Res("BrushAccent", FallbackIdle)
                : outcome.Result.Pass ? Res("BrushOk", FallbackOk) : Res("BrushNok", FallbackNok);

            Rect rc = RoiRect(roi);
            bool selected = _isEditMode && ReferenceEquals(roi, _selected);
            dc.DrawRectangle(null, new Pen(brush, selected ? 3 : 2), rc);

            if (outcome is not null)
                DrawOverlay(dc, roi, outcome, scale, ox, oy, dpi);

            string label = outcome is null ? roi.Name : $"{roi.Name}: {outcome.Result.Value}";
            DrawLabel(dc, label, brush, rc.X, rc.Y, dpi);
        }

        if (_isEditMode && _selected is { } sel && rois.Contains(sel))
        {
            Rect rc = RoiRect(sel);
            var fill = Res("BrushText", Brushes.White);
            var pen = new Pen(Brushes.Black, 1);
            for (int i = 0; i < HandleDefs.Length; i++)
                dc.DrawRectangle(fill, pen, HandleRect(rc, i));
        }
    }

    private void DrawLabel(DrawingContext dc, string text, Brush brush, double x, double y, double dpi)
    {
        if (string.IsNullOrEmpty(text)) return;
        var ft = MakeText(text, brush, 14, dpi);
        double ty = y - ft.Height - 2;
        if (ty < 0) ty = y + 2; // keep inside the view when ROI touches the top edge
        dc.DrawRectangle(LabelBack, null, new Rect(x, ty, ft.Width + 6, ft.Height));
        dc.DrawText(ft, new Point(x + 3, ty));
    }

    private void DrawOverlay(DrawingContext dc, Roi roi, RoiOutcome outcome, double scale, double ox, double oy, double dpi)
    {
        foreach (object prim in outcome.Result.Overlay.ToArray())
        {
            switch (prim)
            {
                case OLine l:
                    dc.DrawLine(new Pen(ColorBrush(l.Color), 1.5),
                        new Point(ox + (roi.X + l.X1) * scale, oy + (roi.Y + l.Y1) * scale),
                        new Point(ox + (roi.X + l.X2) * scale, oy + (roi.Y + l.Y2) * scale));
                    break;
                case OPoint p:
                    dc.DrawEllipse(ColorBrush(p.Color), null,
                        new Point(ox + (roi.X + p.X) * scale, oy + (roi.Y + p.Y) * scale), 3, 3);
                    break;
                case OText t:
                    dc.DrawText(MakeText(t.Text, ColorBrush(t.Color), 13, dpi),
                        new Point(ox + (roi.X + t.X) * scale, oy + (roi.Y + t.Y) * scale));
                    break;
            }
        }
    }

    private static FormattedText MakeText(string text, Brush brush, double size, double dpi)
        => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), size, brush, dpi);

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(Color.FromRgb(r, g, b));
        br.Freeze();
        return br;
    }

    // ---- interaction ----

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point pos = e.GetPosition(this);
        Point ip = ToImage(pos);
        bool inside = ip.X >= 0 && ip.Y >= 0 && ip.X < _imgW && ip.Y < _imgH;
        ImagePointChanged?.Invoke(this, inside ? ip : null);

        if (!_isEditMode) return;

        if (_dragRoi is not null)
        {
            ApplyDrag(ip);
            return;
        }

        int h = HitHandle(pos);
        Cursor = h >= 0 ? HandleCursor(h) : HitRoi(pos) is not null ? Cursors.SizeAll : null;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        ImagePointChanged?.Invoke(this, null);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!_isEditMode || _rois is null) return;

        Point pos = e.GetPosition(this);
        Roi? target;
        int handle = HitHandle(pos);
        if (handle >= 0)
        {
            target = _selected;
        }
        else
        {
            target = HitRoi(pos);
            if (!ReferenceEquals(target, _selected))
            {
                _selected = target;
                SelectionChanged?.Invoke(this, target);
            }
        }

        MarkDirty();
        if (target is null) return;

        _dragRoi = target;
        _dragHandle = handle;
        _dragStart = ToImage(pos);
        _dragOrig = (target.X, target.Y, target.W, target.H);
        _dragChanged = false;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragRoi is null) return;

        Roi roi = _dragRoi;
        bool changed = _dragChanged;
        EndDrag();
        if (changed) RoiChanged?.Invoke(this, roi);
    }

    private void EndDrag()
    {
        _dragRoi = null;
        _dragHandle = -1;
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    private void ApplyDrag(Point ip)
    {
        Roi roi = _dragRoi!;
        int dx = (int)Math.Round(ip.X - _dragStart.X);
        int dy = (int)Math.Round(ip.Y - _dragStart.Y);
        var o = _dragOrig;

        int x0 = o.X, y0 = o.Y, x1 = o.X + o.W, y1 = o.Y + o.H;

        if (_dragHandle < 0)
        {
            int nx = Math.Clamp(o.X + dx, 0, Math.Max(0, _imgW - o.W));
            int ny = Math.Clamp(o.Y + dy, 0, Math.Max(0, _imgH - o.H));
            x0 = nx; y0 = ny; x1 = nx + o.W; y1 = ny + o.H;
        }
        else
        {
            var (fx, fy) = HandleDefs[_dragHandle];
            if (fx == 0) x0 = Math.Clamp(o.X + dx, 0, x1 - MinRoiSize);
            else if (fx == 1) x1 = Math.Clamp(x1 + dx, x0 + MinRoiSize, _imgW);
            if (fy == 0) y0 = Math.Clamp(o.Y + dy, 0, y1 - MinRoiSize);
            else if (fy == 1) y1 = Math.Clamp(y1 + dy, y0 + MinRoiSize, _imgH);
        }

        if (roi.X != x0 || roi.Y != y0 || roi.W != x1 - x0 || roi.H != y1 - y0)
        {
            roi.X = x0; roi.Y = y0; roi.W = x1 - x0; roi.H = y1 - y0;
            _dragChanged = true;
            MarkDirty();
        }
    }

    private int HitHandle(Point pos)
    {
        if (_selected is null || _rois is null || !_rois.Contains(_selected)) return -1;
        Rect rc = RoiRect(_selected);
        for (int i = 0; i < HandleDefs.Length; i++)
        {
            Rect hr = HandleRect(rc, i);
            hr.Inflate(2, 2);
            if (hr.Contains(pos)) return i;
        }
        return -1;
    }

    /// <summary>Topmost (last drawn) ROI under the point.</summary>
    private Roi? HitRoi(Point pos)
    {
        if (_rois is null) return null;
        for (int i = _rois.Count - 1; i >= 0; i--)
            if (RoiRect(_rois[i]).Contains(pos)) return _rois[i];
        return null;
    }

    private static Cursor HandleCursor(int i) => i switch
    {
        0 or 4 => Cursors.SizeNWSE,
        2 or 6 => Cursors.SizeNESW,
        1 or 5 => Cursors.SizeNS,
        _ => Cursors.SizeWE,
    };

    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
        => new PointHitTestResult(this, hitTestParameters.HitPoint); // always hit-testable: mouse position readout works outside edit mode too
}
