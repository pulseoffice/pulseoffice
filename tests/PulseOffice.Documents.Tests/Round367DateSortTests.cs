using System.Globalization;
using PulseOffice.Document.Tables;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round367DateSortTests
{
    private readonly TableSorter _sorter = new();

    [Fact]
    public void Dates_sort_by_their_value_not_by_their_text()
    {
        var culture = CultureInfo.GetCultureInfo("it-IT");
        IReadOnlyList<IReadOnlyList<string>> rows = [["10/01/2026"], ["2/01/2026"], ["1/02/2025"]];

        Assert.Equal([2, 1, 0], _sorter.Order(rows, [new TableSortKey(0, Kind: TableSortKind.Date)], culture));
        Assert.True(_sorter.IsDate("2/01/2026", culture));
        Assert.False(_sorter.IsDate("abc", culture));
    }
}
