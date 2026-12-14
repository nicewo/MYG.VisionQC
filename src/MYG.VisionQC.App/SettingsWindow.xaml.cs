using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MYG.VisionQC.App.Controls;
using MYG.VisionQC.App.Services;
using MYG.VisionQC.App.ViewModels;

namespace MYG.VisionQC.App;

/// <summary>
/// Non-modal settings window (UI spec U2). The operator window stays visible behind it; ROIs are edited
/// on its camera image through <see cref="RoiPickService"/>.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _vm;
    private readonly RoiPickService _picker;

    public SettingsWindow(SettingsViewModel vm, RoiPickService picker)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _picker = picker ?? throw new ArgumentNullException(nameof(picker));
        InitializeComponent();

        DataContext = _vm;
        _vm.Picker = _picker;
        _vm.OverlayChanged += ShowOverlay;
        _vm.RoiEdited += _picker.Sync;
        _picker.Selected += OnPicked;
        AddHandler(RoiRowCard.RowDroppedEvent, new EventHandler<RowDroppedEventArgs>(OnRowDropped));
        PreviewKeyDown += OnPreviewKeyDown;

        _picker.Start();
        ShowOverlay();

        Closed += (_, _) =>
        {
            _vm.OverlayChanged -= ShowOverlay;
            _vm.RoiEdited -= _picker.Sync;
            _picker.Selected -= OnPicked;
            _picker.Stop();
            _vm.Picker = null;
            _vm.Dispose();
        };
    }

    private void ShowOverlay()
    {
        if (_vm.SelectedCameraTab is { IsAddTab: false } tab)
            _picker.Show(tab.Config.Index, tab.Rows, _vm.SelectedRow);
    }

    private void OnPicked(RoiRowViewModel row) => _vm.SelectedRow = row;

    private void OnRowDropped(object? sender, RowDroppedEventArgs e) => _vm.MoveRow(e.Dragged, e.Target);

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _picker.IsPicking)
        {
            _picker.Cancel();
            e.Handled = true;
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Device_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // The tab content is shared: switching tabs also raises this event. React to the user only.
        if (sender is ComboBox { DataContext: CameraTabViewModel tab, SelectedValue: int index } combo
            && (combo.IsDropDownOpen || combo.IsKeyboardFocusWithin))
            _vm.SetDevice(tab, index);
    }

    private void ChangePassword_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.ChangeAdminPassword(NewPassword.Password, RepeatPassword.Password))
        {
            NewPassword.Clear();
            RepeatPassword.Clear();
        }
    }

    /// <summary>LED refresh (200 ms) only while the PLC / UART tab is visible.</summary>
    private void IoTab_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
            _vm.StartLiveView();
        else
            _vm.StopLiveView();
    }
}
