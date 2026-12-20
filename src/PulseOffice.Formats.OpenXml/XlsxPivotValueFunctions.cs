using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Pivot;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;

namespace PulseOffice.Formats.OpenXml;

public sealed class XlsxPivotValueFunctions
{
    public IReadOnlyDictionary<PivotAggregation, DataConsolidateFunctionValues> Aggregations { get; } =
        new Dictionary<PivotAggregation, DataConsolidateFunctionValues>
        {
            [PivotAggregation.Sum] = DataConsolidateFunctionValues.Sum,
            [PivotAggregation.Count] = DataConsolidateFunctionValues.Count,
            [PivotAggregation.CountNumbers] = DataConsolidateFunctionValues.CountNumbers,
            [PivotAggregation.Average] = DataConsolidateFunctionValues.Average,
            [PivotAggregation.Max] = DataConsolidateFunctionValues.Maximum,
            [PivotAggregation.Min] = DataConsolidateFunctionValues.Minimum,
            [PivotAggregation.Product] = DataConsolidateFunctionValues.Product,
            [PivotAggregation.StandardDeviation] = DataConsolidateFunctionValues.StandardDeviation,
            [PivotAggregation.StandardDeviationPopulation] = DataConsolidateFunctionValues.StandardDeviationP,
            [PivotAggregation.Variance] = DataConsolidateFunctionValues.Variance,
            [PivotAggregation.VariancePopulation] = DataConsolidateFunctionValues.VarianceP,
        };

    public IReadOnlyDictionary<ValueDisplayMode, ShowDataAsValues> DisplayModes { get; } =
        new Dictionary<ValueDisplayMode, ShowDataAsValues>
        {
            [ValueDisplayMode.PercentOfTotal] = ShowDataAsValues.PercentOfTotal,
            [ValueDisplayMode.PercentOfRow] = ShowDataAsValues.PercentOfRaw,
            [ValueDisplayMode.PercentOfColumn] = ShowDataAsValues.PercentOfColumn,
            [ValueDisplayMode.RunningTotal] = ShowDataAsValues.RunTotal,
            [ValueDisplayMode.DifferenceFrom] = ShowDataAsValues.Difference,
            [ValueDisplayMode.PercentDifferenceFrom] = ShowDataAsValues.PercentageDifference,
            [ValueDisplayMode.Index] = ShowDataAsValues.Index,
        };

    public IReadOnlyDictionary<ValueDisplayMode, DocumentFormat.OpenXml.Office2010.Excel.PivotShowAsValues> ExtendedModes { get; } =
        new Dictionary<ValueDisplayMode, DocumentFormat.OpenXml.Office2010.Excel.PivotShowAsValues>
        {
            [ValueDisplayMode.PercentOfParent] = DocumentFormat.OpenXml.Office2010.Excel.PivotShowAsValues.PercentOfParentRow,
            [ValueDisplayMode.PercentOfParentColumn] = DocumentFormat.OpenXml.Office2010.Excel.PivotShowAsValues.PercentOfParentColumn,
            [ValueDisplayMode.PercentRunningTotal] = DocumentFormat.OpenXml.Office2010.Excel.PivotShowAsValues.PercentOfRunningTotal,
            [ValueDisplayMode.RankAscending] = DocumentFormat.OpenXml.Office2010.Excel.PivotShowAsValues.RankAscending,
            [ValueDisplayMode.RankDescending] = DocumentFormat.OpenXml.Office2010.Excel.PivotShowAsValues.RankDescending,
        };

    public string DefaultCaption(PivotField field) => DefaultCaption(field.Aggregation, field.SourceName);

    public string DefaultCaption(PivotAggregation aggregation, string name) => (aggregation switch
    {
        PivotAggregation.Count or PivotAggregation.CountNumbers => "Count of ",
        PivotAggregation.Average => "Average of ",
        PivotAggregation.Max => "Max of ",
        PivotAggregation.Min => "Min of ",
        PivotAggregation.Product => "Product of ",
        PivotAggregation.StandardDeviation => "StdDev of ",
        PivotAggregation.StandardDeviationPopulation => "StdDevp of ",
        PivotAggregation.Variance => "Var of ",
        PivotAggregation.VariancePopulation => "Varp of ",
        _ => "Sum of ",
    }) + name;

    public ValueDisplayMode? ExtendedModeOf(DataField data)
    {
        var showAs = data.DataFieldExtensionList?.Elements<DataFieldExtension>()
            .SelectMany(extension => extension.Elements<DocumentFormat.OpenXml.Office2010.Excel.DataField>())
            .Select(extended => extended.PivotShowAs?.Value)
            .FirstOrDefault(value => value is not null);
        if (showAs is not { } shown) return null;
        foreach (var (mode, value) in ExtendedModes)
            if (value == shown) return mode;
        return shown == DocumentFormat.OpenXml.Office2010.Excel.PivotShowAsValues.PercentOfParent
            ? ValueDisplayMode.PercentOfParent : null;
    }
}
