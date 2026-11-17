using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MYG.VisionQC.App.Services;
using MYG.VisionQC.App.ViewModels;

namespace MYG.VisionQC.App;

/// <summary>
/// Operator screen (SPEC S5). Keys: Space start, R reset (both via <see cref="KeyboardScannerInput"/>,
/// so scanner bursts containing them are not treated as operator keys), F2 settings, F11 fullscreen.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly KeyboardScannerInput _input;

    public MainWindow(MainViewModel vm, KeyboardScannerInput input)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        InitializeComponent();

        DataContext = _vm;

        TextInput += (_, e) => _input.HandleText(e.Text.Length > 0 ? e.Text[0] : '\0');
        Closed += (_, _) => _vm.Dispose();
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
