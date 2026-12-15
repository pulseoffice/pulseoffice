using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Layout.Tree;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class ObservedPaginationTests
{
    private sealed class RecordingProgress : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public void Report(double value) => Values.Add(value);
    }

    private static LayoutFixture Filled(int paragraphs)
    {
        var fixture = new LayoutFixture(width: 60, height: 40);
        for (var i = 0; i < paragraphs; i++) fixture.Add("word " + i + " more text here");
        return fixture;
    }

    private static IReadOnlyList<string> Signature(DocumentLayout layout) =>
        [.. layout.Pages.Select(page => page.Index + ":" + string.Join('|', page.Lines.Select(line => line.ParagraphId)))];

    [Fact]
    public void Observed_layout_gives_the_same_pages_as_a_plain_pass_and_reports_rising_progress()
    {
        var fixture = Filled(40);
        var plain = fixture.Layout();
        var progress = new RecordingProgress();

        var observed = fixture.Services.GetRequiredService<IDocumentLayoutEngine>().Layout(fixture.Document, new PaginationObserver(progress, CancellationToken.None));

        Assert.Equal(Signature(plain), Signature(observed));
        Assert.True(plain.Pages.Count > 3);
        Assert.NotEmpty(progress.Values);
        Assert.Equal(progress.Values.Order(), progress.Values);
    }

    [Fact]
    public void Cancelled_observer_stops_the_pass()
    {
        var fixture = Filled(10);
        using var source = new CancellationTokenSource();
        source.Cancel();

        Assert.Throws<OperationCanceledException>(() => fixture.Engine.Layout(fixture.Document, new PaginationObserver(null, source.Token)));
    }

    [Fact]
    public async Task Separate_engines_lay_out_on_two_threads_as_they_do_in_turn()
    {
        var first = Filled(30);
        var second = Filled(45);
        var expected = (Signature(first.Layout()), Signature(second.Layout()));
        var own = first.Services.GetRequiredService<IDocumentLayoutEngine>();
        var other = first.Services.GetRequiredService<IDocumentLayoutEngine>();

        var left = Task.Run(() => Signature(own.Layout(first.Document)), TestContext.Current.CancellationToken);
        var right = Task.Run(() => Signature(other.Layout(second.Document)), TestContext.Current.CancellationToken);

        Assert.Equal(expected.Item1, await left);
        Assert.Equal(expected.Item2, await right);
    }
}
