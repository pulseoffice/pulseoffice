using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Spelling;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round361StaleReviewNoticeTests
{
    private readonly UiThreadSession _session;

    public Round361StaleReviewNoticeTests(HeadlessDesktopSession headless) => _session = headless.Session;

    private sealed class Session : ITextReviewSession
    {
        public TextReviewRequest? Pending { get; set; } = new Request();

        public bool IsDisplayed { get; set; }

        public bool Invalidated { get; private set; }

        public void Invalidate()
        {
            Invalidated = true;
            Pending = null;
        }

        public event EventHandler? Changed { add { } remove { } }

        public void Answer(object? answer) { }

        public void Dismiss() => Invalidated = false;
    }

    private sealed record Request() : TextReviewRequest("prova");

    [Fact]
    public Task The_cancelled_notice_clears_at_the_next_edit() => _session.Dispatch(() =>
    {
        var workspace = new DocumentWorkspace();
        var document = new OpenDocument(ModuleKind.Documents, "d", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());
        workspace.Open(document);
        var session = new Session();
        new TextReviewEditWatch(workspace, session).Start();

        document.History.Push(new PulseOffice.Document.Commands.DelegateAction("a", () => { }, () => { }));
        Assert.True(session.Invalidated);

        document.History.Push(new PulseOffice.Document.Commands.DelegateAction("b", () => { }, () => { }));
        Assert.False(session.Invalidated);
    }, CancellationToken.None);
}
