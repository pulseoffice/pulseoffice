using PulseOffice.Localization;
using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Services;

public enum SaveTargetAnswer
{
    Cancel,
    Proceed,
    ChooseAnother,
}

public interface ISaveTargetPrompt
{
    Task<bool?> KeepsExtensionAsync(string path, FileFilter selected, CancellationToken ct = default);

    Task<SaveTargetAnswer> ConfirmReplacementAsync(string path, CancellationToken ct = default);

    Task<SaveTargetAnswer> RefuseOpenDocumentAsync(string path, string document, CancellationToken ct = default);
}

public sealed class SaveTargetPrompt(IDialogService dialogs, ITextCatalog texts) : ISaveTargetPrompt
{
    public async Task<bool?> KeepsExtensionAsync(string path, FileFilter selected, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(selected);
        var typed = Path.GetExtension(path);
        return await AskAsync(
            "save.target.format.heading",
            texts.Format("save.target.format.question", Path.GetFileName(path), typed, selected.Name),
            string.Empty,
            [
                new PromptChoice(selected.Name, false, IsDefault: true),
                new PromptChoice(texts.Format("save.target.format.keep", typed), true),
                new PromptChoice(texts["close.cancel"], SaveTargetAnswer.Cancel, IsCancel: true),
            ], ct).ConfigureAwait(true) as bool?;
    }

    public async Task<SaveTargetAnswer> ConfirmReplacementAsync(string path, CancellationToken ct = default) =>
        await AskAsync(
            "save.target.replace.heading",
            texts.Format("save.target.replace.question", Path.GetFileName(path)),
            texts.Format("save.target.replace.explanation", Path.GetDirectoryName(path) ?? string.Empty),
            [
                new PromptChoice(texts["save.target.replace.proceed"], SaveTargetAnswer.Proceed),
                new PromptChoice(texts["save.target.another"], SaveTargetAnswer.ChooseAnother, IsDefault: true),
                new PromptChoice(texts["close.cancel"], SaveTargetAnswer.Cancel, IsCancel: true),
            ], ct).ConfigureAwait(true) is SaveTargetAnswer answer ? answer : SaveTargetAnswer.Cancel;

    public async Task<SaveTargetAnswer> RefuseOpenDocumentAsync(string path, string document, CancellationToken ct = default) =>
        await AskAsync(
            "save.target.open.heading",
            texts.Format("save.target.open.question", Path.GetFileName(path), document),
            texts["save.target.open.explanation"],
            [
                new PromptChoice(texts["save.target.another"], SaveTargetAnswer.ChooseAnother, IsDefault: true),
                new PromptChoice(texts["close.cancel"], SaveTargetAnswer.Cancel, IsCancel: true),
            ], ct).ConfigureAwait(true) is SaveTargetAnswer answer ? answer : SaveTargetAnswer.Cancel;

    private Task<object?> AskAsync(string heading, string question, string explanation, IReadOnlyList<PromptChoice> choices, CancellationToken ct) =>
        dialogs.ShowAsync<object>(
            new ChoicePromptView(question, explanation, choices, texts),
            new DialogOptions { TitleKey = heading, PreferredWidth = 520, CanCancelWithEscape = true },
            ct);
}
