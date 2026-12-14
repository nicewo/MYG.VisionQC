using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.App.ViewModels;

/// <summary>Entry of the camera device ComboBox.</summary>
public sealed record CameraDevice(int Index, string Display);

/// <summary>One "Kamera n" inner tab, or the trailing "+" tab (<see cref="IsAddTab"/>).</summary>
public sealed partial class CameraTabViewModel : ObservableObject
{
    private static readonly string[] StandardResolutions =
        { "640×480", "800×600", "1280×720", "1280×960", "1920×1080" };

    /// <summary>The "+" tab.</summary>
    public CameraTabViewModel()
    {
        IsAddTab = true;
        Config = new CameraConfig();
        Title = "+";
        Resolutions = StandardResolutions;
    }

    public CameraTabViewModel(CameraConfig config, int position)
    {
        Config = config ?? throw new ArgumentNullException(nameof(config));
        Title = $"{Loc.T("ui.camera")} {position}";

        string current = $"{config.Width}×{config.Height}";
        Resolutions = StandardResolutions.Contains(current)
            ? StandardResolutions
            : StandardResolutions.Append(current).ToArray();
    }

    public bool IsAddTab { get; }

    public CameraConfig Config { get; }

    public string Title { get; }

    public IReadOnlyList<string> Resolutions { get; }

    public ObservableCollection<CameraDevice> Devices { get; } = new();

    public ObservableCollection<RoiRowViewModel> Rows { get; } = new();

    public int DeviceIndex => Config.Index;

    public string Resolution
    {
        get => $"{Config.Width}×{Config.Height}";
        set
        {
            string[] parts = (value ?? string.Empty).Split('×');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int w) || !int.TryParse(parts[1], out int h))
                return;
            Config.Width = w;
            Config.Height = h;
            OnPropertyChanged();
        }
    }

    /// <summary>Exposure / gain / focus / white balance stored in the recipe ("-" = driver default).</summary>
    public string PropertiesText =>
        $"Exp {Show(Config.Exposure)}   Gain {Show(Config.Gain)}   Focus {Show(Config.Focus)}   WB {Show(Config.WhiteBalance)}";

    public void RefreshProperties() => OnPropertyChanged(nameof(PropertiesText));

    public void SetDevices(IEnumerable<int> indexes)
    {
        foreach (int i in indexes.Append(Config.Index).Distinct())
        {
            if (Devices.Any(d => d.Index == i)) continue;

            int at = 0;
            while (at < Devices.Count && Devices[at].Index < i) at++;
            Devices.Insert(at, new CameraDevice(i, $"{i} — {Loc.T("ui.camera")} {i}"));
        }
        OnPropertyChanged(nameof(DeviceIndex));
    }

    public void Add(RoiRowViewModel row)
    {
        Rows.Add(row);
        Renumber();
    }

    public void Remove(RoiRowViewModel row)
    {
        Rows.Remove(row);
        Renumber();
    }

    /// <summary>Drag reorder: <paramref name="row"/> takes the place of <paramref name="target"/>.</summary>
    public bool Move(RoiRowViewModel row, RoiRowViewModel target)
    {
        int from = Rows.IndexOf(row), to = Rows.IndexOf(target);
        if (from < 0 || to < 0 || from == to) return false;

        Rows.Move(from, to);
        Renumber();
        return true;
    }

    private void Renumber()
    {
        for (int i = 0; i < Rows.Count; i++)
            Rows[i].No = i + 1;
    }

    private static string Show(int? v) => v?.ToString() ?? "-";
}
