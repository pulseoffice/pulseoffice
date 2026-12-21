using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Document.Forms;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Macros;

public sealed class MacroEventsChrome(ITextCatalog texts, IIconCatalog icons)
    : DialogChrome(icons)
{
    public const string MacroIcon = "shell.tools.macros";

    public ITextCatalog Texts { get; } = texts ?? throw new ArgumentNullException(nameof(texts));

    public TextBlock Title(string text) => new TextBlock
    {
        Text = text,
        FontWeight = FontWeight.Medium,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
    }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);

    public Button Quiet(string iconKey, string label, string tip, Action run)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        content.Children.Add(Icon(iconKey, 14));
        content.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSize));

        var button = new Button
        {
            Content = content,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        }
            .Sized(Button.MinHeightProperty, m => m.ControlHeight + 4)
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall + 4, m.SpacingSmall / 2 + 1))
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        button.Classes.Add("dialogQuiet");
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => run();
        return button;
    }

    public Button Primary(string label, Action run)
    {
        var button = new Button
        {
            Content = label,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        }
            .Sized(Button.MinHeightProperty, m => m.ControlHeight + 4)
            .Sized(Button.FontSizeProperty, m => m.FontSize)
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall / 2 + 1))
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        button.Classes.Add("dialogPrimary");
        button.Click += (_, _) => run();
        return button;
    }

    public Border LanguagePill(MacroLanguage language)
    {
        var pill = new Border
        {
            CornerRadius = new CornerRadius(8),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = Texts[LanguageKey(language)],
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
        }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall, 0)).Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);

        return pill;
    }

    public string LanguageKey(MacroLanguage language) =>
        language == MacroLanguage.Python ? "macroEvents.language.python" : "macroEvents.language.javascript";
}
