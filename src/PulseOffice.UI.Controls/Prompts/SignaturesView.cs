using System.Globalization;
using System.Security.Cryptography.X509Certificates;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Prompts;

public enum SignatureHealth { Valid, Warning, Broken }

public sealed record SignatureRow(string Signer, string Issuer, DateTimeOffset SignedOn, DateTimeOffset NotAfter, SignatureHealth Health, string StatusText, string Thumbprint = "");

public enum SignatureRequestKind { Sign, RemoveAll }

public sealed record SignatureRequest(SignatureRequestKind Kind, X509Certificate2? Certificate = null);

public sealed class SignaturesView : UserControl, IDialogContent, IDialogFooterOwner
{
    private readonly CertificatePicker _picker;
    private readonly PulseOffice.UI.Controls.Panels.ExpanderAccordion _details = new();
    private bool _signing;

    public SignaturesView(IReadOnlyList<SignatureRow> rows, ICertificateChoices certificates, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(texts);

        var layout = new TwoPaneDialogLayout() { Header = new HelpTip(texts["signature.view.explanation"], texts) };

        var present = layout.AddSection(texts["signature.view.present"]);
        if (rows.Count == 0)
        {
            present.Add(null, new TextBlock { Text = texts["signature.none"] }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary), DialogRowKind.Wide);
        }
        else
        {
            var list = new StackPanel { Spacing = 2 }.Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingSmall));
            foreach (var row in rows) list.Children.Add(Row(row, texts));
            present.Add(null, new PanelListFrame(list), DialogRowKind.Wide, editorWidth: 520);
        }

        var sign = layout.AddSection(texts["signature.view.add"]);
        _picker = new CertificatePicker(certificates, texts);
        sign.Add(null, _picker, DialogRowKind.Wide, editorWidth: _picker.NaturalWidth);

        Content = layout;

        var footer = new DialogFooter().WithCancel(texts["prompt.close"], () => Completed?.Invoke(this, null));
        if (rows.Count > 0) footer = footer.WithAction(texts["signature.removeAll"], () => Completed?.Invoke(this, new SignatureRequest(SignatureRequestKind.RemoveAll)));
        Footer = footer.WithAction(texts["signature.add"], () => _ = SignAsync(), primary: true);
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public async Task SignAsync()
    {
        if (_signing) return;
        _signing = true;
        try
        {
            if (await _picker.ResolveAsync().ConfigureAwait(true))
                Completed?.Invoke(this, new SignatureRequest(SignatureRequestKind.Sign, _picker.Chosen));
        }
        finally
        {
            _signing = false;
        }
    }

    private Control Row(SignatureRow row, ITextCatalog texts)
    {
        var colour = row.Health switch
        {
            SignatureHealth.Valid => Palette.Keys.Success,
            SignatureHealth.Warning => Palette.Keys.Warning,
            _ => Palette.Keys.Danger,
        };
        var badge = new Ellipse { Width = 10, Height = 10, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) }
            .Themed(Shape.FillProperty, colour);

        var text = new StackPanel { Spacing = 1 };
        text.Children.Add(new TextBlock { Text = row.Signer, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock { Text = row.StatusText }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, colour));
        text.Children.Add(new TextBlock
        {
            Text = texts.Format("signature.view.details",
                row.SignedOn.LocalDateTime.ToString("g", CultureInfo.CurrentCulture), row.Issuer,
                row.NotAfter.LocalDateTime.ToString("d", CultureInfo.CurrentCulture)),
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        text.Children.Add(Details(row, texts));

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium).Sized(Grid.MarginProperty, m => new Thickness(m.SpacingSmall));
        Grid.SetColumn(text, 1);
        grid.Children.Add(badge);
        grid.Children.Add(text);
        AutomationProperties.SetName(grid, $"{row.Signer}: {row.StatusText}");
        return grid;
    }

    private Expander Details(SignatureRow row, ITextCatalog texts)
    {
        var table = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowSpacing = 2 }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);
        (string Label, string Value)[] entries =
        [
            (texts["signature.detail.subject"], row.Signer),
            (texts["signature.detail.issuer"], row.Issuer),
            (texts["signature.detail.signedOn"], row.SignedOn.LocalDateTime.ToString("g", CultureInfo.CurrentCulture)),
            (texts["signature.detail.validUntil"], row.NotAfter.LocalDateTime.ToString("g", CultureInfo.CurrentCulture)),
            (texts["signature.detail.thumbprint"], row.Thumbprint.Length > 0 ? row.Thumbprint : texts["properties.unknown"]),
            (texts["signature.detail.status"], row.StatusText),
        ];
        foreach (var (label, value) in entries)
        {
            var index = table.RowDefinitions.Count;
            table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var name = new TextBlock { Text = label }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
            var content = new SelectableTextBlock { Text = value, TextWrapping = TextWrapping.Wrap }.Sized(SelectableTextBlock.FontSizeProperty, m => m.FontSizeSmall);
            Grid.SetRow(name, index);
            Grid.SetRow(content, index);
            Grid.SetColumn(content, 1);
            table.Children.Add(name);
            table.Children.Add(content);
        }

        return _details.Add(new Expander
        {
            Header = texts["signature.detail.heading"],
            Content = table,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }.Sized(Expander.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0)));
    }
}
