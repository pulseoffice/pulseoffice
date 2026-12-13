using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Forms;
using PulseOffice.Security;
using PulseOffice.UI.Controls.Prompts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class DocumentDialogsTests
{
    private static readonly TextCatalog Texts = new(UiLanguage.Italian);

    private static Window Show(Control content)
    {
        var window = new Window { Content = content, Width = 700, Height = 600 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [Fact]
    public Task Le_versioni_sono_un_elenco_dalla_piu_recente_e_le_azioni_puntano_alla_versione_giusta() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = new VersionsView(
        [
            new VersionRow("Versione 1", DateTimeOffset.Now.AddDays(-2), "Anna", "Bozza"),
            new VersionRow("Versione 2", DateTimeOffset.Now, "Luca", "Revisione"),
        ], Texts);
        var window = Show(view);
        object? result = null;
        view.Completed += (_, value) => result = value;

        Assert.Equal(0, view.List.SelectedIndex);
        view.Act(VersionActionKind.Open);
        Assert.Equal(new VersionAction(VersionActionKind.Open, 1, string.Empty), result);

        view.List.SelectedIndex = 1;
        view.Act(VersionActionKind.Delete);
        Assert.Equal(new VersionAction(VersionActionKind.Delete, 0, string.Empty), result);

        view.Comment = "Finale";
        view.Act(VersionActionKind.Save);
        Assert.Equal(new VersionAction(VersionActionKind.Save, -1, "Finale"), result);
        window.Close();
    }, CancellationToken.None);

    private sealed class Certificates(params X509Certificate2[] installed) : ICertificateChoices
    {
        public int Loads { get; private set; }

        public IReadOnlyList<X509Certificate2> Installed()
        {
            Loads++;
            return installed;
        }

        public Task<string?> BrowseAsync() => Task.FromException<string?>(new InvalidOperationException("picker"));

        public Task<CertificateFileReading> OpenAsync(string path, string password) =>
            Task.FromResult(password == "right"
                ? new CertificateFileReading(CertificateFileStatus.Opened, installed[0])
                : new CertificateFileReading(CertificateFileStatus.WrongPassword));
    }

    private static X509Certificate2 Throwaway()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return new CertificateRequest("CN=Anna Rossi", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
    }

    [Fact]
    public Task Le_firme_mostrano_lo_stato_e_la_firma_usa_il_certificato_scelto() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        using var certificate = Throwaway();
        var choices = new Certificates(certificate);
        var view = new SignaturesView(
            [new SignatureRow("Anna Rossi", "CA", DateTimeOffset.Now, DateTimeOffset.Now.AddYears(1), SignatureHealth.Broken, "il documento è cambiato dopo la firma")],
            choices, Texts);
        var window = Show(view);
        object? result = null;
        view.Completed += (_, value) => result = value;

        Assert.Equal(0, choices.Loads);
        await view.SignAsync();
        Assert.Equal(1, choices.Loads);
        Assert.Equal(new SignatureRequest(SignatureRequestKind.Sign, certificate), result);

        result = null;
        var logical = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(view).ToList();
        logical.OfType<Avalonia.Controls.RadioButton>().Last().IsChecked = true;
        var boxes = logical.OfType<Avalonia.Controls.TextBox>().ToList();
        boxes[0].Text = "/tmp/firma.pfx";
        boxes[1].Text = "wrong";
        await view.SignAsync();
        Assert.Null(result);
        Assert.Contains("invalid", boxes[1].Classes);
        Assert.Equal(Texts["signature.file.wrongPassword"], logical.OfType<CertificatePicker>().Single().Problem);

        boxes[1].Text = "right";
        await view.SignAsync();
        Assert.Equal(new SignatureRequest(SignatureRequestKind.Sign, certificate), result);
        window.Close();
        return 0;
    }, CancellationToken.None);

    [Fact]
    public Task A_form_without_a_usable_certificate_stays_open() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var form = new FormPromptView("x", [new CertificateField("certificate", "Certificate", new Certificates())], Texts);
        var window = Show(form);

        Assert.False(await form.ValidateAsync());
        window.Close();
        return 0;
    }, CancellationToken.None);

    [Fact]
    public Task Enter_in_the_version_comment_saves_the_version() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var view = new VersionsView([], Texts);
        var window = Show(view);
        object? result = null;
        view.Completed += (_, value) => result = value;
        view.Comment = "Finale";

        Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(view).OfType<Avalonia.Controls.TextBox>().First()
            .RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter });

        Assert.Equal(new VersionAction(VersionActionKind.Save, -1, "Finale"), result);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_wrong_custom_property_keeps_the_dialog_open_and_yes_no_is_a_choice() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var forms = new TabbedForms(null!, Texts);
        var (dialog, panels) = forms.Build(
        [
            new FormTab("General", string.Empty, [new TextField("title", "Title", "kept")]),
            new FormTab("Custom", string.Empty,
            [
                new CustomPropertiesField("custom", "Custom", [new CustomPropertyItem("When", "soon", 1), new CustomPropertyItem("Done", "si", 2)], ["Text", "Date", "Yes/No"])
                {
                    YesNoKind = 2,
                    Problem = item => item is { Kind: 1, Value: "soon" } ? "not a date" : null,
                },
            ]),
        ]);
        var window = Show(dialog);
        object? result = null;
        dialog.Completed += (_, value) => result = value;
        var logical = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(panels[1]).ToList();

        Assert.False(await panels[1].ValidateAsync());
        var confirm = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(dialog.Footer!).OfType<Avalonia.Controls.Button>().Single(button => button.IsDefault);
        confirm.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Assert.Null(result);
        Assert.True(panels[1].IsHitTestVisible);
        var wrong = logical.OfType<Avalonia.Controls.TextBox>().Single(box => box.Text == "soon");
        Assert.Contains("invalid", wrong.Classes);

        wrong.Text = "2026-12-13";
        confirm.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        var answers = Assert.IsType<Dictionary<string, object>>(result);
        Assert.Equal("kept", answers["title"]);
        Assert.Equal(["2026-12-13", "false"], ((IEnumerable<CustomPropertyItem>)answers["custom"]).Select(item => item.Value));
        window.Close();
        return 0;
    }, CancellationToken.None);

    [Fact]
    public Task Le_proprieta_personalizzate_si_modificano_come_righe() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var field = new CustomPropertiesField("custom", "Personalizzate", [new CustomPropertyItem("Cliente", "ACME", 0), new CustomPropertyItem(" ", "x", 1)], ["Testo", "Numero"]);
        var editor = field.Create(Texts, PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact));
        var window = Show(editor.Editor);

        var rows = Assert.IsAssignableFrom<IEnumerable<CustomPropertyItem>>(editor.Read());
        Assert.Equal([new CustomPropertyItem("Cliente", "ACME", 0)], rows);
        Assert.Equal("1 KB", new InfoField("size", "Dimensione", "1 KB").Create(Texts, PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact)).Read());
        window.Close();
    }, CancellationToken.None);

}
