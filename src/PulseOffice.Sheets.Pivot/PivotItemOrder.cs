using System.Globalization;

namespace PulseOffice.Sheets.Pivot;

public sealed class PivotItemOrder(IPivotGrouping grouping)
{
    public int Compare(string left, string right, PivotField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var result = CompareAscending(left, right, field);
        return field.SortDescending ? -result : result;
    }

    private int CompareAscending(string left, string right, PivotField field)
    {
        var leftKey = SortKeyOf(left, field);
        var rightKey = SortKeyOf(right, field);

        if (leftKey.Rank != rightKey.Rank) return leftKey.Rank.CompareTo(rightKey.Rank);

        var result = leftKey.Rank == ItemSortKey.TextRank
            ? string.Compare(left, right, StringComparison.CurrentCulture)
            : leftKey.Number.CompareTo(rightKey.Number);

        return result != 0 ? result : string.CompareOrdinal(left, right);
    }

    private ItemSortKey SortKeyOf(string item, PivotField field)
    {
        if (grouping.CatchAllOf(item, field) is var side and not 0) return new ItemSortKey(side < 0 ? ItemSortKey.BelowRank : ItemSortKey.AboveRank, 0);
        if (grouping.OrderOf(item, field) is { } start) return new ItemSortKey(ItemSortKey.GroupRank, start);
        return double.TryParse(item, NumberStyles.Any, CultureInfo.InvariantCulture, out var number)
            ? new ItemSortKey(ItemSortKey.NumberRank, number)
            : new ItemSortKey(ItemSortKey.TextRank, 0);
    }

    private readonly record struct ItemSortKey(int Rank, double Number)
    {
        public const int BelowRank = -1;
        public const int GroupRank = 0;
        public const int AboveRank = 3;
        public const int NumberRank = 1;
        public const int TextRank = 2;
    }
}
