using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Prompts;

public enum OpenPgpKeyProblem { None, WrongPassphrase, NoMatchingKey, InvalidKeyFile }

public sealed record SecretKeyAnswer(string KeyFile, string Passphrase);

public abstract record ProtectionRequest;

public sealed record PasswordRequest(string? Password) : ProtectionRequest;

public sealed record RecipientsRequest(IReadOnlyList<string> KeyFiles) : ProtectionRequest;

public interface IDocumentPasswordPrompt
{
    Task<string?> AskAsync(string documentName, bool retry, CancellationToken ct);

    Task<string?> AskAsync(string documentName, bool retry, PulseOffice.Foundation.Modules.ModuleKind? accent, CancellationToken ct) =>
        AskAsync(documentName, retry, ct);

    Task<SecretKeyAnswer?> AskSecretKeyAsync(string documentName, OpenPgpKeyProblem problem, CancellationToken ct);

    Task<SecretKeyAnswer?> AskSecretKeyAsync(string documentName, OpenPgpKeyProblem problem, PulseOffice.Foundation.Modules.ModuleKind? accent, CancellationToken ct) =>
        AskSecretKeyAsync(documentName, problem, ct);

    Task<ProtectionRequest?> AskProtectionAsync(string documentName, bool isProtected, OpenPgpKeyProblem problem, CancellationToken ct);
}

public sealed class DocumentPasswordPrompt(IDialogService dialogs, IFileDialogService files, ITextCatalog texts, PulseOffice.UI.Icons.IIconCatalog? icons = null) : IDocumentPasswordPrompt
{
    private const char PathSeparator = ';';
    private static readonly IReadOnlyList<string> KeyExtensions = ["asc", "gpg", "pgp", "key"];

    private enum Method { Password, Recipients, Remove }

    public Task<string?> AskAsync(string documentName, bool retry, CancellationToken ct) => AskAsync(documentName, retry, null, ct);

    public async Task<string?> AskAsync(string documentName, bool retry, PulseOffice.Foundation.Modules.ModuleKind? accent, CancellationToken ct)
    {
        var answers = await AskFormAsync(
            texts.Format(retry ? "password.open.wrong" : "password.open.explanation", documentName),
            [new TextField("password", texts["password.field"]) { Secret = true }],
            "password.open.title", ct, accent).ConfigureAwait(true);
        return answers?.GetValueOrDefault("password") as string;
    }

    public Task<SecretKeyAnswer?> AskSecretKeyAsync(string documentName, OpenPgpKeyProblem problem, CancellationToken ct) =>
        AskSecretKeyAsync(documentName, problem, null, ct);

    public async Task<SecretKeyAnswer?> AskSecretKeyAsync(string documentName, OpenPgpKeyProblem problem, PulseOffice.Foundation.Modules.ModuleKind? accent, CancellationToken ct)
    {
        var answers = await AskFormAsync(
            texts.Format(ProblemKey(problem, "openPgp.open.explanation"), documentName),
            [
                new PathField("key", texts["openPgp.secretKey"], string.Empty, BrowseOneAsync),
                new TextField("passphrase", texts["openPgp.passphrase"]) { Secret = true },
            ],
            "openPgp.open.title", ct, accent).ConfigureAwait(true);
        if (answers is null) return null;
        return new SecretKeyAnswer(answers.GetValueOrDefault("key") as string ?? string.Empty, answers.GetValueOrDefault("passphrase") as string ?? string.Empty);
    }

    public Task<ProtectionRequest?> AskProtectionAsync(string documentName, bool isProtected, OpenPgpKeyProblem problem, CancellationToken ct) =>
        problem == OpenPgpKeyProblem.None
            ? AskProtectionFormAsync(documentName, isProtected, ct)
            : AskRecipientsAsync(documentName, problem, ct);

    private async Task<ProtectionRequest?> AskProtectionFormAsync(string documentName, bool isProtected, CancellationToken ct)
    {
        var recipients = !OfficeOpenXml(documentName);
        List<Method> methods = [Method.Password, .. recipients ? new[] { Method.Recipients } : [], .. isProtected ? new[] { Method.Remove } : []];
        var choices = methods.Select(method => method switch
        {
            Method.Password => new Choices.IconChoice("password", "encrypt.password", texts["encrypt.password"]),
            Method.Recipients => new Choices.IconChoice("recipients", "encrypt.recipients", texts["encrypt.recipients"]),
            _ => new Choices.IconChoice("remove", "encrypt.remove", texts["encrypt.remove"]),
        }).ToList();
        bool Chosen(IReadOnlyDictionary<string, object> values, Method method) =>
            values.TryGetValue("method", out var value) && Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture) is var index
            && index >= 0 && index < methods.Count && methods[index] == method;

        var explanation = texts.Format("encrypt.question", documentName) + Environment.NewLine + texts["encrypt.explanation"]
            + (recipients ? string.Empty : Environment.NewLine + texts["encrypt.recipients.openDocumentOnly"]);
        var answers = await AskFormAsync(
            explanation,
            [
                new Choices.IconChoiceField("method", texts["encrypt.method"], choices, icons) { ShowLabels = true, Columns = choices.Count },
                new TextField("password", texts["password.field"]) { Secret = true, ShownWhen = values => Chosen(values, Method.Password) },
                new TextField("confirm", texts["password.confirm"])
                {
                    Secret = true,
                    ShownWhen = values => Chosen(values, Method.Password),
                    Problem = values => Equals(values.GetValueOrDefault("password"), values.GetValueOrDefault("confirm"))
                        ? null
                        : texts.Format("password.save.mismatch", documentName),
                },
                new PathField("keys", texts["openPgp.publicKeys"], string.Empty, BrowseManyAsync, texts["openPgp.publicKeys.placeholder"])
                {
                    ShownWhen = values => Chosen(values, Method.Recipients),
                },
            ],
            "password.save.title", ct).ConfigureAwait(true);
        if (answers is null) return null;

        if (Chosen(answers, Method.Remove)) return new PasswordRequest(null);
        if (Chosen(answers, Method.Recipients)) return new RecipientsRequest(Paths(answers));
        var password = answers.GetValueOrDefault("password") as string ?? string.Empty;
        var confirm = answers.GetValueOrDefault("confirm") as string ?? string.Empty;
        if (password != confirm) return null;
        return new PasswordRequest(password.Length == 0 ? null : password);
    }

    private static bool OfficeOpenXml(string documentName) =>
        Path.GetExtension(documentName).ToLowerInvariant() is ".docx" or ".docm" or ".dotx" or ".dotm" or ".xlsx" or ".xlsm" or ".xltx" or ".xltm" or ".pptx" or ".pptm" or ".potx" or ".potm";

    private IReadOnlyList<string> Paths(IReadOnlyDictionary<string, object> answers) =>
        (answers.GetValueOrDefault("keys") as string ?? string.Empty)
            .Split(PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private async Task<ProtectionRequest?> AskRecipientsAsync(string documentName, OpenPgpKeyProblem problem, CancellationToken ct)
    {
        var answers = await AskFormAsync(
            texts.Format(ProblemKey(problem, "openPgp.recipients.explanation"), documentName),
            [new PathField("keys", texts["openPgp.publicKeys"], string.Empty, BrowseManyAsync, texts["openPgp.publicKeys.placeholder"])],
            "openPgp.recipients.title", ct).ConfigureAwait(true);
        return answers is null ? null : new RecipientsRequest(Paths(answers));
    }

    private string ProblemKey(OpenPgpKeyProblem problem, string fallback) => problem switch
    {
        OpenPgpKeyProblem.WrongPassphrase => "openPgp.problem.passphrase",
        OpenPgpKeyProblem.NoMatchingKey => "openPgp.problem.noKey",
        OpenPgpKeyProblem.InvalidKeyFile => "openPgp.problem.invalid",
        _ => fallback,
    };

    private Task<Dictionary<string, object>?> AskFormAsync(string explanation, IReadOnlyList<FormField> fields, string titleKey, CancellationToken ct, PulseOffice.Foundation.Modules.ModuleKind? accent = null) =>
        dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(explanation, fields, texts),
            new DialogOptions { TitleKey = titleKey, PreferredWidth = 480, Accent = accent },
            ct);

    private async Task<string?> BrowseOneAsync(CancellationToken ct)
    {
        var chosen = await files.OpenFileAsync(texts["openPgp.secretKey"], [KeyFilter()], ct).ConfigureAwait(true);
        if (chosen is null) return null;
        await using (chosen) return chosen.Path;
    }

    private async Task<string?> BrowseManyAsync(CancellationToken ct)
    {
        var chosen = await files.OpenFilesAsync(texts["openPgp.publicKeys"], [KeyFilter()], ct).ConfigureAwait(true);
        var paths = chosen.Select(file => file.Path).ToList();
        foreach (var file in chosen) await file.DisposeAsync().ConfigureAwait(true);
        return paths.Count == 0 ? null : string.Join(PathSeparator, paths);
    }

    private FileFilter KeyFilter() => new(texts["openPgp.keyFiles"], KeyExtensions);
}
