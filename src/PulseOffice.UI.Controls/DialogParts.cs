using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Foundation.Text;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public interface IDialogParts
{
    Control Field(string caption, Control editor);

    Button Quiet(string label, string? icon, Action run);

    Button Accented(string label, Action run);

    Button Framed(string label, Action run);

    TextBlock Caption(string text);

    Control ListRow(string? icon, string title, string subtitle);
}

public sealed class DialogParts(IIconCatalog? icons) : IDialogParts
{
    public Control Field(string caption, Control editor)
    {
        var layout = new StackPanel { Spacing = 2 };
        var label = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Words(caption);
        label.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        layout.Children.Add(label.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        layout.Children.Add(editor);
        return layout;
    }

    public Button Quiet(string label, string? icon, Action run)
    {
        ArgumentNullException.ThrowIfNull(label);
        var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        if (Icon(icon) is { } view) content.Children.Add(view);
        if (label.Length > 0)
            content.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSize));

        var button = new Button
        {
            Content = content,
            BorderThickness = default,
        }.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall / 2)).Sized(Button.MinHeightProperty, m => m.TargetHeight);
        button.Classes.Add("ribbon");
        button.Click += (_, _) => run();
        return button;
    }

    public Button Accented(string label, Action run)
    {
        var button = new Button
        {
            Content = label,
            FontWeight = FontWeight.SemiBold,
            VerticalContentAlignment = VerticalAlignment.Center,
        }
            .Sized(Button.FontSizeProperty, m => m.FontSize)
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingLarge, m.SpacingSmall / 2))
            .Sized(Button.MinHeightProperty, m => m.ControlHeight)
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        button.Classes.Add("dialogPrimary");
        button.Click += (_, _) => run();
        return button;
    }

    public Button Framed(string label, Action run)
    {
        var button = new Button
        {
            Content = label,
            VerticalContentAlignment = VerticalAlignment.Center,
        }
            .Sized(Button.FontSizeProperty, m => m.FontSize)
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingLarge, m.SpacingSmall / 2))
            .Sized(Button.MinHeightProperty, m => m.ControlHeight)
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        button.Classes.Add("dialogQuiet");
        button.Click += (_, _) => run();
        return button;
    }

    public TextBlock Caption(string text) =>
        new TextBlock
        {
            Text = HeadingCase.Capitals(text),
            LetterSpacing = 0.6,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny).Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall / 2)).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    public Control ListRow(string? icon, string title, string subtitle)
    {
        var layout = new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        if (Icon(icon) is { } view) layout.Children.Add(view);
        var names = new StackPanel { Spacing = 0 };
        names.Children.Add(new TextBlock { Text = title }.Sized(TextBlock.FontSizeProperty, m => m.FontSize));
        names.Children.Add(new TextBlock { Text = subtitle }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        layout.Children.Add(names);
        return layout;
    }

    private IconView? Icon(string? key) =>
        key is not null && icons?.Find(key) is { } geometry
            ? new IconView(geometry, m => m.IconSize) { VerticalAlignment = VerticalAlignment.Center }
            : null;
}
