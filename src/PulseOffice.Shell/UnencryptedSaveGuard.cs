using System.Runtime.CompilerServices;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public enum UnencryptedSaveAnswer { Cancel, Proceed, UseOpenDocument }

public interface IUnencryptedSaveGuard
{
    Task<UnencryptedSaveAnswer> AskSaveAsync(OpenDocument document, string path, CancellationToken ct = default);

    Task<bool> AskOpenDocumentAsync(string documentName, CancellationToken ct = default);
}

public sealed class UnencryptedSaveGuard(IDialogService dialogs, ITextCatalog texts) : IUnencryptedSaveGuard
{
    private readonly ConditionalWeakTable<OpenDocument, HashSet<string>> _accepted = [];

    public async Task<UnencryptedSaveAnswer> AskSaveAsync(OpenDocument document, string path, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrEmpty(path);

        var accepted = _accepted.GetValue(document, _ => new HashSet<string>(StringComparer.Ordinal));
        if (accepted.Contains(path)) return UnencryptedSaveAnswer.Proceed;

        var answer = await AskAsync(Path.GetFileName(path), "save.unencrypted.explanation",
        [
            new PromptChoice(texts["save.unencrypted.openDocument"], UnencryptedSaveAnswer.UseOpenDocument, IsDefault: true),
            new PromptChoice(texts["save.unencrypted.proceed"], UnencryptedSaveAnswer.Proceed),
            new PromptChoice(texts["close.cancel"], UnencryptedSaveAnswer.Cancel, IsCancel: true),
        ], ct).ConfigureAwait(true);

        if (answer == UnencryptedSaveAnswer.Proceed) accepted.Add(path);
        return answer;
    }

    public async Task<bool> AskOpenDocumentAsync(string documentName, CancellationToken ct = default) =>
        await AskAsync(documentName, "password.unsupportedFormat.explanation",
        [
            new PromptChoice(texts["save.unencrypted.openDocument"], UnencryptedSaveAnswer.UseOpenDocument, IsDefault: true),
            new PromptChoice(texts["close.cancel"], UnencryptedSaveAnswer.Cancel, IsCancel: true),
        ], ct).ConfigureAwait(true) == UnencryptedSaveAnswer.UseOpenDocument;

    private async Task<UnencryptedSaveAnswer> AskAsync(string name, string explanationKey, IReadOnlyList<PromptChoice> choices, CancellationToken ct) =>
        await dialogs.ShowAsync<object>(
            new ChoicePromptView(texts.Format("save.unencrypted.question", name), texts[explanationKey], choices, texts),
            new DialogOptions { TitleKey = "save.unencrypted.heading", PreferredWidth = 520, CanCancelWithEscape = true },
            ct).ConfigureAwait(true) is UnencryptedSaveAnswer answer ? answer : UnencryptedSaveAnswer.Cancel;
}
