using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Security;
using PulseOffice.UI.Commands.Shortcuts;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Scripting.Editor;

public sealed record MacroRunTarget(
    ModuleKind Module,
    IMacroSignatureHolder Holder,
    IMacroLibrary Library,
    IReadOnlyDictionary<string, object> Globals);

public interface IDocumentMacroLauncher
{
    Task ChooseAndRunAsync(MacroRunTarget target, CancellationToken ct = default);

    Task RunAsync(MacroRunTarget target, string name, CancellationToken ct = default);
}

public sealed class DocumentMacroLauncher(
    IDocumentMacroRunner runner,
    IBoundMacroNotices notices,
    IDialogService dialogs,
    ITextCatalog texts,
    IMacroShortcuts shortcuts,
    IGestureNotation notation) : IDocumentMacroLauncher
{
    public async Task ChooseAndRunAsync(MacroRunTarget target, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        var macros = target.Library.All;
        if (macros.Count == 0)
        {
            await dialogs.ShowAsync<object>(
                new ChoicePromptView(texts["macro.runList.empty"], texts["macro.runList.emptyHint"],
                    [new PromptChoice(texts["prompt.confirm"], false, IsDefault: true, IsCancel: true)], texts),
                new DialogOptions { TitleKey = "macro.runList.title", PreferredWidth = 440 },
                ct).ConfigureAwait(true);
            return;
        }

        var answer = await dialogs.ShowAsync<object>(
            new ChoicePromptView(texts["macro.runList.question"], texts["macro.runList.explanation"],
                [
                    .. macros.Select(macro => new PromptChoice(macro.Name, macro.Name) { Description = Describe(target.Module, macro) }),
                    new PromptChoice(texts["prompt.cancel"], false, IsCancel: true),
                ],
                texts),
            new DialogOptions { TitleKey = "macro.runList.title", PreferredWidth = 440 },
            ct).ConfigureAwait(true);

        if (answer is string name) await RunAsync(target, name, ct).ConfigureAwait(true);
    }

    private string Describe(ModuleKind module, DocumentMacro macro) =>
        shortcuts.GestureOf(module, macro.Name) is { } gesture ? $"{macro.Language} · {notation.Display(gesture)}" : macro.Language.ToString();

    public async Task RunAsync(MacroRunTarget target, string name, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (target.Library.Find(name) is null)
        {
            notices.Missing(name);
            return;
        }

        var result = await runner.RunAsync(new DocumentMacroCall(target.Holder, target.Library, name, target.Module, target.Globals, PulseOffice.UI.Controls.Macros.MacroRunOrigin.User), ct).ConfigureAwait(true);
        notices.Report(name, result);
    }
}
