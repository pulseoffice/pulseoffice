using System.Globalization;
using PulseOffice.Document.Tables;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round372TableSortDetectionTests
{
    private readonly ITableSorter _sorter = new TableSorter();
    private readonly CultureInfo _italian = CultureInfo.GetCultureInfo("it-IT");

    [Fact]
    public void Typed_dates_are_detected_and_sorted_as_dates()
    {
        IReadOnlyList<string> column = ["15/03/2025", "2/01/2024", "30/12/2024"];
        var kind = _sorter.Resolve(0, column, _italian);
        Assert.Equal(TableSortKind.Date, kind);

        var order = _sorter.Order([.. column.Select(text => (IReadOnlyList<string>)[text])], [new TableSortKey(0, false, kind)], _italian);
        Assert.Equal([1, 2, 0], order);
    }

    [Fact]
    public void Typed_numbers_are_detected_and_an_explicit_key_type_wins()
    {
        Assert.Equal(TableSortKind.Numeric, _sorter.Resolve(0, ["10", "9", ""], _italian));
        Assert.Equal(TableSortKind.Alphanumeric, _sorter.Resolve(1, ["10", "9"], _italian));
        Assert.Equal(TableSortKind.Alphanumeric, _sorter.Resolve(0, ["10", "nove"], _italian));
    }
}
