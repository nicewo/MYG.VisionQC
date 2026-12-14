using System.Windows;
using System.Windows.Controls;

namespace MYG.VisionQC.App.Controls;

/// <summary>Small round indicator: green when <see cref="IsOn"/>.</summary>
public partial class StatusLed : UserControl
{
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(
        nameof(IsOn), typeof(bool), typeof(StatusLed), new PropertyMetadata(false));

    public StatusLed() => InitializeComponent();

    public bool IsOn
    {
        get => (bool)GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }
}
