using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MYG.VisionQC.Camera;
using MYG.VisionQC.Core.Camera;
using MYG.VisionQC.Core.Engine;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Io;
using MYG.VisionQC.Core.Models;
using MYG.VisionQC.Core.Storage;
using MYG.VisionQC.Io;

namespace MYG.VisionQC.App.ViewModels;

/// <summary>One key/value row of a ROI's function parameters (SPEC S2 Params).</summary>
public sealed class ParamItem
{
    public string Key { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;
}

/// <summary>
/// Settings window state (SPEC S5). Settings are edited on the shared <see cref="AppSettings"/> instance;
/// the recipe is edited on a copy loaded from disk and only reaches the engine on <see cref="SaveCommand"/>.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private const int ResultRowCount = 50;

    private readonly AppSettings _settings;
    private readonly string _settingsPath;
    private readonly RecipeStore _store;
    private readonly InspectionEngine _engine;
    private readonly IoManager _io;
    private readonly ResultLogger _logger;
    private readonly CameraManager _cameras;

    private Recipe _working = new();
    private Roi? _paramOwner;
    private int? _frameIndex;
    private ICameraSource? _frameSource;

    public SettingsViewModel(
        AppSettings settings,
        string settingsPath,
        RecipeStore store,
        InspectionEngine engine,
        IoManager io,
        ResultLogger logger,
        CameraManager cameras)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settingsPath = settingsPath ?? throw new ArgumentNullException(nameof(settingsPath));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _io = io ?? throw new ArgumentNullException(nameof(io));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cameras = cameras ?? throw new ArgumentNullException(nameof(cameras));

        RecipeNames = new ObservableCollection<string>(_store.List());
        FunctionValues = Enum.GetValues<MeasurementFunction>();
        CameraModes = Enum.GetValues<CameraMode>();
        Languages = new[] { "tr", "en" };

        string active = _settings.ActiveRecipe;
        if (!RecipeNames.Contains(active))
            RecipeNames.Add(active);

        IoStatus = IoStatusText();
        RefreshResults();
        SelectedRecipeName = active; // loads the working copy via OnSelectedRecipeNameChanged
    }

    /// <summary>Live settings object (General, Delays, PLC, UART bindings).</summary>
    public AppSettings Settings => _settings;

    public IReadOnlyList<MeasurementFunction> FunctionValues { get; }

    public IReadOnlyList<CameraMode> CameraModes { get; }

    public IReadOnlyList<string> Languages { get; }

    public ObservableCollection<string> RecipeNames { get; }

    [ObservableProperty]
    private string? _selectedRecipeName;

    [ObservableProperty]
    private string _newRecipeName = string.Empty;

    [ObservableProperty]
    private ObservableCollection<Roi> _roiItems = new();

    [ObservableProperty]
    private ObservableCollection<CameraConfig> _cameraItems = new();

    [ObservableProperty]
    private Roi? _selectedRoi;

    [ObservableProperty]
    private List<Roi> _selectedCameraRois = new();

    [ObservableProperty]
    private ObservableCollection<ParamItem> _paramItems = new();

    [ObservableProperty]
    private ParamItem? _selectedParam;

    [ObservableProperty]
    private IReadOnlyList<ResultRecord> _resultItems = Array.Empty<ResultRecord>();

    [ObservableProperty]
    private string _ioStatus = string.Empty;

    [ObservableProperty]
    private string _statusText = string.Empty;

    /// <summary>Frames of the camera shown in the ROI editor. Raised on the camera thread.</summary>
    public event Action<GrayImage>? FrameReceived;

    partial void OnSelectedRecipeNameChanged(string? value)
    {
        if (!string.IsNullOrEmpty(value))
            LoadRecipe(value);
    }

    partial void OnRoiItemsChanged(ObservableCollection<Roi> value)
    {
        value.CollectionChanged += (_, _) => RefreshCameraView();
        RefreshCameraView();
    }

    partial void OnSelectedRoiChanged(Roi? value)
    {
        SyncParams();
        _paramOwner = value;
        ParamItems = new ObservableCollection<ParamItem>(
            value?.Params.Select(kv => new ParamItem { Key = kv.Key, Value = kv.Value })
            ?? Enumerable.Empty<ParamItem>());
        RefreshCameraView();
    }

    /// <summary>Recomputes the ROIs and camera for the ROI editor. Call after ROI camera/field edits in the grid.</summary>
    public void RefreshCameraView()
    {
        int index = SelectedRoi?.CameraIndex ?? CameraItems.FirstOrDefault()?.Index ?? 0;
        SelectedCameraRois = RoiItems.Where(r => r.CameraIndex == index).ToList();
        AttachCamera(index);
    }

    private void LoadRecipe(string name)
    {
        SyncParams();
        _working = _store.Load(name);
        _working.Name = name;
        RoiItems = new ObservableCollection<Roi>(_working.Rois);
        CameraItems = new ObservableCollection<CameraConfig>(_working.Cameras);
        SelectedRoi = null;
    }

    /// <summary>Writes the param grid back into the selected ROI.</summary>
    public void SyncParams()
    {
        if (_paramOwner is null)
            return;

        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (ParamItem p in ParamItems)
        {
            string key = (p.Key ?? string.Empty).Trim();
            if (key.Length > 0)
                dict[key] = p.Value ?? string.Empty;
        }
        _paramOwner.Params = dict;
    }

    [RelayCommand]
    private void AddRoi()
    {
        var roi = new Roi
        {
            Name = NextRoiName(),
            CameraIndex = SelectedRoi?.CameraIndex ?? CameraItems.FirstOrDefault()?.Index ?? 0,
            X = 0,
            Y = 0,
            W = 50,
            H = 50,
        };
        RoiItems.Add(roi);
        SelectedRoi = roi;
    }

    [RelayCommand]
    private void RemoveRoi()
    {
        Roi? roi = SelectedRoi;
        if (roi is null)
            return;

        SelectedRoi = null;
        RoiItems.Remove(roi);
    }

    [RelayCommand]
    private void MoveRoiUp()
    {
        int index = SelectedRoi is null ? -1 : RoiItems.IndexOf(SelectedRoi);
        if (index > 0)
            RoiItems.Move(index, index - 1);
    }

    [RelayCommand]
    private void MoveRoiDown()
    {
        int index = SelectedRoi is null ? -1 : RoiItems.IndexOf(SelectedRoi);
        if (index >= 0 && index < RoiItems.Count - 1)
            RoiItems.Move(index, index + 1);
    }

    [RelayCommand]
    private void AddParam() => ParamItems.Add(new ParamItem());

    [RelayCommand]
    private void RemoveParam()
    {
        if (SelectedParam is not null)
            ParamItems.Remove(SelectedParam);
    }

    /// <summary>Copies the first camera's resolution to every camera of the working recipe.</summary>
    [RelayCommand]
    private void ApplyCameraSizeToAll()
    {
        if (CameraItems.Count == 0)
            return;

        CameraConfig first = CameraItems[0];
        foreach (CameraConfig cam in CameraItems)
        {
            cam.Width = first.Width;
            cam.Height = first.Height;
        }
    }

    [RelayCommand]
    private void NewRecipe()
    {
        string name = (NewRecipeName ?? string.Empty).Trim();
        if (!IsValidRecipeName(name))
        {
            StatusText = Loc.T("set.recipe.invalid");
            return;
        }
        if (_store.List().Contains(name))
        {
            StatusText = Loc.T("set.recipe.exists");
            return;
        }

        var recipe = new Recipe { Name = name };
        recipe.Cameras.Add(new CameraConfig { Index = 0 });
        try
        {
            _store.Save(recipe);
        }
        catch (Exception ex)
        {
            StatusText = ex.Message;
            return;
        }

        RecipeNames.Add(name);
        NewRecipeName = string.Empty;
        SelectedRecipeName = name;
    }

    [RelayCommand]
    private void CopyRecipe()
    {
        string source = SelectedRecipeName ?? string.Empty;
        string name = (NewRecipeName ?? string.Empty).Trim();
        if (!IsValidRecipeName(name))
        {
            StatusText = Loc.T("set.recipe.invalid");
            return;
        }
        if (_store.List().Contains(name))
        {
            StatusText = Loc.T("set.recipe.exists");
            return;
        }

        try
        {
            _store.Copy(source, name);
        }
        catch (Exception ex)
        {
            StatusText = ex.Message;
            return;
        }

        RecipeNames.Add(name);
        NewRecipeName = string.Empty;
        SelectedRecipeName = name;
    }

    /// <summary>Writes settings.json and the edited recipe; reloads the engine when the recipe is the active one.</summary>
    [RelayCommand]
    private void Save()
    {
        if (_engine.State is EngineState.Started or EngineState.Scanning or EngineState.Waiting)
        {
            StatusText = Loc.T("set.busy");
            return;
        }

        SyncParams();
        string name = SelectedRecipeName ?? _working.Name;
        _working.Name = name;
        _working.Rois = RoiItems.ToList();
        _working.Cameras = CameraItems.ToList();

        try
        {
            _store.Save(_working);
            JsonStore.Save(_settingsPath, _settings);
        }
        catch (Exception ex)
        {
            StatusText = ex.Message;
            return;
        }

        Loc.Language = _settings.Language;
        if (!RecipeNames.Contains(name))
            RecipeNames.Add(name);

        bool reloaded = name == _settings.ActiveRecipe;
        if (reloaded)
            _engine.Recipe = _store.Load(name);

        StatusText = Loc.T(reloaded ? "set.saved_reloaded" : "set.saved");
    }

    [RelayCommand]
    private async Task ConnectIoAsync()
    {
        await _io.ReconnectPassAsync().ConfigureAwait(true);
        IoStatus = IoStatusText();
    }

    /// <summary>Writes all outputs OFF once (safe test pattern) and reports the link state.</summary>
    [RelayCommand]
    private async Task TestIoAsync()
    {
        await _io.WriteAsync(new Outputs(false, false, false, false)).ConfigureAwait(true);
        IoStatus = IoStatusText();
        StatusText = Loc.T(_io.IsConnected ? "set.conn.test_ok" : "set.conn.test_fail");
    }

    [RelayCommand]
    private void RefreshResults() => ResultItems = _logger.GetRecent(ResultRowCount);

    [RelayCommand]
    private void OpenLog()
    {
        string path = _logger.LogFilePathFor(DateTime.Now);
        if (!File.Exists(path))
        {
            StatusText = Loc.T("set.res.nolog");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusText = ex.Message;
        }
    }

    public void Dispose() => DetachCamera();

    private string IoStatusText() =>
        string.Join("   ", _io.Devices.Select(d =>
            $"{d.Name}: {(d.IsConnected ? Loc.T("set.conn.ok") : Loc.T("set.conn.down"))}"));

    private string NextRoiName()
    {
        int n = RoiItems.Count + 1;
        string name;
        do
        {
            name = $"ROI{n++}";
        }
        while (RoiItems.Any(r => r.Name == name));
        return name;
    }

    private static bool IsValidRecipeName(string name) =>
        name.Length > 0 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    private void AttachCamera(int index)
    {
        if (_frameIndex == index)
            return;

        DetachCamera();
        _frameIndex = index;
        _frameSource = _cameras.Get(index);
        if (_frameSource is not null)
            _frameSource.FrameArrived += OnFrame;
    }

    private void DetachCamera()
    {
        if (_frameSource is not null)
            _frameSource.FrameArrived -= OnFrame;
        _frameSource = null;
        _frameIndex = null;
    }

    private void OnFrame(object? sender, GrayImage frame) => FrameReceived?.Invoke(frame);
}
