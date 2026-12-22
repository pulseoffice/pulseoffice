using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round339RangeLinkReaderTests : SheetRangeLinkBench
{
    [Fact]
    public async Task A_link_naming_the_open_workbook_in_another_case_reads_the_live_workbook_where_paths_ignore_case()
    {
        _host = new FixedHostSystem(HostSystemKind.Windows);
        var path = Save(1);
        var live = Workbook.CreateDefault();
        live.Sheets[0].SetValue(new CellAddress(0, 0), CellValue.Number(7));
        var workspace = new DocumentWorkspace();
        var open = new OpenDocument(ModuleKind.Sheets, "Live", new Avalonia.Controls.Panel(), new UndoStack()) { Model = live };
        open.MarkSaved(path, Path.GetFileName(path));
        workspace.Open(open);
        var link = new SheetRangeLink(path.ToUpperInvariant(), live.Sheets[0].Name, "A1");

        var read = await Reader(workspace).ReadAsync([new("t", link, RangeLinkForm.Table)], CancellationToken.None);

        Assert.Equal("7", Assert.Single(read).Grid!.At(0, 0).Text);
    }

    [Fact]
    public async Task An_unreadable_source_does_not_stop_the_links_of_the_other_sources()
    {
        var good = Save(5);
        var bad = Path.Combine(_folder, "bad.ods");
        await File.WriteAllTextAsync(bad, "not a spreadsheet", TestContext.Current.CancellationToken);
        var sheet = Workbook.CreateDefault().Sheets[0].Name;

        var read = await Reader().ReadAsync(
            [new("bad", new SheetRangeLink(bad, sheet, "A1"), RangeLinkForm.Table), new("good", new SheetRangeLink(good, sheet, "A1"), RangeLinkForm.Table)],
            CancellationToken.None);

        Assert.Equal("good", Assert.Single(read).Range.Id);
    }
}
