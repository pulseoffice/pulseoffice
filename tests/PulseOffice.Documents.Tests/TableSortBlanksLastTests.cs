using System.Globalization;
using PulseOffice.Document.Tables;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class TableSortBlanksLastTests
{
    [Theory]
    [InlineData(false, TableSortKind.Alphanumeric, new[] { 1, 2, 0 })]
    [InlineData(true, TableSortKind.Alphanumeric, new[] { 2, 1, 0 })]
    [InlineData(true, TableSortKind.Numeric, new[] { 2, 1, 0 })]
    public void Blank_rows_stay_last_in_both_directions(bool descending, TableSortKind kind, int[] expected)
    {
        IReadOnlyList<IReadOnlyList<string>> rows = [[""], ["1"], ["2"]];
        Assert.Equal(expected, new TableSorter().Order(rows, [new TableSortKey(0, descending, kind)], CultureInfo.InvariantCulture));
    }
}
