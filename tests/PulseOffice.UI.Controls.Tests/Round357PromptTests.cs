using Avalonia.Controls;
using Avalonia.LogicalTree;
using PulseOffice.Localization;
using PulseOffice.Security;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Prompts;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round357PromptTests
{
    [Fact]
    public Task A_single_way_to_protect_shows_no_choice_row() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var dialogs = new Dialogs(new() { ["password"] = "x", ["confirm"] = "x" });
        var prompt = new DocumentPasswordPrompt(dialogs, null!, new TextCatalog(UiLanguage.English));

        var answer = await prompt.AskProtectionAsync("a.docx", isProtected: false, allowsRecipients: false, OpenPgpKeyProblem.None, CancellationToken.None);

        Assert.Equal(new PasswordRequest("x"), answer);
        Assert.Empty(dialogs.Shown!.GetLogicalDescendants().OfType<IconChoiceGroup>());
    }, CancellationToken.None);

    private sealed class Dialogs(Dictionary<string, object> answer) : IDialogService
    {
        public Control? Shown { get; private set; }

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
        {
            Shown = content;
            return Task.FromResult((TResult?)(object)answer);
        }

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }
}
