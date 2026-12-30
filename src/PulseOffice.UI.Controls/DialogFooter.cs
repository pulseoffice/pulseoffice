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
    private const double ButtonFrame = 2;

    private readonly ILabelWidth _widths;
    private readonly StackPanel _left;
    private readonly WrapPanel _right;
    private readonly StackPanel _notes;

    public DialogFooter(ILabelWidth? widths = null)
    {
        _widths = widths ?? new LabelWidth(new ThemeInterfaceFont());

        _left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        _right = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
        }
            .Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall)
            .Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall);

        _notes = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
        }.Sized(StackPanel.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall));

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
            var metrics = InterfaceMetrics.GetCurrent(this);
            var buttons = _left.Children.Concat(_right.Children).OfType<Button>().ToList();
            return buttons.Sum(button => Math.Max(
                       button.MinWidth,
                       Math.Ceiling(_widths.Of(button.Content as string ?? string.Empty, button.FontSize, button.FontWeight)
                                    + button.Padding.Left + button.Padding.Right + ButtonFrame)))
                   + metrics.SpacingSmall * Math.Max(0, buttons.Count - 1) + 2 * metrics.SpacingMedium;
        }
    }

    public DialogFooter WithCancel(string label, Action run, bool isDefault = false)
    {
        _left.Children.Add(Build(label, run, primary: isDefault, cancel: true));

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
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _notes.Children.Add(block);
        _notes.IsVisible = true;

        return this;
    }

    private Button Build(string label, Action run, bool primary, bool cancel)
    {
        var button = new Button
        {
            Content = label,
            FontWeight = primary ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            ContentTemplate = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Wrapped,
            IsDefault = primary,
            IsCancel = cancel,
        }.Sized(Button.MinWidthProperty, m => m.Scaled(96))
            .Sized(Button.FontSizeProperty, m => m.FontSize)
            .Sized(Button.MinHeightProperty, m => m.ControlHeight)
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingLarge, Math.Max(2, (m.ControlHeight - 30) / 2)))
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));

        button.Classes.Add(primary ? "dialogPrimary" : "dialogQuiet");

        button.Click += (_, _) => run();

        return button;
    }
}
