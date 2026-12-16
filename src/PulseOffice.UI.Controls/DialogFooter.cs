using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Text;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public interface IDialogFooterOwner
{
    Control? Footer { get; }
}

public sealed class DialogFooter : UserControl
{
    private readonly DesignTokens.Metrics _metrics;
    private const double ButtonFrame = 2;

    private readonly ILabelWidth _widths;
    private readonly StackPanel _left;
    private readonly WrapPanel _right;
    private readonly StackPanel _notes;

    public DialogFooter(InterfaceDensity density = InterfaceDensity.Compact, ILabelWidth? widths = null)
    {
        _widths = widths ?? new LabelWidth(new ThemeInterfaceFont());
        _metrics = DesignTokens.For(density);

        _left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = _metrics.SpacingSmall,
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        _right = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            ItemSpacing = _metrics.SpacingSmall,
            LineSpacing = _metrics.SpacingSmall,
            HorizontalAlignment = HorizontalAlignment.Right,
        };

        _notes = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, _metrics.SpacingSmall),
            IsVisible = false,
        };

        var layout = new DockPanel();

        DockPanel.SetDock(_notes, Dock.Top);
        DockPanel.SetDock(_left, Dock.Left);
        DockPanel.SetDock(_right, Dock.Right);

        layout.Children.Add(_notes);
        layout.Children.Add(_left);
        layout.Children.Add(_right);

        Content = layout;
    }

    public double NaturalWidth
    {
        get
        {
            var buttons = _left.Children.Concat(_right.Children).OfType<Button>().ToList();
            return buttons.Sum(button => Math.Max(
                       button.MinWidth,
                       Math.Ceiling(_widths.Of(button.Content as string ?? string.Empty, button.FontSize, button.FontWeight)
                                    + button.Padding.Left + button.Padding.Right + ButtonFrame)))
                   + _metrics.SpacingSmall * Math.Max(0, buttons.Count - 1) + 2 * _metrics.SpacingMedium;
        }
    }

    public DialogFooter WithCancel(string label, Action run)
    {
        _left.Children.Add(Build(label, run, primary: false, cancel: true));

        return this;
    }

    public DialogFooter WithAction(string label, Action run, bool primary = false)
    {
        return WithAction(label, run, out _, primary);
    }

    public DialogFooter WithAction(string label, Action run, out Button button, bool primary = false)
    {
        button = Build(label, run, primary, cancel: false);
        var firstPrimary = primary ? -1 : _right.Children.ToList().FindIndex(child => child is Button { IsDefault: true });
        if (firstPrimary < 0) _right.Children.Add(button);
        else _right.Children.Insert(firstPrimary, button);

        return this;
    }

    public DialogFooter WithNote(string note) => WithNote(note, out _);

    public DialogFooter WithNote(string note, out TextBlock block)
    {
        block = new TextBlock
        {
            Text = note,
            FontSize = _metrics.FontSizeSmall,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _notes.Children.Add(block);
        _notes.IsVisible = true;

        return this;
    }

    private Button Build(string label, Action run, bool primary, bool cancel)
    {
        var button = new Button
        {
            Content = label,
            FontSize = _metrics.FontSize,
            FontWeight = primary ? FontWeight.SemiBold : FontWeight.Normal,
            Padding = new Thickness(_metrics.SpacingLarge, _metrics.SpacingSmall),
            CornerRadius = new CornerRadius(_metrics.RadiusTight),
            MinWidth = 96,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            ContentTemplate = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Wrapped,
            IsDefault = primary,
            IsCancel = cancel,
        };

        button.Classes.Add(primary ? "dialogPrimary" : "dialogQuiet");

        button.Click += (_, _) => run();

        return button;
    }
}
