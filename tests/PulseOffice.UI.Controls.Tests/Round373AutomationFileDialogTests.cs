using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round373AutomationFileDialogTests
{
    private sealed class OneFile : IFileDialogService
    {
        public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
            Task.FromResult<ChosenFile?>(new ChosenFile("/x/a.png", "a.png") { OpenRead = _ => Task.FromResult<Stream>(new MemoryStream()), OpenWrite = _ => Task.FromResult<Stream>(new MemoryStream()) });

        public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
            Task.FromResult<ChosenFile?>(null);
    }

    private readonly ManualTime _time = new();
    private readonly AutomationStartedCommands _automation = new();
    private readonly NotificationHistory _history;
    private readonly AutomationGuardedFileDialogService _dialogs;

    public Round373AutomationFileDialogTests()
    {
        _history = new NotificationHistory(_time);
        _dialogs = new AutomationGuardedFileDialogService(new OneFile(), _automation,
            new StatusBarService(_time, new NotificationCenter(_time), _history), new TextCatalog(UiLanguage.English));
    }

    [Fact]
    public async Task A_dialog_opened_by_a_macro_cannot_reach_a_file_chooser_until_its_command_ends()
    {
        var command = new TaskCompletionSource();
        var tracked = _automation.Track(command.Task);

        Assert.Null(await _dialogs.OpenFileAsync("Browse", [], TestContext.Current.CancellationToken));
        Assert.NotEmpty(_history.Entries);

        command.SetResult();
        await tracked;
        Assert.NotNull(await _dialogs.OpenFileAsync("Browse", [], TestContext.Current.CancellationToken));
    }
}
