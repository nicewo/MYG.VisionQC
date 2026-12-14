using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.App.ViewModels;

/// <summary>Entry of the function ComboBox.</summary>
public sealed record FunctionOption(MeasurementFunction Value, string Display);

/// <summary>One ROI row card. Edits go straight into the wrapped <see cref="Roi"/> (working copy).</summary>
public sealed partial class RoiRowViewModel : ObservableObject
{
    /// <summary>ComboBox order of UI spec U4 (old list order).</summary>
    private static readonly MeasurementFunction[] DisplayOrder =
    {
        MeasurementFunction.DarkCount, MeasurementFunction.BrightCount, MeasurementFunction.RedCount,
        MeasurementFunction.MaxBrightRun, MeasurementFunction.LeftEdgeRun, MeasurementFunction.TopEdgeRun,
        MeasurementFunction.EdgeAngleH, MeasurementFunction.EdgeAngleV, MeasurementFunction.TiltX100,
        MeasurementFunction.ReferenceAlign, MeasurementFunction.NotchLength, MeasurementFunction.BottomProbe,
        MeasurementFunction.VerticalGapMm, MeasurementFunction.GapRunR, MeasurementFunction.GapRunL,
        MeasurementFunction.SideAngleL, MeasurementFunction.SideAngleR, MeasurementFunction.Difference,
        MeasurementFunction.Qr, MeasurementFunction.ButtonWait, MeasurementFunction.ExternalQr,
    };

    public RoiRowViewModel(Roi roi)
    {
        Roi = roi ?? throw new ArgumentNullException(nameof(roi));
        Functions = DisplayOrder.Select(f => new FunctionOption(f, Loc.T($"fn.{f}"))).ToArray();
    }

    public Roi Roi { get; }

    public IReadOnlyList<FunctionOption> Functions { get; }

    /// <summary>ROI names selectable as A/B of the Difference function.</summary>
    public ObservableCollection<string> RoiNames { get; } = new();

    public ICommand? PickCommand { get; set; }
    public ICommand? DeleteCommand { get; set; }
    public ICommand? TeachCommand { get; set; }
    public ICommand? SelectCommand { get; set; }

    /// <summary>Raised (old name, new name) after the ROI was renamed.</summary>
    public event Action<string, string>? Renamed;

    [ObservableProperty]
    private int _no;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isPicking;

    [ObservableProperty]
    private string _liveValue = "-";

    /// <summary>Verdict of the last cycle; null before any.</summary>
    [ObservableProperty]
    private bool? _livePass;

    public string Name
    {
        get => Roi.Name;
        set
        {
            string old = Roi.Name;
            value ??= string.Empty;
            if (old == value) return;
            Roi.Name = value;
            OnPropertyChanged();
            Renamed?.Invoke(old, value);
        }
    }

    /// <summary>"RST" checkbox: checked = automatic reset after a fail.</summary>
    public bool AutoReset
    {
        get => !Roi.StopOnFail;
        set { Roi.StopOnFail = !value; OnPropertyChanged(); }
    }

    public int X
    {
        get => Roi.X;
        set { Roi.X = Math.Max(0, value); OnPropertyChanged(); }
    }

    public int Y
    {
        get => Roi.Y;
        set { Roi.Y = Math.Max(0, value); OnPropertyChanged(); }
    }

    public int Width
    {
        get => Roi.W;
        set { Roi.W = Math.Max(1, value); OnPropertyChanged(); }
    }

    public int Height
    {
        get => Roi.H;
        set { Roi.H = Math.Max(1, value); OnPropertyChanged(); }
    }

    /// <summary>Sets all four at once (drag / resize on the camera image).</summary>
    public void SetBounds(int x, int y, int w, int h)
    {
        Roi.X = x;
        Roi.Y = y;
        Roi.W = w;
        Roi.H = h;
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
        OnPropertyChanged(nameof(Width));
        OnPropertyChanged(nameof(Height));
    }

    public double Min
    {
        get => Roi.Min;
        set { Roi.Min = value; OnPropertyChanged(); }
    }

    public double Max
    {
        get => Roi.Max;
        set { Roi.Max = value; OnPropertyChanged(); }
    }

    public int Threshold
    {
        get => Roi.Threshold;
        set { Roi.Threshold = Math.Clamp(value, 0, 255); OnPropertyChanged(); }
    }

    public MeasurementFunction Function
    {
        get => Roi.Function;
        set
        {
            Roi.Function = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsQr));
            OnPropertyChanged(nameof(IsNotch));
            OnPropertyChanged(nameof(IsGap));
            OnPropertyChanged(nameof(IsDifference));
            OnPropertyChanged(nameof(IsAlign));
        }
    }

    public bool IsQr => Function is MeasurementFunction.Qr or MeasurementFunction.ExternalQr;
    public bool IsNotch => Function == MeasurementFunction.NotchLength;
    public bool IsGap => Function == MeasurementFunction.VerticalGapMm;
    public bool IsDifference => Function == MeasurementFunction.Difference;
    public bool IsAlign => Function == MeasurementFunction.ReferenceAlign;

    public string Expected { get => Param(); set => SetParam(value); }
    public string Base { get => Param(); set => SetNumber(value); }
    public string UmPerPx { get => Param(); set => SetNumber(value); }
    public string RefMm { get => Param(); set => SetNumber(value); }
    public string OffsetPx { get => Param(); set => SetNumber(value); }
    public string PxPerMm { get => Param(); set => SetNumber(value); }
    public string RefY1 { get => Param(); set => SetNumber(value); }
    public string RefY2 { get => Param(); set => SetNumber(value); }

    // A ComboBox writes null while its item list is being rebuilt; keep the stored value then.
    public string A { get => Param(); set { if (value is not null) SetParam(value); } }
    public string B { get => Param(); set { if (value is not null) SetParam(value); } }

    public void SetRoiNames(IEnumerable<string> names)
    {
        var wanted = names.Where(n => n != Name).Distinct().ToList();
        if (wanted.SequenceEqual(RoiNames)) return;

        RoiNames.Clear();
        foreach (string n in wanted)
            RoiNames.Add(n);
        OnPropertyChanged(nameof(A));
        OnPropertyChanged(nameof(B));
    }

    public void ShowResult(int value, bool pass)
    {
        LiveValue = value.ToString(CultureInfo.InvariantCulture);
        LivePass = pass;
    }

    private string Param([CallerMemberName] string key = "") =>
        Roi.Params.TryGetValue(key, out string? v) ? v : string.Empty;

    /// <summary>Measurements parse with the invariant culture, so a decimal comma is converted.</summary>
    private void SetNumber(string? value, [CallerMemberName] string key = "") =>
        SetParam(value?.Trim().Replace(',', '.'), key);

    /// <summary>Empty value removes the parameter (measurement default applies).</summary>
    private void SetParam(string? value, [CallerMemberName] string key = "")
    {
        if (string.IsNullOrEmpty(value))
            Roi.Params.Remove(key);
        else
            Roi.Params[key] = value;
        OnPropertyChanged(key);
    }
}
