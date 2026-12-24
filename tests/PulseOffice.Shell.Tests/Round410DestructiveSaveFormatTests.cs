using System.Reflection;
using Avalonia.Controls;
using PulseOffice.Formats;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round410DestructiveSaveFormatTests
{
    public class NeverAskingSettings : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.ReturnType == typeof(bool) ? false : null;
    }

    private sealed class CancellingDialogs : IDialogService
    {
        public int Shown { get; private set; }

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
        {
            Shown++;
            return Task.FromResult<TResult?>(default);
        }

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result) { }
    }

    [Fact]
    public async Task Characters_the_format_cannot_hold_are_asked_about_even_when_the_format_is_always_kept()
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var dialogs = new CancellingDialogs();
        var kept = new KeptSaveFormats(new DocumentWorkspace());
        kept.Keep("/x/note.txt");
        var prompt = new SaveFormatPrompt(dialogs, DispatchProxy.Create<ISettingsService, NeverAskingSettings>(),
            new DocumentFormatFamily(new FixedDefaultSaveFormat(false)), texts, new DiagnosticTexts(texts), new UnattendedOpening(), new FixedDefaultSaveFormat(true), kept);
        var loss = Diagnostic.Warning("TXT003", "Characters are written as '?'.").With("2", "windows-1252").Destructive();

        Assert.Equal(SaveFormatChoice.KeepCurrent, await prompt.AskAsync("/x/note.txt", new FidelityReport([]), TestContext.Current.CancellationToken));
        Assert.Equal(SaveFormatChoice.Cancel, await prompt.AskAsync("/x/note.txt", new FidelityReport([loss]), TestContext.Current.CancellationToken));
        Assert.Equal(1, dialogs.Shown);
        Assert.Contains("Europa occidentale (Windows-1252)", new DiagnosticTexts(texts).Describe(loss), StringComparison.Ordinal);
    }
}
