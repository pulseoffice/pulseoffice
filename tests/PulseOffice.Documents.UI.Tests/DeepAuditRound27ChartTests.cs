using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Charts;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class DeepAuditRound27ChartTests
{
    private sealed class RecordingOpener : PulseOffice.UI.Controls.Formatting.IFormatPanelOpener
    {
        public List<string?> Opened { get; } = [];

        public void Open(string? section = null) => Opened.Add(section);
    }

    private sealed class NoPart : PulseOffice.UI.Controls.Formatting.IChartPartFocus
    {
        public void Point(ChartDefinition chart, Avalonia.Rect bounds, Avalonia.Point point)
        {
        }

        public string? Take() => null;
    }

    private static readonly CommandContext Context = new(ModuleKind.Documents, SelectionKind.Chart, DocumentState.DocumentOpen);

    [Fact]
    public Task UnGraficoDiFolioSiModificaNelPannelloFormatoSenzaPassiDiAnnullamento() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Testo");
        var objects = scene.Services.GetRequiredService<IFolioObjectEditing>();
        var chart = new ChartDefinition { Id = "c", Type = ChartType.Column, SourceSheet = string.Empty, SourceRange = string.Empty };
        Assert.True(objects.Insert(scene.Editor, new ObjectInsertion(chart, new DocumentSize(Twip.FromCentimeters(8), Twip.FromCentimeters(5)), ObjectAnchorKind.Paragraph, WrapMode.None)));
        Dispatcher.UIThread.RunJobs();
        var point = scene.History.StatePoint;
        var opener = new RecordingOpener();
        var command = new FolioChartCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), objects, opener, new NoPart())
            .GetCommands().Single(item => item.Id.Value == "folio.chart.edit");

        Assert.True(command.IsEnabled(Context));
        command.Execute(Context, CancellationToken.None).GetAwaiter().GetResult();

        Assert.Equal([PulseOffice.UI.Controls.Formatting.ChartPartFocus.TypeSection], opener.Opened);
        Assert.Same(point, scene.History.StatePoint);
    }, CancellationToken.None);
}
