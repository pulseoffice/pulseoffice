using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.GridParts;
using PulseOffice.Sheets.UI.GridParts.Painting;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round342FilteredRowHeadersTests
{
    [Fact]
    public void Row_headers_are_marked_only_while_a_filter_condition_is_active()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        var engine = new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        var viewport = new GridViewport(engine, 0, () => new Size(800, 600), new PulseOffice.Sheets.UI.Outline.OutlineGutter());
        var painter = new GridHeaderPainter(viewport, new SheetSelection(), new OutlineGutterPainter(viewport), new PulseOffice.UI.Theming.WcagColorContrast());
        var range = new CellRange(new CellAddress(0, 0), new CellAddress(7, 3));
        sheet.AutoFilter.Activate(range);

        Assert.Null(painter.FilteredSpan());

        sheet.AutoFilter.Set(new ColumnFilter(1) { Criteria = "<>Nord" });
        Assert.Equal(range, painter.FilteredSpan());
    }
}
