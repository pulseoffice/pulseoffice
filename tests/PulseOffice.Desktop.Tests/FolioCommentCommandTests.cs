using PulseOffice.Testing;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Documents.Editing;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Review;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class FolioCommentCommandTests : IDisposable
{
    private readonly UiThreadSession Session;

    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-comments-" + Guid.NewGuid().ToString("N"));

    public FolioCommentCommandTests(HeadlessDesktopSession headless)
    {
        Session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class Suite(ServiceProvider provider, CommandRegistry registry, ShellWindow window) : IAsyncDisposable
    {
        public T Service<T>() where T : notnull => provider.GetRequiredService<T>();

        public ShellWindow Window => window;

        public IDocumentWorkspace Workspace => Service<IDocumentWorkspace>();

        public PulseOffice.Documents.UI.Editing.FolioEditor Editor => Service<PulseOffice.Documents.UI.IActiveFolioContext>().Target!.Editor;

        public async Task<CommandOutcome> Run(string id)
        {
            var outcome = await Service<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId(id))!, Workspace.Context);
            Dispatcher.UIThread.RunJobs();
            return outcome;
        }

        public void Type(string text)
        {
            window.KeyTextInput(text);
            Dispatcher.UIThread.RunJobs();
        }

        public ReviewPanel Panel => window.GetVisualDescendants().OfType<ReviewPanel>().Single();

        public ValueTask DisposeAsync()
        {
            window.Close();
            return provider.DisposeAsync();
        }
    }

    private static async Task<Suite> OpenCommented()
    {
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var suite = new Suite(provider, registry, window);
        await suite.Run("shell.file.new.documents");
        ((PulseOffice.UI.Controls.Services.IDocumentFocusTarget)suite.Workspace.Active!.View).FocusDocument();
        Dispatcher.UIThread.RunJobs();
        suite.Type("Testo commentato");
        var editor = suite.Editor;
        editor.SelectAll();
        editor.Change(() => editor.Services.Editor.AddComment(editor.Document, editor.History, editor.Selection, "Carla", DateTimeOffset.Now, "Nota"));
        var paragraph = editor.Document.Body.Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>().First();
        editor.PlaceCaret(new DocumentPosition(paragraph.Id, 3), false);
        Dispatcher.UIThread.RunJobs();
        return suite;
    }

    [Fact]
    public Task Edit_comment_opens_the_balloon_with_the_text_even_when_a_reply_balloon_is_open() => Session.Dispatch(async () =>
    {
        await using var folio = await OpenCommented();

        await folio.Run("folio.comment.reply");
        var edit = await folio.Run("folio.comment.edit");

        var balloon = Assert.IsType<PulseOffice.UI.Controls.Review.CommentBalloon>(folio.Service<PulseOffice.UI.Controls.Review.ICommentBalloon>());
        Assert.Equal(CommandOutcomeKind.Ran, edit.Kind);
        Assert.True(balloon.IsOpen);
        Assert.Equal("Nota", balloon.Editor!.Text);
    }, CancellationToken.None);

    [Fact]
    public Task Delete_all_comments_asks_first_and_keeps_them_when_cancelled() => Session.Dispatch(async () =>
    {
        await using var folio = await OpenCommented();
        var dialogs = folio.Service<PulseOffice.UI.Controls.Services.IDialogService>();

        var cancelled = folio.Run("folio.comment.deleteAll");
        Dispatcher.UIThread.RunJobs();
        Assert.True(dialogs.IsDialogOpen);
        dialogs.Close(false);
        await cancelled;
        Assert.Single(folio.Editor.Document.Comments.All);

        var confirmed = folio.Run("folio.comment.deleteAll");
        Dispatcher.UIThread.RunJobs();
        dialogs.Close(true);
        await confirmed;
        Assert.Empty(folio.Editor.Document.Comments.All);
    }, CancellationToken.None);

    [Fact]
    public Task Promote_takes_the_reply_chosen_in_the_review_panel() => Session.Dispatch(async () =>
    {
        await using var folio = await OpenCommented();
        var editor = folio.Editor;
        var root = editor.Document.Comments.All.Single();
        var replies = folio.Service<PulseOffice.Documents.Commenting.ICommentEditing>();
        editor.Change(() => replies.Reply(editor.Document, editor.History, root.Id, "Bruno", DateTimeOffset.Now, "Prima"));
        editor.Change(() => replies.Reply(editor.Document, editor.History, root.Id, "Dario", DateTimeOffset.Now, "Seconda"));
        var second = editor.Document.Comments.All.Single(comment => comment.Author == "Dario");
        var paragraph = editor.Document.Body.Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>().First();
        editor.PlaceCaret(new DocumentPosition(paragraph.Id, paragraph.Length), false);

        folio.Service<PulseOffice.Documents.UI.Editing.FolioReviewSource>().Go(second.Id);
        var promote = await folio.Run("folio.comment.promote");

        Assert.Equal(CommandOutcomeKind.Ran, promote.Kind);
        Assert.Null(editor.Document.Comments.Find(second.Id)!.ParentId);
    }, CancellationToken.None);
}
