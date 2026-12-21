using System.Globalization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Sheets.Pivot.Slicers;

public sealed class SlicerSettling
{
    private readonly PivotLabels _labels = new(string.Empty, "{0}") { Culture = CultureInfo.InvariantCulture };

    public ISlicerItems ItemsOf(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var calendar = workbook.Calculation;
        DateTime DateOf(double serial) => calendar.TryDateOf(serial, out var moment) ? moment : calendar.DateEpoch.ToDateTime(TimeOnly.MinValue);
        var grouping = new PivotGrouping(DateOf);
        return new SlicerItems(new SnapshotPivotSources(new PivotSources()), new PivotKeyColumns(grouping), grouping, new SlicerFields(), new SlicerTables(),
            new SheetFilterService(), new NumberFormatter(CultureInfo.InvariantCulture, DateOf));
    }

    public PivotLabels Labels => _labels;

    public int Settle(Workbook workbook) => new SlicerFollower(ItemsOf(workbook)).Follow(workbook, _labels);
}
