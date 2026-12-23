using System.Reflection;
using System.Runtime.InteropServices;
using PulseOffice.Drawing.Assets;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell.About;

public interface IAboutDialog
{
    AboutFacts Facts();

    Task ShowAsync(CancellationToken cancellationToken = default);
}

public interface IAboutLicence
{
    string Text();
}

public sealed class EmbeddedAboutLicence : IAboutLicence
{
    public string Text()
    {
        using var stream = typeof(EmbeddedAboutLicence).Assembly.GetManifestResourceStream("PulseOffice.LICENSE");
        if (stream is null) return string.Empty;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

public sealed class AboutDialog(IDialogService dialogs, ITextCatalog texts, IAboutLicence licence, PulseOffice.UI.Controls.Opening.IReportedOpening opener) : IAboutDialog
{
    private static readonly AboutCredit[] Components =
    [
        new("about.credit.dictionary.en", "SCOWL"),
        new("about.credit.dictionary.it", "GPL-3.0-only"),
        new("about.credit.dictionary.de", "GPL-2.0-only OR GPL-3.0-only"),
        new("about.credit.dictionary.es", "GPL-3.0-only OR LGPL-3.0-only OR MPL-1.1"),
        new("about.credit.dictionary.fr", "MPL-2.0"),
        new("about.credit.thesaurus.en", "WordNet 3.0"),
        new("about.credit.thesaurus.it", "GPL-3.0-only"),
        new("about.credit.thesaurus.de", "LGPL-2.1-or-later"),
        new("about.credit.thesaurus.es", "LGPL-2.1-or-later"),
        new("about.credit.thesaurus.fr", "LGPL-2.1-or-later"),
        new("about.credit.hyphenation.en", "LGPL-2.1-or-later"),
        new("about.credit.hyphenation.it", "LGPL-2.1-only"),
        new("about.credit.hyphenation.de", "LGPL-2.1-or-later"),
        new("about.credit.hyphenation.es", "GPL-3.0-or-later"),
        new("about.credit.hyphenation.fr", "LGPL-2.1-or-later"),
        new("about.credit.autocorrect", "MPL-2.0"),
    ];

    private static readonly AboutLibrary[] Libraries =
    [
        new(".NET", "MIT"),
        new("Avalonia", "MIT"),
        new("Inter", "OFL-1.1"),
        new("AvaloniaEdit, TextMateSharp", "MIT"),
        new("CommunityToolkit.Mvvm", "MIT"),
        new("Microsoft.Extensions", "MIT"),
        new("DocumentFormat.OpenXml", "MIT"),
        new("SkiaSharp, Svg.Skia", "MIT"),
        new("HarfBuzzSharp", "MIT"),
        new("Tmds.DBus.Protocol", "MIT"),
        new("Jint", "BSD-2-Clause"),
        new("IronPython", "Apache-2.0"),
        new("Python.NET (pythonnet)", "MIT"),
        new("WeCantSpell.Hunspell", "MPL-1.1 OR GPL-2.0 OR LGPL-2.1"),
        new("BouncyCastle", "MIT"),
        new("Serilog", "Apache-2.0"),
        new("Vortice.MediaFoundation", "MIT"),
        new("Microsoft.Data.SqlClient, Microsoft.Data.Sqlite, System.Data.Odbc", "MIT"),
        new("Npgsql", "PostgreSQL"),
        new("MySqlConnector", "MIT"),
    ];

    private static readonly AboutLink[] Links =
    [
        new("about.link.website", "https://pulseoffice.github.io/"),
        new("about.link.repository", "https://github.com/pulseoffice/pulseoffice"),
        new("about.link.releases", "https://github.com/pulseoffice/pulseoffice/releases"),
    ];

    public AboutFacts Facts()
    {
        var assembly = Assembly.GetEntryAssembly() ?? typeof(AboutDialog).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString() ?? "0";
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        if (plus > 0) version = version[..plus];
        return new AboutFacts(
            version,
            RuntimeInformation.FrameworkDescription,
            $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})",
            [.. AssetCatalog.BundledIcons, .. AssetCatalog.BundledStickers])
        {
            Components = Components,
            Links = Links,
            Libraries = Libraries,
        };
    }

    public Task ShowAsync(CancellationToken cancellationToken = default) =>
        dialogs.ShowAsync<object>(new AboutView(Facts(), texts, licence.Text, url => opener.OpenUrl(url)),
            new DialogOptions { TitleKey = "command.shell.help.about.title", PreferredWidth = 560 }, cancellationToken);
}
