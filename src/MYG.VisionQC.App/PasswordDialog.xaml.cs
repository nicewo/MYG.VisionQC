using System.Windows;
using System.Windows.Input;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.App;

/// <summary>Admin password gate in front of the Settings window (SPEC S5). Verified with PasswordHasher.</summary>
public partial class PasswordDialog : Window
{
    private readonly AppSettings _settings;

    public PasswordDialog(AppSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        InitializeComponent();
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => TryAccept();

    private void PwBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            TryAccept();
        }
    }

    private void TryAccept()
    {
        if (MYG.VisionQC.Core.Storage.PasswordHasher.Verify(PwBox.Password, _settings.AdminPasswordHash))
        {
            DialogResult = true;
            return;
        }

        ErrorText.Visibility = Visibility.Visible;
        PwBox.Clear();
        PwBox.Focus();
    }
}
