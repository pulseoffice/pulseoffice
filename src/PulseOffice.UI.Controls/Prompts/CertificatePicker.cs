using System.Security.Cryptography.X509Certificates;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Security;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Prompts;

public sealed record CertificateAnswer(X509Certificate2? Certificate);

public sealed record CertificateField(string Key, string Label, ICertificateChoices Choices) : CustomFormField(Key, Label)
{
    public override FormFieldEditor Create(ITextCatalog texts, DesignTokens.Metrics metrics)
    {
        var picker = new CertificatePicker(Choices, texts, metrics);
        return new FormFieldEditor(picker, () => new CertificateAnswer(picker.Chosen), Labelled: false) { ValidateAsync = picker.ResolveAsync };
    }
}

public sealed class CertificatePicker : UserControl, INaturalWidth
{
    private const double PreferredEditorWidth = 480;

    private readonly ICertificateChoices _choices;
    private readonly ITextCatalog _texts;
    private readonly ComboBox _certificates;
    private readonly TextBox _file;
    private readonly TextBox _password = new() { PasswordChar = '•' };
    private readonly RadioButton _installed;
    private readonly TextBlock _problem;
    private IReadOnlyList<X509Certificate2>? _loaded;

    public CertificatePicker(ICertificateChoices choices, ITextCatalog texts, DesignTokens.Metrics metrics)
    {
        _choices = choices ?? throw new ArgumentNullException(nameof(choices));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        _installed = new RadioButton { Content = texts["signature.source.installed"], GroupName = "signatureSource", IsChecked = true };
        var fromFile = new RadioButton { Content = texts["signature.source.file"], GroupName = "signatureSource" };
        var sources = new StackPanel { Orientation = Orientation.Horizontal, Spacing = metrics.SpacingLarge, Children = { _installed, fromFile } };

        _certificates = new ComboBox { PlaceholderText = texts["signature.certificate.placeholder"], HorizontalAlignment = HorizontalAlignment.Stretch };
        _certificates.DropDownOpened += (_, _) => Load();

        _file = new TextBox { PlaceholderText = texts["signature.fromFile.placeholder"] };
        AutomationProperties.SetName(_file, texts["signature.fromFile"]);
        var browse = new Button { Content = texts["signature.fromFile.browse"], VerticalAlignment = VerticalAlignment.Center };
        browse.Click += (_, _) => _ = BrowseAsync(browse);
        var picker = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = metrics.SpacingSmall };
        Grid.SetColumn(browse, 1);
        picker.Children.Add(_file);
        picker.Children.Add(browse);

        _problem = new TextBlock { FontSize = metrics.FontSizeSmall, TextWrapping = TextWrapping.Wrap, IsVisible = false }
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.Danger);
        AutomationProperties.SetLiveSetting(_problem, AutomationLiveSetting.Assertive);

        var certificateRow = new DialogRow(texts["signature.certificate"], _certificates, metrics);
        var fileRow = new DialogRow(texts["signature.fromFile"], picker, metrics);
        var passwordRow = new DialogRow(texts["signature.password"], _password, metrics);
        Content = new StackPanel
        {
            Spacing = metrics.SpacingMedium,
            Children =
            {
                new DialogRow(texts["signature.source"], sources, metrics),
                certificateRow,
                fileRow,
                passwordRow,
                new DialogRow(null, _problem, metrics, DialogRowKind.Indented),
            },
        };

        void Show()
        {
            var installed = FromStore;
            certificateRow.IsVisible = installed;
            fileRow.IsVisible = !installed;
            passwordRow.IsVisible = !installed;
            Report(null);
        }

        _installed.IsCheckedChanged += (_, _) => Show();
        _certificates.SelectionChanged += (_, _) => Report(null);
        _file.TextChanged += (_, _) => Report(null);
        _password.TextChanged += (_, _) => Report(null);
        Show();
    }

    public double NaturalWidth => PreferredEditorWidth;

    public X509Certificate2? Chosen { get; private set; }

    public string Problem => _problem.IsVisible ? _problem.Text ?? string.Empty : string.Empty;

    private bool FromStore => _installed.IsChecked == true;

    public Task<bool> ResolveAsync() => FromStore ? Task.FromResult(ResolveInstalled()) : ResolveFileAsync();

    private bool ResolveInstalled()
    {
        Load();
        Chosen = _loaded is { } loaded && _certificates.SelectedIndex >= 0 && _certificates.SelectedIndex < loaded.Count
            ? loaded[_certificates.SelectedIndex]
            : null;
        if (Chosen is not null) return true;

        Report(_texts["signature.noCertificate"]);
        return false;
    }

    private async Task<bool> ResolveFileAsync()
    {
        if (_file.Text?.Trim() is not { Length: > 0 } path)
        {
            Report(_texts["signature.file.missing"], _file);
            return false;
        }

        var reading = await _choices.OpenAsync(path, _password.Text ?? string.Empty).ConfigureAwait(true);
        Chosen = reading.Certificate;
        switch (reading.Status)
        {
            case CertificateFileStatus.Opened:
                return true;
            case CertificateFileStatus.WrongPassword:
                Report(_texts["signature.file.wrongPassword"], _password);
                return false;
            default:
                Report(_texts["signature.file.unusable"], _file);
                return false;
        }
    }

    private async Task BrowseAsync(Button browse)
    {
        browse.IsEnabled = false;
        try
        {
            if (await _choices.BrowseAsync().ConfigureAwait(true) is { Length: > 0 } path) _file.Text = path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or InvalidOperationException or NotSupportedException or OperationCanceledException)
        {
        }
        finally
        {
            browse.IsEnabled = true;
        }
    }

    private void Load()
    {
        if (_loaded is not null) return;
        _loaded = _choices.Installed();
        _certificates.ItemsSource = _loaded.Select(certificate => SignerIdentity.From(certificate).Name).ToList();
        if (_certificates.ItemCount > 0 && _certificates.SelectedIndex < 0) _certificates.SelectedIndex = 0;
    }

    private void Report(string? problem, TextBox? at = null)
    {
        _problem.Text = problem ?? string.Empty;
        _problem.IsVisible = problem is not null;
        _file.Classes.Set("invalid", ReferenceEquals(at, _file));
        _password.Classes.Set("invalid", ReferenceEquals(at, _password));
        if (at is null) return;
        at.Focus();
        at.SelectAll();
    }
}
