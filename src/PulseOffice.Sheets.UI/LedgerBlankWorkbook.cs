using PulseOffice.Localization;
using PulseOffice.Shell;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerBlankWorkbook(ITextCatalog texts) : IBlankDocumentModel<Workbook>
{
    public Workbook Create() => Workbook.CreateDefault(texts["sheet.defaultName"], texts.IsRightToLeft);
}
