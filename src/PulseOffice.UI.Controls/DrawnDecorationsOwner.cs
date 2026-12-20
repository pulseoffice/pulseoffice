using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;

namespace PulseOffice.UI.Controls;

public sealed class DrawnDecorationsOwner : AvaloniaObject
{
    public static readonly AttachedProperty<DecoratedWindow?> WindowProperty =
        AvaloniaProperty.RegisterAttached<DrawnDecorationsOwner, WindowDrawnDecorations, DecoratedWindow?>("Window");

    static DrawnDecorationsOwner() =>
        WindowProperty.Changed.AddClassHandler<WindowDrawnDecorations>((decorations, _) => decorations.GetValue(WindowProperty)?.Bound?.Invoke(decorations));
}

public sealed class DecoratedWindow(Window window)
{
    public Window Window => window;

    public Action<WindowDrawnDecorations>? Bound { get; set; }
}
