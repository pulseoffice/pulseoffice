using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public enum SaveFormatChoice
{
    KeepCurrent,
    UseNative,
    Cancel,
}

public interface ISaveFormatPrompt
{
    Task<SaveFormatChoice> AskAsync(string path, CancellationToken ct = default);
}

public sealed class SaveFormatPrompt(
    IDialogService dialogs,
    ISettingsService settings,
    IDocumentFormatFamily families,
    ITextCatalog texts,
    IUnattendedOpening unattended,
    IDefaultSaveFormat defaultFormat) : ISaveFormatPrompt
{
    private const string OpenDocumentFamily = "ODF";
    private const string KeepAlways = "always";

    public async Task<SaveFormatChoice> AskAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        if (unattended.IsActive) return SaveFormatChoice.KeepCurrent;
        if (families.Of(path) == OpenDocumentFamily) return SaveFormatChoice.KeepCurrent;
        if (defaultFormat.PrefersOfficeOpenXml) return SaveFormatChoice.KeepCurrent;
        if (!settings.Get<bool>(ShellSettingKeys.AskFormatOnSave)) return SaveFormatChoice.KeepCurrent;

        var format = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();

        var view = new ChoicePromptView(
            texts.Format("save.format.question", Path.GetFileName(path), format),
            texts["save.format.explanation"],
            [
                new PromptChoice(texts.Format("save.format.keep", format), SaveFormatChoice.KeepCurrent, IsDefault: true),
                new PromptChoice(texts["save.format.native"], SaveFormatChoice.UseNative),
                new PromptChoice(texts["save.format.always"], KeepAlways),
                new PromptChoice(texts["close.cancel"], SaveFormatChoice.Cancel, IsCancel: true),
            ],
            texts);

        var chosen = await dialogs.ShowAsync<object>(
            view,
            new DialogOptions { TitleKey = "save.format.heading", PreferredWidth = 520, CanCancelWithEscape = true },
            ct).ConfigureAwait(true);

        switch (chosen)
        {
            case KeepAlways:
                settings.Set(ShellSettingKeys.AskFormatOnSave, false);
                return SaveFormatChoice.KeepCurrent;
            case SaveFormatChoice choice:
                return choice;
            default:
                return SaveFormatChoice.Cancel;
        }
    }
}
