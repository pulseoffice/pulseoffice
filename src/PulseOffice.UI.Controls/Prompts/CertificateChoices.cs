using System.Security.Cryptography.X509Certificates;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Security;

namespace PulseOffice.UI.Controls.Prompts;

public interface ICertificateChoices
{
    IReadOnlyList<X509Certificate2> Installed();

    Task<string?> BrowseAsync();

    Task<CertificateFileReading> OpenAsync(string path, string password);

    CertificateChoiceMemory? Last { get => null; set { } }
}

public sealed record CertificateChoiceMemory(bool FromFile, string? FilePath, string? Thumbprint);

public sealed class CertificateChoices(ICertificateSource certificates, IFileDialogService files, ITextCatalog texts) : ICertificateChoices
{
    public IReadOnlyList<X509Certificate2> Installed() => certificates.Personal();

    public CertificateChoiceMemory? Last { get; set; }

    public async Task<string?> BrowseAsync()
    {
        var chosen = await files.OpenFileAsync(texts["signature.fromFile.choose"], [new FileFilter("PKCS #12", ["*.pfx", "*.p12"])]).ConfigureAwait(true);
        if (chosen is null) return null;
        await using (chosen) return chosen.Path;
    }

    public Task<CertificateFileReading> OpenAsync(string path, string password) =>
        Task.Run(() => certificates.FromFile(path, password));
}
