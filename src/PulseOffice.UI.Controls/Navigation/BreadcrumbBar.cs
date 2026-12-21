using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Navigation;

public sealed class BreadcrumbBar : UserControl
{
    private readonly WrapPanel _segments = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

    public BreadcrumbBar(string accessibleName)
    {
        AutomationProperties.SetName(this, accessibleName);
        Content = _segments;
    }

    public event EventHandler<int>? SegmentChosen;

    public IReadOnlyList<string> Segments { get; private set; } = [];

    public void Show(IReadOnlyList<string> segments)
    {
        Segments = segments;
        _segments.Children.Clear();

        for (var index = 0; index < segments.Count; index++)
        {
            if (index > 0)
                _segments.Children.Add(new TextBlock
                {
                    Text = "›",
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 0),
                }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

            _segments.Children.Add(index == segments.Count - 1 ? Current(segments[index]) : Link(segments[index], index));
        }
    }

    public void Choose(int index)
    {
        if (index >= 0 && index < Segments.Count - 1) SegmentChosen?.Invoke(this, index);
    }

    private TextBlock Current(string name) => new TextBlock
    {
        Text = name,
        FontWeight = FontWeight.SemiBold,
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
    }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(220))
        .Sized(TextBlock.FontSizeProperty, m => m.FontSize)
        .Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingSmall / 2, 0));

    private Button Link(string name, int index)
    {
        var button = new Button
        {
            Content = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(160)),
            BorderThickness = default,
            VerticalAlignment = VerticalAlignment.Center,
        }
            .Sized(Button.FontSizeProperty, m => m.FontSize)
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall / 2, 2));
        button.Classes.Add("ribbon");
        AutomationProperties.SetName(button, name);
        ToolTip.SetTip(button, name);
        button.Click += (_, _) => Choose(index);
        return button;
    }
}
