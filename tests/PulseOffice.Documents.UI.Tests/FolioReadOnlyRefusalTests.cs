using PulseOffice.Documents.Protection;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioReadOnlyRefusalTests
{
    private sealed class Status : IStatusBarService
    {
        public List<string> Messages { get; } = [];
        public IReadOnlyList<StatusSegment> Segments => [];
        public IReadOnlyList<BackgroundActivity> Activities => [];
        public event EventHandler? Changed { add { } remove { } }
        public StatusSegment Register(string id, StatusSegmentKind kind) => new(id, kind);
        public void Remove(string id) { }
        public void Report(string message, TimeSpan? duration = null) => Messages.Add(message);
        public void DismissTransient() { }
        public void Report(Notification notification) => Messages.Add(notification.Message);
        public void Report(string message, NotificationSeverity severity, NotificationAction? action = null) => Messages.Add(message);
        public BackgroundActivity BeginActivity(string description, CancellationTokenSource? cancellation = null, string? cancelText = null) => new("a", description, cancellation);
        public void EndActivity(BackgroundActivity activity) { }
    }

    [Fact]
    public void Every_refused_edit_on_a_read_only_document_says_why()
    {
        var status = new Status();
        var refusals = new FolioEditRefusals(status, new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));

        refusals.Report(EditVerdict.ReadOnlyDocument);
        refusals.Report(EditVerdict.ReadOnlyDocument);

        Assert.Equal(2, status.Messages.Count);
        Assert.All(status.Messages, message => Assert.Equal("The document is read-only. Use Edit Mode to change it.", message));
    }
}
