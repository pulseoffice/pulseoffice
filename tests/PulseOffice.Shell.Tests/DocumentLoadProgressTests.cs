using PulseOffice.Foundation.Loading;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class DocumentLoadProgressTests
{
    private sealed class Recorded : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public void Report(double value) => Values.Add(value);
    }

    [Fact]
    public void The_counting_stream_reports_rising_fractions_up_to_one()
    {
        var recorded = new Recorded();
        using var counted = new ProgressReportingStream(new MemoryStream(new byte[1000]), 1000, recorded, CancellationToken.None);

        var chunk = new byte[7];
        while (counted.Read(chunk, 0, chunk.Length) > 0)
        {
        }

        Assert.Equal(1, recorded.Values[^1]);
        Assert.True(recorded.Values.Zip(recorded.Values.Skip(1)).All(pair => pair.First < pair.Second));
        Assert.InRange(recorded.Values.Count, 10, 101);
    }

    [Fact]
    public void The_counting_stream_stops_a_reader_once_cancelled()
    {
        using var cancel = new CancellationTokenSource();
        using var counted = new ProgressReportingStream(new MemoryStream(new byte[10]), 10, new Recorded(), cancel.Token);
        counted.ReadByte();
        cancel.Cancel();

        Assert.Throws<OperationCanceledException>(() => counted.ReadByte());
    }

    [Fact]
    public void The_status_bar_session_shows_a_rising_bar_a_cancel_button_and_goes_away()
    {
        var texts = new FakeTextCatalog();
        using var notifications = new NotificationCenter(TimeProvider.System);
        var status = new StatusBarService(TimeProvider.System, notifications, new NotificationHistory(TimeProvider.System));
        var indicator = new WorkspaceDocumentLoadIndicator(status, new DocumentWorkspace(), new RecordingLoadingSurfaces(), texts, new DocumentLoadStageWeights());

        var session = indicator.Begin("grande.ods", CancellationToken.None);
        var activity = Assert.Single(status.Activities);
        session.Stage(DocumentLoadStage.Parsing).Report(0.5);
        var halfway = activity.Progress;
        session.Stage(DocumentLoadStage.Reading).Report(1);

        Assert.Equal(0.45, halfway, 3);
        Assert.Equal(halfway, activity.Progress);
        Assert.True(activity.CanCancel);
        Assert.False(string.IsNullOrEmpty(activity.CancelText));
        activity.Cancel();
        Assert.True(session.Token.IsCancellationRequested);
        session.Dispose();
        Assert.Empty(status.Activities);
    }
}
