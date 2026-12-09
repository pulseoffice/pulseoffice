using PulseOffice.Localization;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.UI.GridParts;

public interface ICellErrorTips
{
    string? Text(CellValue value);
}

public sealed class NoCellErrorTips : ICellErrorTips
{
    public string? Text(CellValue value) => null;
}

public sealed class CellErrorTips(ITextCatalog texts) : ICellErrorTips
{
    public string? Text(CellValue value) =>
        value.IsError && value.Error != CellError.None
            ? texts["ledger.errorTip." + value.Error.ToString().ToLowerInvariant()]
            : null;
}
