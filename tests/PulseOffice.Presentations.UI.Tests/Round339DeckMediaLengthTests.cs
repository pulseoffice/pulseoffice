using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round339DeckMediaLengthTests
{
    private sealed class RecordingSessions : IShowMediaSessions
    {
        public string? Asked { get; private set; }

        public Task<PulseOffice.Platform.Media.MediaSession?> OpenAsync(MediaElement media, string? documentPath, ShowMediaCopies? copies = null)
        {
            Asked = documentPath;
            return Task.FromResult<PulseOffice.Platform.Media.MediaSession?>(null);
        }

        public Task<PulseOffice.Platform.Media.MediaSession?> OpenSoundAsync(EmbeddedSound sound, bool loop, ShowMediaCopies? copies = null) =>
            Task.FromResult<PulseOffice.Platform.Media.MediaSession?>(null);

        public ShowMediaCopies NewCopies() => throw new NotSupportedException();
    }

    [Fact]
    public async Task A_medium_is_measured_against_the_path_of_its_own_deck_not_the_active_document()
    {
        var deck = new Presentation();
        var workspace = new DocumentWorkspace();
        var own = new OpenDocument(ModuleKind.Presentations, "Own", new Avalonia.Controls.Panel(), new UndoStack()) { Model = deck };
        own.MarkSaved("/decks/own.odp", "own.odp");
        var other = new OpenDocument(ModuleKind.Presentations, "Other", new Avalonia.Controls.Panel(), new UndoStack()) { Model = new Presentation() };
        other.MarkSaved("/elsewhere/other.odp", "other.odp");
        workspace.Open(own);
        workspace.Open(other);
        var sessions = new RecordingSessions();

        await new MediaLengths(sessions, workspace).MeasureAsync(new MediaElement { Id = "m", Kind = MediaKind.Video, Data = [], MimeType = "video/mp4", LinkedPath = "clip.mp4", Bounds = default }, deck);

        Assert.Equal("/decks/own.odp", sessions.Asked);
    }
}
