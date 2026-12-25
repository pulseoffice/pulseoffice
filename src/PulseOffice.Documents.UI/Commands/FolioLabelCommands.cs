using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.UI.Shell;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioLabelCommands(
    IActiveFolioContext context,
    IFolioForms forms,
    ILabelSheets sheets,
    ILabels labels,
    IMergeRecords records,
    IFolioDocumentFactory documents,
    IDocumentWorkspace workspace,
    IStatusBarService status,
    ITextCatalog texts) : FolioCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Viewing("folio.mailMerge.labels") with { MenuPath = "tools/mailMerge", Surface = CommandSurface.Advanced, Execute = (_, ct) => LabelsAsync(ct) },
    ];

    private async Task LabelsAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        var template = editor.Document;
        var data = records.Data(template);
        var known = sheets.Sheets;
        var first = known[0];
        List<FormField> fields =
        [
            new TextField("text", texts["folio.labels.text"]) { Multiline = true },
            new ChoiceField("sheet", texts["folio.labels.sheet"], [.. known.Select(Describe), texts["folio.labels.custom"]]),
            new ChoiceField("layout", texts["folio.labels.layout"], [texts["folio.labels.fullPage"], texts["folio.labels.single"]]),
            new NumberField("row", texts["folio.labels.row"], 1, 1, 100) { Integer = true },
            new NumberField("column", texts["folio.labels.column"], 1, 1, 20) { Integer = true },
            Millimetres("width", "folio.labels.width", first.Width),
            Millimetres("height", "folio.labels.height", first.Height),
            new NumberField("columns", texts["folio.labels.columns"], first.Columns, 1, 20) { Integer = true, Section = texts["folio.labels.custom"] },
            new NumberField("rows", texts["folio.labels.rows"], first.Rows, 1, 100) { Integer = true, Section = texts["folio.labels.custom"] },
            Millimetres("top", "folio.labels.top", first.Top),
            Millimetres("left", "folio.labels.left", first.Left),
            Millimetres("horizontalPitch", "folio.labels.horizontalPitch", first.HorizontalPitch),
            Millimetres("verticalPitch", "folio.labels.verticalPitch", first.VerticalPitch),
            Millimetres("pageWidth", "folio.labels.pageWidth", first.PageWidth),
            Millimetres("pageHeight", "folio.labels.pageHeight", first.PageHeight),
        ];
        if (data is { Columns.Count: > 0 }) fields.Insert(1, new CheckField("merge", texts["folio.labels.merge"], true));
        if (await forms.AskAsync("command.folio.mailMerge.labels.title", "folio.labels.explanation", fields, ct, 520).ConfigureAwait(true) is not { } values) return;
        var choice = values.Choice("sheet", known.Count + 1);
        var sheet = choice < known.Count ? known[choice] : Custom(values);
        if (!sheet.Fits)
        {
            status.Report(texts["folio.labels.doesNotFit"], NotificationSeverity.Warning);
            return;
        }
        var merge = data is { Columns.Count: > 0 } && values.Flag("merge");
        var single = values.Choice("layout", 2) == 1;
        var request = new LabelRequest(values.Text("text"), sheet, single ? LabelLayout.Single : LabelLayout.FullPage)
        {
            Row = Math.Clamp((int)values.Number("row", 1) - 1, 0, sheet.Rows - 1),
            Column = Math.Clamp((int)values.Number("column", 1) - 1, 0, sheet.Columns - 1),
            Merge = merge,
            MergeColumns = merge ? data!.Columns : [],
        };
        var document = labels.Build(request);
        document.Styles.DefaultCharacter = document.Styles.DefaultCharacter with { Language = template.Styles.DefaultCharacter.Language ?? template.Language };
        if (merge)
        {
            document.MergeSource = template.MergeSource is { } source ? source with { Kind = MergeDocumentKind.Labels } : null;
            records.Load(document, data!);
        }
        workspace.Open(documents.CreateFrom(document, texts.FormatPlain("folio.labels.title", sheet.Name)));
    }

    private NumberField Millimetres(string key, string label, double initial) =>
        new(key, texts[label], initial, 0, 1000, 0.1) { Unit = "mm", Section = texts["folio.labels.custom"] };

    private string Describe(LabelSheet sheet) =>
        texts.Format("folio.labels.sheetDescription", sheet.Name, sheet.Columns * sheet.Rows, Math.Round(sheet.Width, 1), Math.Round(sheet.Height, 1));

    private LabelSheet Custom(IReadOnlyDictionary<string, object> values)
    {
        var width = values.Number("width", 0);
        var height = values.Number("height", 0);
        return new LabelSheet(texts["folio.labels.custom"], values.Number("pageWidth", 210), values.Number("pageHeight", 297),
            values.Number("top", 0), values.Number("left", 0), width, height,
            Math.Max(width, values.Number("horizontalPitch", width)), Math.Max(height, values.Number("verticalPitch", height)),
            (int)values.Number("columns", 1), (int)values.Number("rows", 1));
    }
}
