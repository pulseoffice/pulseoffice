using System.Globalization;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization;
using PulseOffice.Sheets.Pivot;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerPivotLabels(ITextCatalog texts)
{
    public PivotLabels Create() => new(texts["pivot.grandTotal"], texts["pivot.subtotal"], texts["pivot.blank"])
    {
        Quarter = texts["pivot.quarter"],
        QuarterPart = texts["pivot.quarterPart"],
        All = texts["pivot.page.all"],
        MultipleItems = texts["pivot.page.multiple"],
        RowLabels = texts["pivot.rowLabels"],
        ColumnLabels = texts["pivot.columnLabels"],
        Values = texts["pivot.valuesCaption"],
        NewSheetsRightToLeft = texts.IsRightToLeft,
        Culture = CultureOf(texts.Language),
        AggregationNames = Enum.GetValues<PivotAggregation>()
            .Select(aggregation => (aggregation, key: "pivot.aggregation." + char.ToLowerInvariant(aggregation.ToString()[0]) + aggregation.ToString()[1..]))
            .Where(pair => texts.Contains(pair.key))
            .ToDictionary(pair => pair.aggregation, pair => texts[pair.key]),
        ValueCaptionFormat = texts["pivot.valueChip"],
    };

    private CultureInfo CultureOf(UiLanguage language)
    {
        try
        {
            return new PlainCultures().Of(CultureInfo.GetCultureInfo(language.Tag));
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}
