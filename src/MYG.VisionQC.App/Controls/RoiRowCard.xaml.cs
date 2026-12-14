using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MYG.VisionQC.App.ViewModels;

namespace MYG.VisionQC.App.Controls;

/// <summary>One ROI row card (two lines). Selection on click, reorder by dragging the handle.</summary>
public partial class RoiRowCard : UserControl
{
    /// <summary>Raised when another row was dropped on this one.</summary>
    public static readonly RoutedEvent RowDroppedEvent = EventManager.RegisterRoutedEvent(
        "RowDropped", RoutingStrategy.Bubble, typeof(EventHandler<RowDroppedEventArgs>), typeof(RoiRowCard));

    public RoiRowCard()
    {
        InitializeComponent();
        PreviewMouseDown += (_, _) => Select();
        GotKeyboardFocus += (_, _) => Select();
        DragOver += OnDragOver;
        Drop += OnDrop;
    }

    private void Select()
    {
        if (DataContext is RoiRowViewModel row)
            row.SelectCommand?.Execute(row);
    }

    private void DragHandle_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not RoiRowViewModel row) return;
        Select();
        DragDrop.DoDragDrop(this, new DataObject(typeof(RoiRowViewModel), row), DragDropEffects.Move);
        e.Handled = true;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(typeof(RoiRowViewModel)) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(RoiRowViewModel)) is RoiRowViewModel dragged && DataContext is RoiRowViewModel target)
            RaiseEvent(new RowDroppedEventArgs(RowDroppedEvent, dragged, target));
        e.Handled = true;
    }
}

public sealed class RowDroppedEventArgs : RoutedEventArgs
{
    public RowDroppedEventArgs(RoutedEvent routedEvent, RoiRowViewModel dragged, RoiRowViewModel target)
        : base(routedEvent)
    {
        Dragged = dragged;
        Target = target;
    }

    public RoiRowViewModel Dragged { get; }
    public RoiRowViewModel Target { get; }

    protected override void InvokeEventHandler(Delegate genericHandler, object genericTarget) =>
        ((EventHandler<RowDroppedEventArgs>)genericHandler)(genericTarget, this);
}

/// <summary>
/// Up/down buttons of the "NumericBox" TextBox style: changes the number by one and commits the binding.
/// </summary>
public static class NumericSpin
{
    static NumericSpin()
    {
        CommandManager.RegisterClassCommandBinding(typeof(TextBox), new CommandBinding(Up, (s, _) => Step((TextBox)s, 1)));
        CommandManager.RegisterClassCommandBinding(typeof(TextBox), new CommandBinding(Down, (s, _) => Step((TextBox)s, -1)));
    }

    public static RoutedCommand Up { get; } = new(nameof(Up), typeof(NumericSpin));
    public static RoutedCommand Down { get; } = new(nameof(Down), typeof(NumericSpin));

    private static void Step(TextBox box, int delta)
    {
        if (box.IsReadOnly) return;
        if (!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            value = 0;
        box.SetCurrentValue(TextBox.TextProperty, (value + delta).ToString(CultureInfo.InvariantCulture));
        box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }
}
