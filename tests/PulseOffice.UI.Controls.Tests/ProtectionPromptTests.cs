using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Prompts;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ProtectionPromptTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task One_dialog_chooses_the_method_and_takes_the_password() => Session.Dispatch(async () =>
    {
        var dialogs = new Dialogs(new() { ["method"] = 0, ["password"] = "secret", ["confirm"] = "secret" });
        var prompt = new DocumentPasswordPrompt(dialogs, null!, new TextCatalog(UiLanguage.English));

        var answer = await prompt.AskProtectionAsync("a.odt", isProtected: false, allowsRecipients: true, OpenPgpKeyProblem.None, CancellationToken.None);

        Assert.Equal(new PasswordRequest("secret"), answer);
        Assert.Equal(1, dialogs.Shown);
    }, CancellationToken.None);

    [Fact]
    public Task Removing_protection_needs_no_second_dialog() => Session.Dispatch(async () =>
    {
        var dialogs = new Dialogs(new() { ["method"] = 2, ["password"] = string.Empty, ["confirm"] = string.Empty });
        var prompt = new DocumentPasswordPrompt(dialogs, null!, new TextCatalog(UiLanguage.English));

        var answer = await prompt.AskProtectionAsync("a.odt", isProtected: true, allowsRecipients: true, OpenPgpKeyProblem.None, CancellationToken.None);

        Assert.Equal(new PasswordRequest(null), answer);
        Assert.Equal(1, dialogs.Shown);
    }, CancellationToken.None);

    private sealed class Dialogs(Dictionary<string, object> answer) : IDialogService
    {
        public int Shown { get; private set; }

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
        {
            Shown++;
            return Task.FromResult((TResult?)(object)answer);
        }

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }
}
