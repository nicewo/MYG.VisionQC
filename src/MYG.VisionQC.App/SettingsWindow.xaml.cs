using System.Windows;
using System.Windows.Threading;
using MYG.VisionQC.App.ViewModels;
using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.App;

/// <summary>Settings window (SPEC S5). Opened only through <see cref="OpenWithPassword"/>.</summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _vm;
    private readonly Action<GrayImage> _frameHandler;

    public SettingsWindow(SettingsViewModel vm)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        InitializeComponent();

        DataContext = _vm;
        FunctionColumn.ItemsSource = _vm.FunctionValues;

        _frameHandler = frame => RoiCamera.SetFrame(frame);
        _vm.FrameReceived += _frameHandler;

        Closed += (_, _) =>
        {
            _vm.FrameReceived -= _frameHandler;
            _vm.Dispose();
        };
    }

    /// <summary>
    /// Shows the admin password dialog and, on success, the settings window.
    /// The ViewModel is created only after the password was accepted.
    /// </summary>
    public static void OpenWithPassword(Window owner, AppSettings settings, Func<SettingsViewModel> createViewModel)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(createViewModel);

        var password = new PasswordDialog(settings) { Owner = owner };
        if (password.ShowDialog() != true)
            return;

        var window = new SettingsWindow(createViewModel()) { Owner = owner };
        window.ShowDialog();
    }

    /// <summary>PLC live bits refresh (200 ms) only while the PLC tab is visible.</summary>
    private void PlcTab_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
            _vm.StartLiveView();
        else
            _vm.StopLiveView();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>Re-renders the ROI overlay and grid after a drag/resize on the preview.</summary>
    private void RoiCamera_RoiChanged(object? sender, Roi roi)
    {
        RoiGrid.Items.Refresh();
        RoiCamera.Refresh();
    }

    /// <summary>Camera or name edits in the grid change which camera the preview shows.</summary>
    private void RoiGrid_CellEditEnding(object? sender, System.Windows.Controls.DataGridCellEditEndingEventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() => _vm.RefreshCameraView()), DispatcherPriority.Background);
    }
}
