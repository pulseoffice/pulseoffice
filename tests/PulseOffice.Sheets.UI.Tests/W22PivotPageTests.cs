using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class W22PivotPageTests
{
    private sealed class Target : IPivotPageTarget
    {
        public IReadOnlyCollection<string>? Excluded { get; private set; }

        public string? FilterPage(string pivotId, PivotField field, IReadOnlyCollection<string> excluded)
        {
            Excluded = excluded;
            return null;
        }
    }

    private sealed class WideContent : IColumnAutoWidth
    {
        public Twip? Measure(Workbook workbook, Worksheet sheet, int column, CellRange area, double extraPoints) =>
            column == 0 ? new Twip(5000) : new Twip(10);
    }

    private static (Workbook Workbook, PivotDefinition Pivot) Book()
    {
        var workbook = Workbook.CreateDefault();
        var data = workbook.Sheets[0];
        string[] months = ["Month", "Jan", "Feb", "Jan"];
        for (var row = 0; row < months.Length; row++)
        {
            data.SetValue(new CellAddress(row, 0), CellValue.Text(months[row]));
            data.SetValue(new CellAddress(row, 1), row == 0 ? CellValue.Text("Total") : CellValue.Number(row));
        }
        workbook.AddSheet("Pivot");
        return (workbook, new PivotDefinition
        {
            Id = "p",
            Name = "p",
            SourceSheet = data.Name,
            SourceRange = new CellRange(CellAddress.First, new CellAddress(3, 1)),
            DestinationSheet = "Pivot",
            Destination = CellAddress.First,
            Fields =
            [
                new PivotField { SourceName = "Month", SourceColumnIndex = 0, Area = PivotArea.Filter },
                new PivotField { SourceName = "Total", SourceColumnIndex = 1, Area = PivotArea.Value },
            ],
        });
    }

    [Fact]
    public void The_page_field_cell_offers_its_items_and_filters_by_the_chosen_one()
    {
        var (workbook, pivot) = Book();
        workbook.Pivots.Add(pivot);
        var target = new Target();
        var choices = new PivotPageChoices(new PivotEngine(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new Engine.Parsing.FormulaParser())), new PivotSources(), new TextCatalog(UiLanguage.English), target, new PulseOffice.UI.Controls.Services.StatusBarService(
            TimeProvider.System, new PulseOffice.UI.Controls.Notifications.NotificationCenter(TimeProvider.System), new PulseOffice.UI.Controls.Notifications.NotificationHistory(TimeProvider.System)));

        Assert.Empty(choices.Cells(workbook, workbook.Sheets[0]));
        var cell = Assert.Single(choices.Cells(workbook, workbook.Sheets[1]));
        Assert.Equal(new CellAddress(0, 1), cell.Address);
        var labels = choices.Labels(workbook, cell);
        Assert.Equal(["Feb", "Jan"], labels.Skip(1).Order());

        choices.Choose(workbook, cell, "Jan");
        Assert.Equal(["Feb"], target.Excluded!);
        choices.Choose(workbook, cell, labels[0]);
        Assert.Empty(target.Excluded!);
    }

    [Fact]
    public void Writing_a_pivot_widens_only_the_columns_that_would_clip()
    {
        var (workbook, pivot) = Book();
        var coordinator = new ColumnFittingPivotCoordinator(new PivotCoordinator(new PivotEngine(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new Engine.Parsing.FormulaParser())), new PivotRenderer()), new WideContent());
        var layout = workbook.Sheets[1].Layout;
        var usual = layout.ColumnWidth(1);

        Assert.True(coordinator.Apply(workbook, pivot, new PivotLabels("Grand total", "{0}")).Succeeded);

        Assert.Equal(5000, layout.ColumnWidth(0).Value);
        Assert.Equal(usual, layout.ColumnWidth(1));
    }
}
