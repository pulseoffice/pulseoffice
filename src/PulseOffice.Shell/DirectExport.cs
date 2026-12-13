using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public enum DirectExportAnswer { Cancel, Replace, Choose }

public interface IDirectExport
{
    Task<ChosenFile?> TargetAsync(string documentPath, string target, Func<Task<ChosenFile?>> choose, CancellationToken ct = default);

    Task<ChosenFile?> ElsewhereAsync(string target, string reason, Func<Task<ChosenFile?>> choose, CancellationToken ct = default);

    void Remember(string? documentPath, string target);
}

public sealed class DirectExport(IDialogService dialogs, ITextCatalog texts) : IDirectExport
{
    private readonly Dictionary<string, string> _writtenFrom = new(StringComparer.Ordinal);

    public async Task<ChosenFile?> TargetAsync(string documentPath, string target, Func<Task<ChosenFile?>> choose, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);
        ArgumentException.ThrowIfNullOrEmpty(target);
        ArgumentNullException.ThrowIfNull(choose);

        var full = Path.GetFullPath(target);
        if (!File.Exists(full) || _writtenFrom.GetValueOrDefault(full) == Path.GetFullPath(documentPath)) return LocalFile(full);

        return await AskAsync(
            "export.replace.title",
            texts.Format("export.replace.question", Path.GetFileName(full)),
            texts["export.replace.explanation"],
            [
                new PromptChoice(texts["export.replace.proceed"], DirectExportAnswer.Replace),
                new PromptChoice(texts["export.chooseAnother"], DirectExportAnswer.Choose),
                new PromptChoice(texts["close.cancel"], DirectExportAnswer.Cancel, IsDefault: true, IsCancel: true),
            ], ct).ConfigureAwait(true) switch
        {
            DirectExportAnswer.Replace => LocalFile(full),
            DirectExportAnswer.Choose => await choose().ConfigureAwait(true),
            _ => null,
        };
    }

    public async Task<ChosenFile?> ElsewhereAsync(string target, string reason, Func<Task<ChosenFile?>> choose, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(choose);

        return await AskAsync(
            "export.elsewhere.title",
            texts.Format("export.elsewhere.question", Path.GetFileName(target)),
            reason,
            [
                new PromptChoice(texts["export.chooseAnother"], DirectExportAnswer.Choose, IsDefault: true),
                new PromptChoice(texts["close.cancel"], DirectExportAnswer.Cancel, IsCancel: true),
            ], ct).ConfigureAwait(true) == DirectExportAnswer.Choose
            ? await choose().ConfigureAwait(true)
            : null;
    }

    public void Remember(string? documentPath, string target)
    {
        if (documentPath is { Length: > 0 }) _writtenFrom[Path.GetFullPath(target)] = Path.GetFullPath(documentPath);
    }

    private async Task<DirectExportAnswer> AskAsync(string titleKey, string question, string explanation, IReadOnlyList<PromptChoice> choices, CancellationToken ct) =>
        await dialogs.ShowAsync<object>(
            new ChoicePromptView(question, explanation, choices, texts),
            new DialogOptions { TitleKey = titleKey, PreferredWidth = 480, CanCancelWithEscape = true },
            ct).ConfigureAwait(true) is DirectExportAnswer answer ? answer : DirectExportAnswer.Cancel;

    private static ChosenFile LocalFile(string path) => new(path, Path.GetFileName(path))
    {
        OpenRead = _ => Task.FromResult<Stream>(File.OpenRead(path)),
        OpenWrite = _ => Task.FromResult<Stream>(File.Create(path)),
    };
}
