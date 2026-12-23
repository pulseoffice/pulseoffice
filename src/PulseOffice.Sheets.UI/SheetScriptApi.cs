using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Scripting;

namespace PulseOffice.Sheets.UI;

public sealed class SheetScriptApi : PulseOffice.Scripting.Editor.IScriptApiSection
{
    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] DocMembers =
    [
        ("Name", "string", "Name: string", []),
        ("Path", "string", "Path: string", []),
        ("IsModified", "boolean", "IsModified: boolean", []),
        ("SheetCount", "number", "SheetCount: number", []),
        ("SheetNames", "string[]", "SheetNames: string[]", []),
        ("ActiveSheet", "string", "ActiveSheet: string", []),
        ("Title", "string", "Title: string", []),
        ("Author", "string", "Author: string", []),
        ("Subject", "string", "Subject: string", []),
        ("Keywords", "string", "Keywords: string", []),
        ("AddSheet", "boolean", "AddSheet(name)", ["name:name"]),
        ("RemoveSheet", "boolean", "RemoveSheet(name)", ["name:name"]),
        ("RenameSheet", "boolean", "RenameSheet(name, newName)", ["name:name", "newName:newName"]),
        ("Activate", "boolean", "Activate(name)", ["name:name"]),
        ("Undo", "boolean", "Undo()", []),
        ("Redo", "boolean", "Redo()", []),
        ("Recalculate", "void", "Recalculate()", []),
        ("Names", "string[]", "Names: string[]", []),
        ("DefineName", "boolean", "DefineName(name, reference)", ["name:name", "reference:reference"]),
        ("MacroCount", "number", "MacroCount: number", []),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] SheetMembers =
    [
        ("Name", "string", "Name: string", []),
        ("Index", "number", "Index: number", []),
        ("Selection", "string", "Selection: string", []),
        ("UsedRange", "string", "UsedRange: string", []),
        ("ObjectCount", "number", "ObjectCount: number", []),
        ("Read", "string", "Read(reference)", ["reference:cell"]),
        ("Number", "number", "Number(reference)", ["reference:cell"]),
        ("Formula", "string", "Formula(reference)", ["reference:cell"]),
        ("IsEmpty", "boolean", "IsEmpty(reference)", ["reference:cell"]),
        ("Write", "void", "Write(reference, value)", ["reference:cell", "value:value"]),
        ("SetFormula", "void", "SetFormula(reference, formula)", ["reference:cell", "formula:formula"]),
        ("FormulaLocal", "string", "FormulaLocal(reference)", ["reference:cell"]),
        ("SetFormulaLocal", "void", "SetFormulaLocal(reference, formula)", ["reference:cell", "formula:formula"]),
        ("Range", "string[][]", "Range(reference)", ["reference:range"]),
        ("Numbers", "number[][]", "Numbers(reference)", ["reference:range"]),
        ("WriteRange", "void", "WriteRange(reference, values)", ["reference:range", "values:values"]),
        ("Clear", "void", "Clear(reference)", ["reference:range"]),
        ("Select", "void", "Select(reference)", ["reference:range"]),
        ("Recalculate", "void", "Recalculate()", []),
        ("Log", "void", "Log(message)", ["message:any"]),
        ("Bold", "void", "Bold(reference, on)", ["reference:range", "on:flag"]),
        ("Italic", "void", "Italic(reference, on)", ["reference:range", "on:flag"]),
        ("Underline", "void", "Underline(reference, on)", ["reference:range", "on:flag"]),
        ("FontSize", "void", "FontSize(reference, points)", ["reference:range", "points:points"]),
        ("FontName", "void", "FontName(reference, family)", ["reference:range", "family:family"]),
        ("Color", "void", "Color(reference, hex)", ["reference:range", "hex:hex"]),
        ("Background", "void", "Background(reference, hex)", ["reference:range", "hex:hex"]),
        ("Align", "void", "Align(reference, alignment)", ["reference:range", "alignment:alignment"]),
        ("NumberFormat", "void", "NumberFormat(reference, formatId)", ["reference:range", "formatId:formatId"]),
        ("Wrap", "void", "Wrap(reference, on)", ["reference:range", "on:flag"]),
        ("StyleName", "void", "StyleName(reference, name)", ["reference:range", "name:styleName"]),
        ("InsertRows", "void", "InsertRows(row, count)", ["row:row", "count:count"]),
        ("DeleteRows", "void", "DeleteRows(row, count)", ["row:row", "count:count"]),
        ("InsertColumns", "void", "InsertColumns(column, count)", ["column:column", "count:count"]),
        ("DeleteColumns", "void", "DeleteColumns(column, count)", ["column:column", "count:count"]),
        ("RowHeight", "void", "RowHeight(row, millimetres)", ["row:row", "millimetres:millimetres"]),
        ("ColumnWidth", "void", "ColumnWidth(column, millimetres)", ["column:column", "millimetres:millimetres"]),
        ("HideRows", "void", "HideRows(row, count)", ["row:row", "count:count"]),
        ("ShowRows", "void", "ShowRows(row, count)", ["row:row", "count:count"]),
        ("Freeze", "void", "Freeze(rows, columns)", ["rows:rows", "columns:columns"]),
        ("Merge", "boolean", "Merge(reference)", ["reference:range"]),
        ("Unmerge", "boolean", "Unmerge(reference)", ["reference:range"]),
        ("Sort", "void", "Sort(reference, column, ascending, hasHeader)",
            ["reference:range", "column:sortColumn", "ascending:ascending", "hasHeader:hasHeader"]),
        ("DistinctValues", "string[]", "DistinctValues(reference, column, hasHeader)",
            ["reference:range", "column:sortColumn", "hasHeader:hasHeader"]),
        ("Find", "string[]", "Find(text, inFormulas, matchCase)", ["text:text", "inFormulas:inFormulas", "matchCase:matchCase"]),
        ("Replace", "number", "Replace(text, replacement, matchCase)", ["text:text", "replacement:replacement", "matchCase:matchCase"]),
        ("Comment", "void", "Comment(reference, text)", ["reference:cell", "text:commentText"]),
        ("AddChart", "string", "AddChart(reference, kind, anchor)",
            ["reference:range", "kind:chartKind", "anchor:anchorCell"]),
        ("AddShape", "string", "AddShape(kind, anchor, widthMm, heightMm)",
            ["kind:shapeKind", "anchor:anchorCell", "widthMm:millimetres", "heightMm:millimetres"]),
        ("RemoveObject", "boolean", "RemoveObject(id)", ["id:objectId"]),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] PivotMembers =
    [
        ("Names", "string[]", "Names: string[]", []),
        ("Count", "number", "Count: number", []),
        ("Create", "string", "Create(name, sourceRange, destination, rowFields, columnFields, valueFields, aggregation)",
            ["name:pivotName", "sourceRange:range", "destination:anchorCell", "rowFields:fieldNames",
             "columnFields:fieldNames", "valueFields:fieldNames", "aggregation:aggregation"]),
        ("Refresh", "number", "Refresh()", []),
        ("Remove", "boolean", "Remove(name)", ["name:pivotName"]),
        ("Describe", "json", "Describe(name)", ["name:pivotName"]),
        ("SetFieldArea", "boolean", "SetFieldArea(name, field, area, position)",
            ["name:pivotName", "field:pivotField", "area:pivotArea", "position:pivotPosition"]),
        ("SetValueFunction", "boolean", "SetValueFunction(name, field, aggregation)",
            ["name:pivotName", "field:pivotValueField", "aggregation:aggregation"]),
        ("SetShowValuesAs", "boolean", "SetShowValuesAs(name, field, mode, baseField)",
            ["name:pivotName", "field:pivotValueField", "mode:pivotShowValuesAs", "baseField:pivotBaseField"]),
        ("AddCalculatedField", "boolean", "AddCalculatedField(name, field, formula)",
            ["name:pivotName", "field:pivotCalculatedName", "formula:pivotFormula"]),
        ("SetLayout", "boolean", "SetLayout(name, layout, repeatLabels)",
            ["name:pivotName", "layout:pivotLayout", "repeatLabels:pivotRepeatLabels"]),
        ("SetGrandTotals", "boolean", "SetGrandTotals(name, rows, columns)",
            ["name:pivotName", "rows:pivotGrandRows", "columns:pivotGrandColumns"]),
        ("SetSubtotals", "boolean", "SetSubtotals(name, field, on)",
            ["name:pivotName", "field:pivotAxisField", "on:flag"]),
        ("SortField", "boolean", "SortField(name, field, descending, byValueField)",
            ["name:pivotName", "field:pivotAxisField", "descending:sortDescending", "byValueField:pivotSortValueField"]),
        ("FilterField", "boolean", "FilterField(name, field, hiddenItems)",
            ["name:pivotName", "field:pivotFilterField", "hiddenItems:pivotHiddenItems"]),
        ("SetTopFilter", "boolean", "SetTopFilter(name, field, count, valueField, fromBottom)",
            ["name:pivotName", "field:pivotAxisField", "count:pivotTopCount", "valueField:pivotValueField", "fromBottom:pivotFromBottom"]),
        ("GroupItems", "boolean", "GroupItems(name, field, items)", ["name:pivotName", "field:pivotAxisField", "items:pivotItems"]),
        ("UngroupItems", "boolean", "UngroupItems(name, field, items)", ["name:pivotName", "field:pivotAxisField", "items:pivotGroups"]),
        ("GroupDates", "boolean", "GroupDates(name, field, dateLevels)", ["name:pivotName", "field:pivotAxisField", "dateLevels:pivotDateLevels"]),
        ("SetItemsExpanded", "boolean", "SetItemsExpanded(name, field, items, on)", ["name:pivotName", "field:pivotAxisField", "items:pivotItems", "on:flag"]),
        ("RefreshPivot", "boolean", "RefreshPivot(name)", ["name:pivotName"]),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] SlicerMembers =
    [
        ("Names", "string[]", "Names: string[]", []),
        ("Add", "string", "Add(source, field, anchor)", ["source:slicerSource", "field:pivotField", "anchor:anchorCell"]),
        ("AddTimeline", "string", "AddTimeline(source, field, anchor)", ["source:slicerSource", "field:pivotField", "anchor:anchorCell"]),
        ("Select", "boolean", "Select(name, items)", ["name:slicerName", "items:slicerItems"]),
        ("SelectPeriod", "boolean", "SelectPeriod(name, first, last)", ["name:slicerName", "first:isoDate", "last:isoDate"]),
        ("Clear", "boolean", "Clear(name)", ["name:slicerName"]),
        ("Connect", "boolean", "Connect(name, pivots)", ["name:slicerName", "pivots:slicerPivots"]),
        ("SetCaption", "boolean", "SetCaption(name, caption)", ["name:slicerName", "caption:slicerCaption"]),
        ("SetStyle", "boolean", "SetStyle(name, style)", ["name:slicerName", "style:slicerStyle"]),
        ("SetColumns", "boolean", "SetColumns(name, columns)", ["name:slicerName", "columns:slicerColumns"]),
        ("SetLevel", "boolean", "SetLevel(name, level)", ["name:slicerName", "level:slicerLevel"]),
        ("Describe", "json", "Describe(name)", ["name:slicerName"]),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] PrintMembers =
    [
        ("Papers", "string[]", "Papers: string[]", []),
        ("Paper", "string", "Paper: string", []),
        ("Orientation", "string", "Orientation: string", []),
        ("Margins", "void", "Margins(millimetres)", ["millimetres:millimetres"]),
        ("Header", "void", "Header(left, centre, right)", ["left:bandLeft", "centre:bandCentre", "right:bandRight"]),
        ("Footer", "void", "Footer(left, centre, right)", ["left:bandLeft", "centre:bandCentre", "right:bandRight"]),
        ("FirstHeader", "void", "FirstHeader(left, centre, right)", ["left:bandLeft", "centre:bandCentre", "right:bandRight"]),
        ("FirstFooter", "void", "FirstFooter(left, centre, right)", ["left:bandLeft", "centre:bandCentre", "right:bandRight"]),
        ("EvenHeader", "void", "EvenHeader(left, centre, right)", ["left:bandLeft", "centre:bandCentre", "right:bandRight"]),
        ("EvenFooter", "void", "EvenFooter(left, centre, right)", ["left:bandLeft", "centre:bandCentre", "right:bandRight"]),
        ("DifferentFirstPage", "boolean", "DifferentFirstPage: boolean", []),
        ("DifferentOddEven", "boolean", "DifferentOddEven: boolean", []),
        ("FirstPageNumber", "number", "FirstPageNumber: number", []),
        ("GridLines", "boolean", "GridLines: boolean", []),
        ("Headings", "boolean", "Headings: boolean", []),
        ("PrintArea", "void", "PrintArea(reference)", ["reference:range"]),
        ("RepeatRows", "void", "RepeatRows(count)", ["count:repeatRows"]),
        ("RepeatColumns", "void", "RepeatColumns(count)", ["count:repeatColumns"]),
        ("PrintTitles", "void", "PrintTitles(rows, columns)", ["rows:titleRows", "columns:titleColumns"]),
        ("PageCount", "number", "PageCount: number", []),
        ("Printers", "string[]", "Printers: string[]", []),
        ("ExportPdf", "boolean", "ExportPdf(path)", ["path:pdfPath"]),
        ("Describe", "json", "Describe()", []),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] RuleMembers =
    [
        ("Count", "number", "Count: number", []),
        ("Describe", "string[]", "Describe()", []),
        ("AddCondition", "boolean", "AddCondition(reference, comparison, value, backgroundHex, colorHex, bold)",
            ["reference:range", "comparison:comparison", "value:conditionValue",
             "backgroundHex:hex", "colorHex:hex", "bold:flag"]),
        ("AddDataBar", "boolean", "AddDataBar(reference, colorHex, negativeColorHex, gradient)",
            ["reference:range", "colorHex:hex", "negativeColorHex:hex", "gradient:barGradient"]),
        ("AddColorScale", "boolean", "AddColorScale(reference, colors)", ["reference:range", "colors:scaleColors"]),
        ("AddFormula", "boolean", "AddFormula(reference, formula, backgroundHex)",
            ["reference:range", "formula:ruleFormula", "backgroundHex:hex"]),
        ("Clear", "number", "Clear(reference)", ["reference:range"]),
        ("List", "json", "List()", []),
        ("Remove", "boolean", "Remove(index)", ["index:ruleIndex"]),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] ValidationMembers =
    [
        ("Count", "number", "Count: number", []),
        ("Describe", "string[]", "Describe()", []),
        ("AddList", "boolean", "AddList(reference, values, allowBlank, alert)",
            ["reference:range", "values:listValues", "allowBlank:allowBlank", "alert:alert"]),
        ("AddWholeNumber", "boolean", "AddWholeNumber(reference, minimum, maximum, alert)",
            ["reference:range", "minimum:minimum", "maximum:maximum", "alert:alert"]),
        ("AddDecimal", "boolean", "AddDecimal(reference, minimum, maximum, alert)",
            ["reference:range", "minimum:minimum", "maximum:maximum", "alert:alert"]),
        ("AddTextLength", "boolean", "AddTextLength(reference, minimum, maximum, alert)",
            ["reference:range", "minimum:minimum", "maximum:maximum", "alert:alert"]),
        ("AddDate", "boolean", "AddDate(reference, first, second, alert)",
            ["reference:range", "first:firstDate", "second:secondDate", "alert:alert"]),
        ("AddFormula", "boolean", "AddFormula(reference, formula, alert)",
            ["reference:range", "formula:ruleFormula", "alert:alert"]),
        ("Message", "boolean", "Message(reference, title, message)",
            ["reference:range", "title:inputTitle", "message:inputMessage"]),
        ("Clear", "number", "Clear(reference)", ["reference:range"]),
        ("List", "json", "List()", []),
        ("Remove", "boolean", "Remove(index)", ["index:validationIndex"]),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] FilterMembers =
    [
        ("IsActive", "boolean", "IsActive: boolean", []),
        ("Range", "string", "Range: string", []),
        ("HiddenRows", "number", "HiddenRows: number", []),
        ("Activate", "boolean", "Activate(reference, hasHeader)", ["reference:range", "hasHeader:hasHeader"]),
        ("Deactivate", "void", "Deactivate()", []),
        ("ByValues", "number", "ByValues(column, values)", ["column:filterColumn", "values:listValues"]),
        ("ByCondition", "number", "ByCondition(column, criteria)", ["column:filterColumn", "criteria:criteria"]),
        ("ByConditions", "number", "ByConditions(column, criteria, secondCriteria, join)", ["column:filterColumn", "criteria:criteria", "secondCriteria:secondCriteria", "join:criteriaJoin"]),
        ("ClearColumn", "number", "ClearColumn(column)", ["column:filterColumn"]),
        ("ClearAll", "void", "ClearAll()", []),
        ("Values", "string[]", "Values(column)", ["column:filterColumn"]),
        ("State", "json", "State()", []),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] ScenarioMembers =
    [
        ("Names", "string[]", "Names: string[]", []),
        ("Count", "number", "Count: number", []),
        ("Capture", "boolean", "Capture(name, reference, comment)",
            ["name:scenarioName", "reference:range", "comment:scenarioComment"]),
        ("Apply", "boolean", "Apply(name)", ["name:scenarioName"]),
        ("Remove", "boolean", "Remove(name)", ["name:scenarioName"]),
        ("RangeOf", "string", "RangeOf(name)", ["name:scenarioName"]),
        ("List", "json", "List()", []),
        ("Rename", "boolean", "Rename(name, newName)", ["name:scenarioName", "newName:scenarioNewName"]),
        ("SetComment", "boolean", "SetComment(name, comment)", ["name:scenarioName", "comment:scenarioComment"]),
        ("SetCell", "boolean", "SetCell(name, reference, value)", ["name:scenarioName", "reference:cell", "value:scenarioValue"]),
        ("Update", "boolean", "Update(name)", ["name:scenarioName"]),
        ("Cells", "json", "Cells(name)", ["name:scenarioName"]),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] SolverMembers =
    [
        ("Model", "json", "Model()", []),
        ("SetObjective", "boolean", "SetObjective(reference, goal, target)", ["reference:cell", "goal:solverGoal", "target:solverTarget"]),
        ("SetVariables", "boolean", "SetVariables(references)", ["references:solverVariables"]),
        ("AddConstraint", "boolean", "AddConstraint(reference, relation, value)", ["reference:range", "relation:solverRelation", "value:solverValue"]),
        ("ClearConstraints", "number", "ClearConstraints()", []),
        ("SetMethod", "boolean", "SetMethod(method)", ["method:solverMethod"]),
        ("SetOption", "boolean", "SetOption(name, value)", ["name:solverOption", "value:solverOptionValue"]),
        ("Solve", "string", "Solve()", []),
        ("Clear", "boolean", "Clear()", []),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] BookMembers =
    [
        ("Describe", "json", "Describe()", []),
        ("Names", "json", "Names()", []),
        ("Tables", "json", "Tables()", []),
        ("Connections", "json", "Connections()", []),
        ("RemoveName", "boolean", "RemoveName(name)", ["name:definedName"]),
        ("SetSheetHidden", "boolean", "SetSheetHidden(name, hidden)", ["name:sheetName", "hidden:flag"]),
        ("SetTabColor", "boolean", "SetTabColor(name, hex)", ["name:sheetName", "hex:optionalHex"]),
        ("DefineTable", "boolean", "DefineTable(name, reference, hasHeader)", ["name:tableName", "reference:range", "hasHeader:hasHeader"]),
        ("RemoveTable", "boolean", "RemoveTable(name)", ["name:tableName"]),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] CellsMembers =
    [
        ("Sheet", "json", "Sheet()", []),
        ("Info", "json", "Info(reference)", ["reference:cell"]),
        ("Rows", "json", "Rows(first, count)", ["first:row", "count:count"]),
        ("Columns", "json", "Columns(first, count)", ["first:column", "count:count"]),
        ("Sparklines", "json", "Sparklines()", []),
        ("SetHyperlink", "boolean", "SetHyperlink(reference, url, tip)", ["reference:cell", "url:hyperlinkUrl", "tip:hyperlinkTip"]),
        ("HideColumns", "boolean", "HideColumns(column, count)", ["column:column", "count:count"]),
        ("ShowColumns", "boolean", "ShowColumns(column, count)", ["column:column", "count:count"]),
        ("GroupRows", "boolean", "GroupRows(first, last)", ["first:row", "last:lastRow"]),
        ("GroupColumns", "boolean", "GroupColumns(first, last)", ["first:column", "last:lastColumn"]),
        ("Ungroup", "number", "Ungroup()", []),
        ("AddSparkline", "boolean", "AddSparkline(location, source, kind)", ["location:cell", "source:range", "kind:sparklineKind"]),
        ("RemoveSparklines", "number", "RemoveSparklines(reference)", ["reference:range"]),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] ObjectsMembers =
    [
        ("List", "json", "List()", []),
        ("Describe", "json", "Describe(id)", ["id:objectId"]),
        ("Move", "boolean", "Move(id, anchor)", ["id:objectId", "anchor:anchorCell"]),
        ("Resize", "boolean", "Resize(id, widthMm, heightMm)", ["id:objectId", "widthMm:millimetres", "heightMm:millimetres"]),
        ("Rename", "boolean", "Rename(id, name)", ["id:objectId", "name:objectName"]),
        ("SetChartType", "boolean", "SetChartType(id, kind)", ["id:objectId", "kind:chartKind"]),
        ("SetChartTitle", "boolean", "SetChartTitle(id, title)", ["id:objectId", "title:chartTitle"]),
        ("SetAxisTitles", "boolean", "SetAxisTitles(id, categoryTitle, valueTitle)", ["id:objectId", "categoryTitle:chartTitle", "valueTitle:chartTitle"]),
        ("SetLegend", "boolean", "SetLegend(id, position)", ["id:objectId", "position:legendPosition"]),
        ("SetDataLabels", "boolean", "SetDataLabels(id, on)", ["id:objectId", "on:flag"]),
        ("SetGridLines", "boolean", "SetGridLines(id, on)", ["id:objectId", "on:flag"]),
        ("SetChartSource", "boolean", "SetChartSource(id, reference)", ["id:objectId", "reference:range"]),
        ("SetShapeText", "boolean", "SetShapeText(id, text)", ["id:objectId", "text:shapeText"]),
        ("SetShapeFill", "boolean", "SetShapeFill(id, hex)", ["id:objectId", "hex:optionalHex"]),
        ("SetShapeLine", "boolean", "SetShapeLine(id, hex, widthPt)", ["id:objectId", "hex:hex", "widthPt:lineWidth"]),
        ("SetShapeRotation", "boolean", "SetShapeRotation(id, degrees)", ["id:objectId", "degrees:degrees"]),
        ("Remove", "boolean", "Remove(id)", ["id:objectId"]),
        ("AddControl", "string", "AddControl(kind, anchor)", ["kind:controlKind", "anchor:anchorCell"]),
        ("SetControlLabel", "boolean", "SetControlLabel(id, label)", ["id:objectId", "label:controlLabel"]),
        ("SetControlLink", "boolean", "SetControlLink(id, linkedCell, sourceRange)", ["id:objectId", "linkedCell:controlLinkedCell", "sourceRange:controlSourceRange"]),
        ("SetControlItems", "boolean", "SetControlItems(id, items)", ["id:objectId", "items:controlItems"]),
        ("SetControlValue", "boolean", "SetControlValue(id, value)", ["id:objectId", "value:controlValue"]),
        ("SetControlChecked", "boolean", "SetControlChecked(id, state)", ["id:objectId", "state:controlCheckState"]),
        ("SetControlEnabled", "boolean", "SetControlEnabled(id, enabled)", ["id:objectId", "enabled:flag"]),
        ("SetBounds", "boolean", "SetBounds(id, anchor, widthMm, heightMm)", ["id:objectId", "anchor:anchorCell", "widthMm:millimetres", "heightMm:millimetres"]),
        ("InsertImage", "string", "InsertImage(path, anchor)", ["path:imagePath", "anchor:anchorCell"]),
        ("InsertMedia", "string", "InsertMedia(path, anchor)", ["path:mediaPath", "anchor:anchorCell"]),
    ];

    private static readonly (string Member, string Type, string Signature, string[] Parameters)[] CommentsMembers =
    [
        ("Count", "number", "Count: number", []),
        ("List", "json", "List()", []),
        ("Thread", "json", "Thread(reference)", ["reference:cell"]),
        ("Add", "boolean", "Add(reference, text)", ["reference:cell", "text:commentText"]),
        ("Reply", "boolean", "Reply(reference, text)", ["reference:cell", "text:commentText"]),
        ("Resolve", "boolean", "Resolve(reference, resolved)", ["reference:cell", "resolved:flag"]),
        ("Show", "boolean", "Show(reference, visible)", ["reference:cell", "visible:flag"]),
        ("Remove", "boolean", "Remove(reference)", ["reference:cell"]),
        ("RemoveAll", "number", "RemoveAll()", []),
    ];

    private static readonly IReadOnlySet<string> ReadsFiles = new HashSet<string>(StringComparer.Ordinal) { "objects.InsertImage", "objects.InsertMedia" };

    private static readonly IReadOnlySet<string> Destructive = new HashSet<string>(StringComparer.Ordinal)
    {
        "doc.RemoveSheet", "sheet.Clear", "sheet.DeleteRows", "sheet.DeleteColumns", "sheet.Replace",
        "rules.Clear", "validation.Clear", "cells.RemoveSparklines", "comments.RemoveAll",
    };

    public IEnumerable<PulseOffice.Scripting.Editor.ApiRootSpec> Roots =>
    [
        Root("doc", "Document", DocMembers),
        Root("sheet", "Sheet", SheetMembers),
        Root("pivot", "Pivot", PivotMembers),
        Root("slicers", "Slicers", SlicerMembers),
        Root("page", "Print", PrintMembers),
        Root("rules", "Rules", RuleMembers),
        Root("validation", "Validation", ValidationMembers),
        Root("filter", "Filter", FilterMembers),
        Root("scenarios", "Scenarios", ScenarioMembers),
        Root("solver", "Solver", SolverMembers),
        Root("book", "Book", BookMembers),
        Root("cells", "Cells", CellsMembers),
        Root("objects", "Objects", ObjectsMembers),
        Root("comments", "Comments", CommentsMembers),
    ];

    private PulseOffice.Scripting.Editor.ApiRootSpec Root(
        string name, string type, IEnumerable<(string Member, string Type, string Signature, string[] Parameters)> members) =>
        new(ModuleKind.Sheets, name, type,
            [.. members.Select(member => new PulseOffice.Scripting.Editor.ApiMemberSpec(
                member.Member, member.Type, member.Signature, member.Parameters,
                Reads: member.Type == "json" || member.Member == "Describe",
                Destructive: Destructive.Contains($"{name}.{member.Member}"),
                Diagnostic: member.Member == "Describe",
                ReadsFiles: ReadsFiles.Contains($"{name}.{member.Member}")))]);
}
