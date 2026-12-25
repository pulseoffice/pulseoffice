using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Scripting.Editor;

public enum UnsavedMacroDecision
{
    Save,
    Discard,
    Cancel,
}

public interface IUnsavedMacroPrompt
{
    Task<UnsavedMacroDecision> AskAsync(string macro);
}

public sealed class UnsavedMacroPrompt(IDialogService dialogs, ITextCatalog texts) : IUnsavedMacroPrompt
{
    public async Task<UnsavedMacroDecision> AskAsync(string macro)
    {
        var view = new ChoicePromptView(
            texts.Format("close.unsaved.single", macro),
            texts["macro.unsaved.explanation"],
            [
                new PromptChoice(texts["close.save"], UnsavedMacroDecision.Save, IsDefault: true),
                new PromptChoice(texts["close.discard"], UnsavedMacroDecision.Discard),
                new PromptChoice(texts["close.cancel"], UnsavedMacroDecision.Cancel, IsCancel: true),
            ],
            texts);

        var chosen = await dialogs.ShowAsync<object>(
            view,
            new DialogOptions { TitleKey = "close.unsaved.heading", PreferredWidth = 520 }).ConfigureAwait(true);

        return chosen as UnsavedMacroDecision? ?? UnsavedMacroDecision.Cancel;
    }
}
