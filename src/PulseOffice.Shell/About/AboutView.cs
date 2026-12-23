using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Drawing.Assets;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell.About;

public sealed record AboutCredit(string NameKey, string Licence);

public sealed record AboutLink(string TitleKey, string Url);

public sealed record AboutLibrary(string Name, string Licence);

public sealed record AboutFacts(string Version, string Runtime, string System, IReadOnlyList<AssetPack> Credits)
{
    public IReadOnlyList<AboutCredit> Components { get; init; } = [];

    public IReadOnlyList<AboutLink> Links { get; init; } = [];

    public IReadOnlyList<AboutLibrary> Libraries { get; init; } = [];
}

public sealed class AboutView : UserControl, IDialogContent, IDialogFooterOwner
{
    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public AboutView(AboutFacts facts, ITextCatalog texts, Func<string>? licence = null, Action<string>? open = null)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(texts);

        var layout = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);

        layout.Children.Add(new TextBlock
        {
            Text = "PulseOffice",
            FontWeight = FontWeight.SemiBold,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize * 2).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));

        layout.Children.Add(Line(texts.Format("about.version", facts.Version), Palette.Keys.TextPrimary));
        layout.Children.Add(Line(texts.Format("about.runtime", facts.Runtime, facts.System), Palette.Keys.TextSecondary));

        layout.Children.Add(Line(texts["about.licence"], Palette.Keys.TextPrimary));

        var licenceText = new SelectableTextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false,
        }.Sized(SelectableTextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        var licenceBox = new ScrollViewer { Content = licenceText, MaxHeight = 220, IsVisible = false };
        var actions = new WrapPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
        if (licence is not null)
        {
            var view = new Button { Content = texts["about.licence.view"] }.Sized(Button.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall, m.SpacingSmall));
            view.Click += (_, _) =>
            {
                licenceText.Text ??= licence();
                licenceText.IsVisible = licenceBox.IsVisible = !licenceBox.IsVisible;
            };
            actions.Children.Add(view);
        }

        foreach (var link in facts.Links)
        {
            var button = new Button { Content = texts[link.TitleKey] }.Sized(Button.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall, m.SpacingSmall));
            ToolTip.SetTip(button, link.Url);
            button.Click += (_, _) => open?.Invoke(link.Url);
            button.IsEnabled = open is not null;
            actions.Children.Add(button);
        }

        layout.Children.Add(actions);
        layout.Children.Add(licenceBox);

        layout.Children.Add(new TextBlock
        {
            Text = texts["about.credits"],
            FontWeight = FontWeight.SemiBold,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        var credits = new StackPanel { Spacing = 2 };
        foreach (var pack in facts.Credits)
            credits.Children.Add(Line(pack.License.AttributionText ?? $"{pack.DisplayName} — {pack.License.Name}", Palette.Keys.TextSecondary));
        foreach (var component in facts.Components)
            credits.Children.Add(Line($"{texts[component.NameKey]} — {component.Licence}", Palette.Keys.TextSecondary));
        foreach (var library in facts.Libraries)
            credits.Children.Add(Line($"{library.Name} — {library.Licence}", Palette.Keys.TextSecondary));
        layout.Children.Add(new Border
        {
            Child = credits,
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken));

        Content = new ScrollViewer { Content = layout, MaxHeight = 460 };

        Footer = new DialogFooter()
            .WithAction(texts["about.close"], () => Completed?.Invoke(this, null), primary: true);
    }

    private TextBlock Line(string text, string brush) =>
        new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, brush);
}
