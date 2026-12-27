using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using MYG.VisionQC.App.Services;
using MYG.VisionQC.Camera;
using MYG.VisionQC.Core.Engine;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Measurements;
using MYG.VisionQC.Core.Models;
using MYG.VisionQC.Core.Storage;
using MYG.VisionQC.Io;

namespace MYG.VisionQC.App.ViewModels;

/// <summary>One labelled bit of the PLC/UART live view.</summary>
public sealed partial class BitItem : ObservableObject
{
    public BitItem(string name) => Name = name;

    public string Name { get; }

    [ObservableProperty]
    private bool _isOn;
}

/// <summary>One row of the scan result grids.</summary>
public sealed record ScanRow(
    long Id, string Time, int Camera, int? RoiNo, string Name, bool Pass, double Min, int Value, double Max)
{
    public string Mark => Pass ? "✓" : "✗";
}

/// <summary>
/// Settings window state (UI spec U2). Settings are edited on the shared <see cref="AppSettings"/> instance;
/// the recipe is edited on a copy loaded from disk and only reaches the engine on <see cref="SaveCommand"/>.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private const int ResultRowCount = 50;
    private const int UartLogLines = 50;
    private const int LiveIntervalMs = 200;
    private const int NewRoiSize = 100;
    private const int InputFlashMs = 500;

    private static readonly Regex LogLine = new(
        @"^(\S+) cam=(\d+) roi=(.*) value=(-?\d+) min=(\S+) max=(\S+) pass=([01]) ms=\d+$", RegexOptions.Compiled);

    private readonly AppSettings _settings;
    private readonly string _settingsPath;
    private readonly RecipeStore _store;
    private readonly InspectionEngine _engine;
    private readonly IoManager _io;
    private readonly ResultLogger _logger;
    private readonly CameraManager _cameras;
    private readonly Dispatcher _dispatcher = Application.Current.Dispatcher;
    private readonly DispatcherTimer _liveTimer;
    private readonly UartDevice? _uart;
    private readonly Dictionary<string, Recipe> _recipeCache = new(StringComparer.OrdinalIgnoreCase);

    private Recipe _working = new();
    private IReadOnlyList<int> _deviceIndexes = Array.Empty<int>();
    private bool _liveBusy;
    private long _startSeen;
    private long _resetSeen;
    private bool _disposed;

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
        CameraModes = Enum.GetValues<CameraMode>();
        Languages = new[] { "tr", "en" };

        string active = _settings.ActiveRecipe;
        if (!RecipeNames.Contains(active))
            RecipeNames.Add(active);

        OutputBits = NewOutputBits();
        InputBits = NewInputBits();
        UartOutputBits = NewOutputBits();
        UartInputBits = NewInputBits();
        _liveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(LiveIntervalMs) };
        _liveTimer.Tick += OnLiveTick;

        _uart = _io.Devices.OfType<UartDevice>().FirstOrDefault();
        if (_uart is not null)
            _uart.BytesReceived += OnUartBytes;

        _engine.RoiResultProduced += OnRoiResult;
        _engine.StateChanged += OnEngineStateChanged;
        AppErrors.Sink.Changed += OnErrorsChanged;

        _ = ProbeCamerasAsync();
        RefreshPorts();
        SelectedRecipeName = active; // loads the working copy
        RefreshResults();
    }

    /// <summary>Live settings object (delays, PLC, UART, branding bindings).</summary>
    public AppSettings Settings => _settings;

    public IReadOnlyList<CameraMode> CameraModes { get; }

    public IReadOnlyList<string> Languages { get; }

    public ObservableCollection<string> RecipeNames { get; }

    /// <summary>"Kamera n" tabs followed by the "+" tab.</summary>
    public ObservableCollection<CameraTabViewModel> Cameras { get; } = new();

    [ObservableProperty]
    private CameraTabViewModel? _selectedCameraTab;

    [ObservableProperty]
    private RoiRowViewModel? _selectedRow;

    [ObservableProperty]
    private string? _selectedRecipeName;

    [ObservableProperty]
    private string _newRecipeName = string.Empty;

    [ObservableProperty]
    private string _statusText = string.Empty;

    /// <summary>Set by the window: ROI editing on the operator camera view.</summary>
    public RoiPickService? Picker { get; set; }

    /// <summary>The tab, its ROI list or their order changed: the camera overlay must be rebuilt.</summary>
    public event Action? OverlayChanged;

    /// <summary>A ROI value changed: the camera overlay must be updated in place.</summary>
    public event Action? RoiEdited;

    /// <summary>Settings or branding were saved: the operator screen must refresh.</summary>
    public event Action? Saved;

    private IEnumerable<CameraTabViewModel> RealTabs => Cameras.Where(t => !t.IsAddTab);

    private IEnumerable<RoiRowViewModel> AllRows => RealTabs.SelectMany(t => t.Rows);

    // ---- product / recipe ----

    public string DisplayName
    {
        get => _working.DisplayName;
        set { _working.DisplayName = value ?? string.Empty; OnPropertyChanged(); }
    }

    public int DefaultThreshold
    {
        get => _working.DefaultThreshold;
        set { _working.DefaultThreshold = Math.Clamp(value, 0, 255); OnPropertyChanged(); }
    }

    partial void OnSelectedRecipeNameChanged(string? value)
    {
        if (!string.IsNullOrEmpty(value))
            LoadRecipe(value);
    }

    private void LoadRecipe(string name)
    {
        Picker?.Cancel();
        try
        {
            _working = _store.Load(name);
        }
        catch (Exception ex)
        {
            Fail($"{name}: {ex.Message}");
            _working = new Recipe();
        }
        _working.Name = name;

        var configs = _working.Cameras.ToList();
        foreach (int index in _working.Rois.Select(r => r.CameraIndex).Distinct())
            if (configs.All(c => c.Index != index))
                configs.Add(new CameraConfig { Index = index });
        if (configs.Count == 0)
            configs.Add(new CameraConfig { Index = 0 });

        SelectedRow = null;
        Cameras.Clear();
        foreach (CameraConfig config in configs)
        {
            CameraTabViewModel tab = NewTab(config, Cameras.Count + 1);
            foreach (Roi roi in _working.Rois.Where(r => r.CameraIndex == config.Index))
                tab.Add(NewRow(roi));
            Cameras.Add(tab);
        }
        Cameras.Add(new CameraTabViewModel());
        RefreshRoiNames();
        ShowLastResults();
        SelectedCameraTab = Cameras[0];
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(DefaultThreshold));
    }

    [RelayCommand]
    private void NewRecipe()
    {
        if (!TryGetNewName(out string name))
            return;

        var recipe = new Recipe { Name = name };
        recipe.Cameras.Add(new CameraConfig { Index = 0 });
        AddRecipe(name, () => _store.Save(recipe));
    }

    [RelayCommand]
    private void CopyRecipe()
    {
        if (TryGetNewName(out string name))
            AddRecipe(name, () => _store.Copy(SelectedRecipeName ?? string.Empty, name));
    }

    private void AddRecipe(string name, Action write)
    {
        try
        {
            write();
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
            return;
        }

        RecipeNames.Add(name);
        NewRecipeName = string.Empty;
        SelectedRecipeName = name;
    }

    private bool TryGetNewName(out string name)
    {
        name = (NewRecipeName ?? string.Empty).Trim();
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            StatusText = Loc.T("set.recipe.invalid");
            return false;
        }
        if (_store.List().Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            StatusText = Loc.T("set.recipe.exists");
            return false;
        }
        return true;
    }

    /// <summary>Deletes the selected recipe file. The active product cannot be deleted.</summary>
    [RelayCommand]
    private void DeleteRecipe()
    {
        string? name = SelectedRecipeName;
        if (string.IsNullOrEmpty(name))
            return;
        if (string.Equals(name, _settings.ActiveRecipe, StringComparison.OrdinalIgnoreCase))
        {
            StatusText = Loc.T("set.recipe.delete_active");
            return;
        }
        if (!Confirm(string.Format(Loc.T("set.recipe.delete_confirm"), name)))
            return;

        try
        {
            // Same folder as the RecipeStore registered in App.
            File.Delete(Path.Combine(AppContext.BaseDirectory, RecipeStore.DefaultFolder, name + ".json"));
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
            return;
        }

        SelectedRecipeName = _settings.ActiveRecipe;
        RecipeNames.Remove(name);
    }

    /// <summary>Writes settings.json and the edited recipe, makes it the active product and reloads the engine.</summary>
    [RelayCommand]
    private void Save()
    {
        if (_engine.State is EngineState.Started or EngineState.Scanning or EngineState.Waiting)
        {
            StatusText = Loc.T("set.busy");
            return;
        }

        Picker?.Cancel();
        string name = SelectedRecipeName ?? _working.Name;
        _working.Name = name;
        _working.Cameras = RealTabs.Select(t => t.Config).ToList();
        _working.Rois = AllRows.Select(r => r.Roi).ToList();

        try
        {
            _store.Save(_working);
            _settings.ActiveRecipe = name;
            JsonStore.Save(_settingsPath, _settings);
            _engine.Recipe = _store.Load(name);
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
            return;
        }

        Loc.Language = _settings.Language;
        _recipeCache.Clear();
        bool restart = _working.Cameras.Any(c => _cameras.Get(c.Index) is null);
        StatusText = Loc.T("set.saved_reloaded") + (restart ? " " + Loc.T("set.restart") : string.Empty);
        Saved?.Invoke();
    }

    /// <summary>Sets a new admin password (persisted with the next Save).</summary>
    public bool ChangeAdminPassword(string password, string repeat)
    {
        if (string.IsNullOrEmpty(password) || password != repeat)
        {
            StatusText = Loc.T("set.pw.mismatch");
            return false;
        }

        SetAdminPasswordHash(PasswordHasher.Hash(password), "set.pw.changed");
        return true;
    }

    public bool HasAdminPassword => _settings.HasAdminPassword;

    public string AdminPasswordState => Loc.T(HasAdminPassword ? "set.pw.on" : "set.pw.off");

    /// <summary>Removes the admin password (persisted with the next Save); Settings then opens without asking.</summary>
    [RelayCommand]
    private void RemoveAdminPassword() => SetAdminPasswordHash(string.Empty, "set.pw.removed");

    private void SetAdminPasswordHash(string hash, string statusKey)
    {
        _settings.AdminPasswordHash = hash;
        OnPropertyChanged(nameof(HasAdminPassword));
        OnPropertyChanged(nameof(AdminPasswordState));
        StatusText = Loc.T(statusKey);
    }

    [RelayCommand]
    private void PickCustomerLogo()
    {
        var dialog = new OpenFileDialog { Filter = $"{Loc.T("ui.image_files")} (*.png)|*.png" };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            string target = Path.Combine(AppContext.BaseDirectory, "branding", "customer.png");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (!string.Equals(Path.GetFullPath(dialog.FileName), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                File.Copy(dialog.FileName, target, overwrite: true);
            StatusText = Loc.T("set.brand.logo_copied");
            Saved?.Invoke();
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
        }
    }

    // ---- cameras ----

    private CameraTabViewModel NewTab(CameraConfig config, int position)
    {
        var tab = new CameraTabViewModel(config, position);
        tab.SetDevices(_deviceIndexes);
        return tab;
    }

    /// <summary>
    /// Device list from <see cref="CameraProbe"/>. Probing an index that is already streaming can stop it,
    /// so with a live camera the indices 0..5 are offered without probing.
    /// </summary>
    private async Task ProbeCamerasAsync()
    {
        bool live = _cameras.Sources.Any(s => s is OpenCvCameraSource { IsRunning: true });
        try
        {
            _deviceIndexes = live ? Enumerable.Range(0, 6).ToList() : await Task.Run(CameraProbe.List);
        }
        catch (Exception ex)
        {
            AppErrors.Add($"Camera probe: {ex.Message}");
            return;
        }

        foreach (CameraTabViewModel tab in RealTabs)
            tab.SetDevices(_deviceIndexes);
    }

    /// <summary>Changes the device of a tab; its ROIs move with it.</summary>
    public void SetDevice(CameraTabViewModel tab, int index)
    {
        if (tab.Config.Index == index)
            return;
        if (RealTabs.Any(t => t.Config.Index == index))
        {
            StatusText = Loc.T("set.cam.in_use");
            tab.SetDevices(_deviceIndexes);
            return;
        }

        tab.Config.Index = index;
        foreach (RoiRowViewModel row in tab.Rows)
            row.Roi.CameraIndex = index;
        StatusText = Loc.T("set.restart");
        OverlayChanged?.Invoke();
    }

    partial void OnSelectedCameraTabChanged(CameraTabViewModel? value)
    {
        Picker?.Cancel();
        if (value is null)
            return;
        if (value.IsAddTab)
        {
            // Deferred: the TabControl ignores a selection change made while it is still selecting.
            _dispatcher.BeginInvoke(new Action(AddCamera));
            return;
        }

        SelectedRow = null;
        OverlayChanged?.Invoke();
    }

    private void AddCamera()
    {
        if (SelectedCameraTab is not { IsAddTab: true })
            return;

        int index = 0;
        while (RealTabs.Any(t => t.Config.Index == index))
            index++;

        CameraTabViewModel tab = NewTab(new CameraConfig { Index = index }, RealTabs.Count() + 1);
        Cameras.Insert(Cameras.Count - 1, tab);
        SelectedCameraTab = tab;
        StatusText = Loc.T("set.restart");
    }

    private OpenCvCameraSource? RealCamera(int index)
    {
        if (_cameras.Get(index) is OpenCvCameraSource { IsRunning: true } source)
            return source;

        StatusText = Loc.T("set.cam.no_real");
        return null;
    }

    [RelayCommand]
    private void DriverSettings()
    {
        if (SelectedCameraTab is { IsAddTab: false } tab && RealCamera(tab.Config.Index) is { } camera)
            StatusText = camera.ShowDriverSettings() ? string.Empty : Loc.T("set.cam.failed");
    }

    [RelayCommand]
    private void ReadCamera()
    {
        if (SelectedCameraTab is not { IsAddTab: false } tab || RealCamera(tab.Config.Index) is not { } camera)
            return;

        StatusText = Loc.T(camera.ReadProperties(tab.Config) ? "set.cam.read" : "set.cam.failed");
        tab.RefreshProperties();
    }

    /// <summary>Applies the recipe values to the camera; with Shift the values go to all cameras.</summary>
    [RelayCommand]
    private void ApplyCamera()
    {
        if (SelectedCameraTab is not { IsAddTab: false } source)
            return;

        var targets = new List<CameraTabViewModel> { source };
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            targets = RealTabs.ToList();
            foreach (CameraTabViewModel tab in targets)
            {
                tab.Config.Exposure = source.Config.Exposure;
                tab.Config.Gain = source.Config.Gain;
                tab.Config.Focus = source.Config.Focus;
                tab.Config.WhiteBalance = source.Config.WhiteBalance;
                tab.RefreshProperties();
            }
        }

        bool ok = true;
        foreach (CameraTabViewModel tab in targets)
            ok &= RealCamera(tab.Config.Index)?.ApplyProperties(tab.Config) == true;
        StatusText = Loc.T(ok ? "set.cam.applied" : "set.cam.failed");
    }

    // ---- ROIs ----

    private RoiRowViewModel NewRow(Roi roi)
    {
        var row = new RoiRowViewModel(roi);
        row.SelectCommand = new RelayCommand(() => SelectedRow = row);
        row.DeleteCommand = new RelayCommand(() => DeleteRow(row));
        row.PickCommand = new RelayCommand(() =>
        {
            SelectedRow = row;
            Picker?.BeginPick(row);
        });
        row.TeachCommand = new AsyncRelayCommand(() => TeachAsync(row));
        row.PropertyChanged += OnRowChanged;
        row.Renamed += OnRowRenamed;
        return row;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RoiRowViewModel.Name) or nameof(RoiRowViewModel.X) or nameof(RoiRowViewModel.Y)
            or nameof(RoiRowViewModel.Width) or nameof(RoiRowViewModel.Height))
            RoiEdited?.Invoke();
    }

    /// <summary>Keeps Difference A/B references pointing to a renamed ROI.</summary>
    private void OnRowRenamed(string oldName, string newName)
    {
        // Remember the referencing rows before the name lists are rebuilt.
        var usesA = AllRows.Where(r => r.A == oldName).ToList();
        var usesB = AllRows.Where(r => r.B == oldName).ToList();

        // Name lists first: the ComboBoxes must contain the new name before it is selected.
        RefreshRoiNames();
        if (oldName.Length == 0 || newName.Length == 0)
            return;

        foreach (RoiRowViewModel row in usesA) row.A = newName;
        foreach (RoiRowViewModel row in usesB) row.B = newName;
    }

    private void RefreshRoiNames()
    {
        var names = AllRows.Select(r => r.Name).ToList();
        foreach (RoiRowViewModel row in AllRows)
            row.SetRoiNames(names);
    }

    partial void OnSelectedRowChanged(RoiRowViewModel? oldValue, RoiRowViewModel? newValue)
    {
        if (oldValue is not null) oldValue.IsSelected = false;
        if (newValue is not null) newValue.IsSelected = true;
        Picker?.Select(newValue);
    }

    /// <summary>New 100×100 ROI at the image centre of the selected camera.</summary>
    [RelayCommand]
    private void AddRoi()
    {
        if (SelectedCameraTab is not { IsAddTab: false } tab)
            return;

        var (width, height) = Picker?.ImageSize ?? (tab.Config.Width, tab.Config.Height);
        int n = AllRows.Count() + 1;
        while (AllRows.Any(r => r.Name == $"ROI{n}"))
            n++;

        RoiRowViewModel row = NewRow(new Roi
        {
            Name = $"ROI{n}",
            CameraIndex = tab.Config.Index,
            X = Math.Max(0, (width - NewRoiSize) / 2),
            Y = Math.Max(0, (height - NewRoiSize) / 2),
            W = NewRoiSize,
            H = NewRoiSize,
            Threshold = DefaultThreshold,
        });
        tab.Add(row);
        RefreshRoiNames();
        OverlayChanged?.Invoke();
        SelectedRow = row;
    }

    private void DeleteRow(RoiRowViewModel row)
    {
        if (!Confirm(string.Format(Loc.T("set.roi.delete_confirm"), row.No, row.Name)))
            return;

        Picker?.Cancel();
        SelectedRow = null;
        foreach (CameraTabViewModel tab in RealTabs)
            if (tab.Rows.Contains(row))
                tab.Remove(row);
        RefreshRoiNames();
        OverlayChanged?.Invoke();
    }

    public void MoveRow(RoiRowViewModel dragged, RoiRowViewModel target)
    {
        if (SelectedCameraTab?.Move(dragged, target) == true)
            OverlayChanged?.Invoke();
    }

    /// <summary>ReferenceAlign: stores the points found on the current picture as the reference.</summary>
    private async Task TeachAsync(RoiRowViewModel row)
    {
        GrayImage? frame = Picker is null ? null : await Picker.GrabFrameAsync(row.Roi.CameraIndex);
        if (frame is null)
        {
            StatusText = Loc.T("set.teach.noframe");
            return;
        }

        MeasurementResult result = new ReferenceAlignMeasurement().Run(
            frame.Crop(row.X, row.Y, row.Width, row.Height),
            new MeasurementContext(row.Roi, new Dictionary<string, MeasurementResult>()));
        if (result.Value < 0 || result.Value2 is not >= 0)
        {
            StatusText = Loc.T("set.teach.notfound");
            return;
        }

        row.RefY1 = result.Value.ToString(CultureInfo.InvariantCulture);
        row.RefY2 = result.Value2.Value.ToString(CultureInfo.InvariantCulture);
        StatusText = Loc.T("set.teach.done");
    }

    private void OnRoiResult(Roi roi, GrayImage image, MeasurementResult result)
    {
        string name = roi.Name;
        int camera = roi.CameraIndex, value = result.Value;
        bool pass = result.Pass;
        _dispatcher.BeginInvoke(new Action(() => ShowResult(camera, name, value, pass)));
    }

    private void ShowResult(int camera, string name, int value, bool pass)
    {
        foreach (RoiRowViewModel row in AllRows)
            if (row.Roi.CameraIndex == camera && row.Name == name)
                row.ShowResult(value, pass);
    }

    private void ShowLastResults()
    {
        foreach (RoiOutcome o in _engine.LastCycle?.Outcomes ?? Enumerable.Empty<RoiOutcome>())
            ShowResult(o.Roi.CameraIndex, o.Roi.Name, o.Result.Value, o.Result.Pass);
    }

    private void OnEngineStateChanged(object? sender, EventArgs e)
    {
        // The result log is written just before the engine reports Ok / Nok.
        if (_engine.State is EngineState.Ok or EngineState.Nok)
            _dispatcher.BeginInvoke(new Action(RefreshResults));
    }

    // ---- PLC / UART ----

    [ObservableProperty]
    private bool _plcConnected;

    [ObservableProperty]
    private bool _uartConnected;

    [ObservableProperty]
    private IReadOnlyList<string> _ports = Array.Empty<string>();

    /// <summary>PLC live view: Lamp, Piston, Stamp, Aux (OutByte).</summary>
    public IReadOnlyList<BitItem> OutputBits { get; }

    /// <summary>PLC live view: Button, Reset (InByte).</summary>
    public IReadOnlyList<BitItem> InputBits { get; }

    /// <summary>UART: bits of the last byte sent from this window.</summary>
    public IReadOnlyList<BitItem> UartOutputBits { get; }

    /// <summary>UART: flashes when a button / reset character arrives.</summary>
    public IReadOnlyList<BitItem> UartInputBits { get; }

    private static BitItem[] NewOutputBits() => new[]
    {
        new BitItem(Loc.T("set.plc.lamp")), new BitItem(Loc.T("set.plc.piston")),
        new BitItem(Loc.T("set.plc.stamp")), new BitItem(Loc.T("set.plc.aux")),
    };

    private static BitItem[] NewInputBits() =>
        new[] { new BitItem(Loc.T("set.plc.start")), new BitItem(Loc.T("set.plc.reset")) };

    [RelayCommand]
    private void RefreshPorts()
    {
        try
        {
            // The configured port goes first so its exact spelling survives Distinct and stays selected.
            Ports = new[] { _settings.Uart.Port }
                .Concat(SerialPort.GetPortNames())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
        }
    }

    [RelayCommand]
    private async Task ConnectIoAsync()
    {
        await _io.ReconnectPassAsync().ConfigureAwait(true);
        UpdateConnectionState();
        StatusText = Loc.T(_io.IsConnected ? "set.conn.ok" : "set.conn.down");
    }

    /// <summary>Closes all device links and pauses auto-reconnect until Connect is pressed.</summary>
    [RelayCommand]
    private void DisconnectIo()
    {
        _io.Disconnect();
        UpdateConnectionState();
        StatusText = Loc.T("set.conn.disconnected");
    }

    private void UpdateConnectionState()
    {
        PlcConnected = _io.Devices.OfType<S7Device>().Any(d => d.IsConnected);
        UartConnected = _uart?.IsConnected == true;
    }

    /// <summary>Starts the 200 ms LED refresh. Call while the PLC/UART tab is visible.</summary>
    public void StartLiveView()
    {
        _liveTimer.Start();
        OnLiveTick(null, EventArgs.Empty);
    }

    public void StopLiveView() => _liveTimer.Stop();

    private async void OnLiveTick(object? sender, EventArgs e)
    {
        if (_liveBusy)
            return;
        _liveBusy = true;
        try
        {
            UpdateConnectionState();
            long now = Environment.TickCount64;
            UartInputBits[0].IsOn = _startSeen != 0 && now - _startSeen < InputFlashMs;
            UartInputBits[1].IsOn = _resetSeen != 0 && now - _resetSeen < InputFlashMs;

            S7Device? plc = _io.Devices.OfType<S7Device>().FirstOrDefault();
            byte outByte = 0, inByte = 0;
            bool ok = plc is not null && await Task.Run(() => plc.TryReadBytes(out outByte, out inByte));
            if (!_liveTimer.IsEnabled)
                return;

            PlcSettings p = _settings.Plc;
            SetBit(OutputBits[0], ok, outByte, p.LampBit);
            SetBit(OutputBits[1], ok, outByte, p.PistonBit);
            SetBit(OutputBits[2], ok, outByte, p.StampBit);
            SetBit(OutputBits[3], ok, outByte, p.AuxBit);
            SetBit(InputBits[0], ok, inByte, p.StartBit);
            SetBit(InputBits[1], ok, inByte, p.ResetBit);
        }
        catch (Exception ex)
        {
            AppErrors.Add($"PLC: {ex.Message}");
        }
        finally
        {
            _liveBusy = false;
        }
    }

    private static void SetBit(BitItem item, bool valid, byte bits, int bit) =>
        item.IsOn = valid && bit is >= 0 and <= 7 && InputEdges.IsSet(bits, bit);

    // ---- UART test ----

    [ObservableProperty]
    private string _uartInput = string.Empty;

    /// <summary>Newest first, at most <see cref="UartLogLines"/> timestamped lines.</summary>
    public ObservableCollection<string> UartLog { get; } = new();

    /// <summary>Sends <see cref="UartInput"/>: hex bytes when it starts with 0x, else text.</summary>
    [RelayCommand]
    private void SendUart()
    {
        if (_uart is null)
        {
            StatusText = Loc.T("set.uart.notenabled");
            return;
        }

        byte[] data;
        if ((UartInput ?? string.Empty).TrimStart().StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryParseHex(UartInput, out data))
            {
                StatusText = Loc.T("set.uart.badhex");
                return;
            }
        }
        else
        {
            data = Encoding.UTF8.GetBytes(UartInput ?? string.Empty);
        }

        if (data.Length == 0)
            return;

        if (!_uart.TrySend(data))
        {
            Fail(Loc.T("set.uart.notconnected"));
            return;
        }

        byte last = data[^1];
        UartSettings u = _settings.Uart;
        SetBit(UartOutputBits[0], true, last, u.LampBit);
        SetBit(UartOutputBits[1], true, last, u.PistonBit);
        SetBit(UartOutputBits[2], true, last, u.StampBit);
        SetBit(UartOutputBits[3], true, last, u.AuxBit);
        AddUartLine("TX", data);
        StatusText = Loc.T("set.uart.sent");
    }

    private void OnUartBytes(byte[] data) => _dispatcher.BeginInvoke(new Action(() =>
    {
        if (data.Contains((byte)'1')) _startSeen = Environment.TickCount64;
        if (data.Contains((byte)'2')) _resetSeen = Environment.TickCount64;
        AddUartLine("RX", data);
    }));

    private void AddUartLine(string dir, byte[] data)
    {
        string ascii = new(data.Select(b => b is >= 32 and < 127 ? (char)b : '.').ToArray());
        UartLog.Insert(0, $"{DateTime.Now:HH:mm:ss.fff}  {dir}  {Convert.ToHexString(data)}  |{ascii}|");
        while (UartLog.Count > UartLogLines)
            UartLog.RemoveAt(UartLog.Count - 1);
    }

    /// <summary>Parses "48 65 6C", "0x48,0x65" or "0x48656C" into bytes.</summary>
    internal static bool TryParseHex(string? text, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        var sb = new StringBuilder();
        foreach (string token in (text ?? string.Empty).Split(new[] { ' ', ',', ';', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            sb.Append(token.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? token[2..] : token);

        string hex = sb.ToString();
        if (hex.Length == 0 || hex.Length % 2 != 0 || !hex.All(Uri.IsHexDigit))
            return false;

        bytes = Convert.FromHexString(hex);
        return true;
    }

    // ---- scan results ----

    [ObservableProperty]
    private IReadOnlyList<ScanRow> _recentRows = Array.Empty<ScanRow>();

    [ObservableProperty]
    private IReadOnlyList<ScanRow> _dayRows = Array.Empty<ScanRow>();

    [ObservableProperty]
    private DateTime _logDate = DateTime.Today;

    [ObservableProperty]
    private string _logPath = string.Empty;

    [ObservableProperty]
    private string _dayCounters = string.Empty;

    // ---- summary strip (today / last 8 h / last 7 days) ----

    /// <summary>0 = today, 1 = last 8 hours, 2 = last 7 days.</summary>
    [ObservableProperty]
    private int _summaryRangeIndex;

    [ObservableProperty]
    private string _summaryCounts = string.Empty;

    [ObservableProperty]
    private string _summaryTop = string.Empty;

    private ResultSummaryData? _summary;

    partial void OnSummaryRangeIndexChanged(int value) => RefreshSummary();

    private void RefreshSummary()
    {
        DateTime now = DateTime.Now;
        DateTime from = SummaryRangeIndex switch
        {
            1 => now.AddHours(-8),
            2 => now.AddDays(-7),
            _ => now.Date,
        };
        _summary = ResultSummary.Query(_logger.BaseDirectory, from, now);
        SummaryCounts = string.Create(CultureInfo.InvariantCulture,
            $"Çevrim: {_summary.Cycles}    OK: {_summary.Ok}    NOK: {_summary.Nok}    OK %: {_summary.OkPercent:0.0}");
        SummaryTop = _summary.TopFailures.Count == 0
            ? "En çok hata: -"
            : "En çok hata: " + string.Join(", ", _summary.TopFailures.Select(f => $"{f.Name} ({f.Count})"));
    }

    [RelayCommand]
    private void ExportSummary()
    {
        RefreshSummary();
        var dialog = new SaveFileDialog
        {
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"ozet-{DateTime.Now:yyyyMMdd-HHmm}.csv",
        };
        if (dialog.ShowDialog() != true || _summary is null)
            return;
        try
        {
            ResultSummary.WriteCsv(_summary, dialog.FileName);
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
        }
    }

    private void RefreshResults()
    {
        RefreshSummary();
        RefreshRecent();
    }

    private void RefreshRecent() =>
        RecentRows = _logger.GetRecent(ResultRowCount)
            .Select(r => new ScanRow(
                r.Id,
                DateTime.TryParse(r.Timestamp, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime t)
                    ? t.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture)
                    : r.Timestamp,
                r.Camera, RoiNumber(r.Recipe, r.Camera, r.Roi), r.Roi, r.Pass, r.Min, r.Value, r.Max))
            .ToList();

    /// <summary>1-based position of the ROI within its camera in the recipe; null when no longer there.</summary>
    private int? RoiNumber(string recipeName, int camera, string roiName)
    {
        if (string.IsNullOrEmpty(recipeName))
            return null;

        if (!_recipeCache.TryGetValue(recipeName, out Recipe? recipe))
        {
            try
            {
                recipe = _store.Load(recipeName);
            }
            catch (Exception ex)
            {
                AppErrors.Add($"{recipeName}: {ex.Message}");
                recipe = new Recipe();
            }
            _recipeCache[recipeName] = recipe;
        }

        int index = recipe.Rois.Where(r => r.CameraIndex == camera).ToList().FindIndex(r => r.Name == roiName);
        return index < 0 ? null : index + 1;
    }

    /// <summary>Opens a daily text log (preselects the picked date). Counters are per cycle.</summary>
    [RelayCommand]
    private void OpenLog()
    {
        string suggested = _logger.LogFilePathFor(LogDate);
        var dialog = new OpenFileDialog { Filter = "Log (*.txt)|*.txt", FileName = Path.GetFileName(suggested) };
        string? folder = Path.GetDirectoryName(suggested);
        if (Directory.Exists(folder))
            dialog.InitialDirectory = folder;
        if (dialog.ShowDialog() == true)
            LoadLog(dialog.FileName);
    }

    private void LoadLog(string path)
    {
        var rows = new List<ScanRow>();
        try
        {
            foreach (string line in File.ReadLines(path))
            {
                Match m = LogLine.Match(line);
                if (!m.Success)
                    continue;

                int camera = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                string roi = m.Groups[3].Value;
                rows.Add(new ScanRow(
                    rows.Count + 1, m.Groups[1].Value, camera, RoiNumber(_settings.ActiveRecipe, camera, roi), roi,
                    m.Groups[7].Value == "1",
                    double.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture),
                    int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture),
                    double.Parse(m.Groups[6].Value, CultureInfo.InvariantCulture)));
            }
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
            return;
        }

        // All lines of one cycle share the time stamp.
        var cycles = rows.GroupBy(r => r.Time).Select(g => g.All(r => r.Pass)).ToList();
        int ok = cycles.Count(pass => pass), nok = cycles.Count - ok;
        double percent = cycles.Count == 0 ? 0 : 100.0 * nok / cycles.Count;

        DayRows = rows;
        LogPath = path;
        DayCounters = $"OK: {ok}    NOK: {nok}    NOK %: {percent.ToString("0.0", CultureInfo.InvariantCulture)}";
    }

    // ---- error screen ----

    public string ErrorText => AppErrors.Sink.Text;

    private void OnErrorsChanged() => _dispatcher.BeginInvoke(new Action(() => OnPropertyChanged(nameof(ErrorText))));

    [RelayCommand]
    private void CopyErrors()
    {
        try
        {
            Clipboard.SetText(ErrorText);
        }
        catch (Exception ex)
        {
            Fail(ex.Message); // clipboard held by another process
        }
    }

    [RelayCommand]
    private void ClearErrors() => AppErrors.Sink.Clear();

    // ---- helpers ----

    private void Fail(string message)
    {
        StatusText = message;
        AppErrors.Add(message);
    }

    private static bool Confirm(string message) =>
        MessageBox.Show(message, Loc.T("ui.settings_title"), MessageBoxButton.YesNo, MessageBoxImage.Question)
            == MessageBoxResult.Yes;

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        _liveTimer.Stop();
        _liveTimer.Tick -= OnLiveTick;
        if (_uart is not null)
            _uart.BytesReceived -= OnUartBytes;
        _engine.RoiResultProduced -= OnRoiResult;
        _engine.StateChanged -= OnEngineStateChanged;
        AppErrors.Sink.Changed -= OnErrorsChanged;
    }
}
