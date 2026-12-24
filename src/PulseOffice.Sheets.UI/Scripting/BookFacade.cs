using System.Text.Json.Nodes;
using PulseOffice.Document.Commands;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor.Facades;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class BookFacade(
    ISheetScriptDispatcher dispatcher,
    IActiveSheetContext context,
    IScriptReferences references,
    IScriptProtection protection,
    IScriptColors colors,
    IScriptModelDescription description,
    PulseOffice.Sheets.Engine.Operations.IDefinedNameRules nameRules) : ScriptFacade(dispatcher)
{
    public string Describe() => Read(() =>
    {
        if (context.Workbook is not { } workbook) return "null";
        var node = new JsonObject
        {
            ["Sheets"] = new JsonArray([.. workbook.Sheets.Select((sheet, index) => (JsonNode)new JsonObject
            {
                ["Name"] = sheet.Name,
                ["Position"] = index + 1,
                ["IsHidden"] = sheet.IsHidden,
                ["TabColorHex"] = sheet.TabColorHex,
                ["Protected"] = sheet.Protection.IsEnabled,
                ["ObjectCount"] = sheet.Objects.Count,
                ["CommentCount"] = sheet.Comments.Count,
            })]),
            ["ActiveSheet"] = workbook.Sheets[context.SheetIndex].Name,
            ["Protection"] = description.Describe(workbook.Protection),
            ["Calculation"] = description.Describe(workbook.Calculation),
            ["DateEpoch"] = workbook.Calculation.DateEpoch.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            ["DefaultLanguage"] = workbook.DefaultLanguage,
            ["Properties"] = description.Describe(workbook.Properties),
            ["Names"] = description.Describe(workbook.DefinedNames),
            ["Tables"] = description.Describe(workbook.DatabaseRanges.All),
            ["Pivots"] = new JsonArray([.. workbook.Pivots.Select(pivot => (JsonNode)new JsonObject { ["Name"] = pivot.Name, ["SourceSheet"] = pivot.SourceSheet, ["SourceRange"] = pivot.SourceRange.ToString(),
                ["CalculatedFields"] = new JsonArray([.. pivot.Fields.Where(field => field.IsCalculated).Select(field => (JsonNode)(field.SourceName + " " + field.Formula))]) })]),
            ["ExternalData"] = description.Describe(workbook.ExternalData),
            ["Consolidation"] = description.Describe(workbook.Consolidation),
            ["Macros"] = new JsonArray([.. workbook.SignableMacros.Select(macro => (JsonNode)new JsonObject { ["Name"] = macro.Name, ["Language"] = macro.Language, ["Characters"] = macro.Source.Length })]),
            ["MacrosSigned"] = workbook.MacroSignature is not null,
            ["TrackedChanges"] = description.Describe(workbook.Changes),
            ["Versions"] = description.Describe(workbook.Versions),
            ["PageStyles"] = description.Describe(workbook.PageStyles.All),
            ["NamedStyles"] = description.Describe(workbook.NamedStyles),
            ["CustomNumberFormats"] = description.Describe(workbook.NumberFormats.CustomFormats.Keys),
        };
        return node.ToJsonString();
    });

    public string Names() => Read(() => context.Workbook is { } workbook ? description.Json(workbook.DefinedNames) : "[]");

    public string Tables() => Read(() => context.Workbook is { } workbook ? description.Json(workbook.DatabaseRanges.All) : "[]");

    public string Connections() => Read(() =>
    {
        if (context.Workbook is not { } workbook) return "null";
        return new JsonObject
        {
            ["ExternalData"] = description.Describe(workbook.ExternalData),
            ["QueryBindings"] = new JsonArray([.. workbook.Sheets.Select(sheet => (JsonNode)new JsonObject
            {
                ["Sheet"] = sheet.Name,
                ["Bindings"] = description.Describe(sheet.QueryBindings.All),
            })]),
        }.ToJsonString();
    });

    public bool RemoveName(string name) => Write(() =>
    {
        if (context.Workbook is not { } workbook) return false;
        if (workbook.FindName(name ?? string.Empty) is not { } existing) return false;
        Recorded("RemoveName", () => workbook.RemoveName(existing.Name, existing.Scope), () => workbook.DefineName(existing));
        context.Engine?.RecalculateAll();
        return true;
    });

    public bool SetSheetHidden(string name, bool hidden) => Write(() =>
    {
        if (context.Workbook is not { } workbook) return false;
        protection.Structure();
        var sheet = Sheet(workbook, name);
        if (sheet.IsHidden == hidden) return false;
        if (hidden && workbook.Sheets.Count(other => !other.IsHidden) <= 1)
            throw new InvalidOperationException("The last visible sheet cannot be hidden.");
        Recorded("SetSheetHidden", () => sheet.IsHidden = hidden, () => sheet.IsHidden = !hidden);
        context.RequestRefresh();
        return true;
    });

    public bool SetTabColor(string name, string hex) => Write(() =>
    {
        if (context.Workbook is not { } workbook) return false;
        protection.Structure();
        var sheet = Sheet(workbook, name);
        var before = sheet.TabColorHex;
        var after = colors.OptionalHex(hex);
        if (before == after) return false;
        Recorded("SetTabColor", () => sheet.TabColorHex = after, () => sheet.TabColorHex = before);
        context.RequestRefresh();
        return true;
    });

    public bool DefineTable(string name, string reference, bool hasHeader = true) => Write(() =>
    {
        if (context.Workbook is not { } workbook) return false;
        if (!nameRules.IsValid(name?.Trim() ?? string.Empty))
            throw new ArgumentException($"'{name}' is not a valid table name.", nameof(name));
        var range = references.Range(reference);
        var previous = workbook.DatabaseRanges.All.FirstOrDefault(table => string.Equals(table.Name, name!.Trim(), StringComparison.OrdinalIgnoreCase));
        var defined = (previous ?? new DatabaseRange { Name = name!.Trim(), SheetIndex = context.SheetIndex, Range = range }) with
        {
            SheetIndex = context.SheetIndex,
            Range = range,
            HasHeader = hasHeader,
        };
        if (defined == previous) return false;
        Recorded("DefineTable", () => workbook.DatabaseRanges.Define(defined), () =>
        {
            workbook.DatabaseRanges.Remove(defined.Name);
            if (previous is not null) workbook.DatabaseRanges.Define(previous);
        });
        context.RequestRefresh();
        return true;
    });

    public bool RemoveTable(string name) => Write(() =>
    {
        if (context.Workbook is not { } workbook) return false;
        var existing = workbook.DatabaseRanges.All.FirstOrDefault(table => string.Equals(table.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is null) return false;
        Recorded("RemoveTable", () => workbook.DatabaseRanges.Remove(existing.Name), () => workbook.DatabaseRanges.Define(existing));
        context.RequestRefresh();
        return true;
    });

    private Worksheet Sheet(Workbook workbook, string name) => workbook.FindSheet(name ?? string.Empty)
        ?? throw new ArgumentException($"There is no sheet '{name}': the sheets are {string.Join(", ", workbook.Sheets.Select(sheet => sheet.Name))}.", nameof(name));

    private void Recorded(string label, Action redo, Action undo)
    {
        redo();
        context.History?.Push(new DelegateAction(label, redo: redo, undo: undo));
    }
}
