using PulseOffice.UI.Commands;

namespace PulseOffice.Desktop.Composition;

public static class PulseContextualTabs
{
    public static IRibbonContextualTabs Build() => new RibbonContextualTabs(Tabs);

    private static readonly (string Tab, SelectionKind Selection)[] Tabs =
    [
        ("object", SelectionKind.AnyObject),
        ("picture", SelectionKind.Image),
        ("chart", SelectionKind.Chart),
        ("table", SelectionKind.Table),
        ("pivot", SelectionKind.PivotTable),
    ];

    public static readonly (string Match, string Path)[] Placements =
    [
        ("folio.chart.edit", "chart/chart"),
        ("deck.object.flip*", "object/rotate"),
        ("deck.object.group", "object/arrange/group"),
        ("deck.object.ungroup", "object/arrange/group"),
        ("deck.image.crop", "picture/adjust"),
        ("deck.image.replace", "picture/adjust"),
        ("deck.image.color", "picture/adjust"),
        ("deck.image.tone", "picture/adjust"),
        ("deck.image.colorReplacer", "picture/adjust"),
        ("deck.image.compress", "picture/adjust"),
        ("deck.image.originalSize", "picture/size"),
        ("deck.chart.edit", "chart/chart"),
        ("deck.table.insertRowAbove", "table/rowsColumns"),
        ("deck.table.addRow", "table/rowsColumns"),
        ("deck.table.insertColumnLeft", "table/rowsColumns"),
        ("deck.table.addColumn", "table/rowsColumns"),
        ("deck.table.removeRow", "table/rowsColumns/delete"),
        ("deck.table.removeColumn", "table/rowsColumns/delete"),
        ("deck.table.delete", "table/rowsColumns/delete"),
        ("deck.table.optimalRowHeight", "table/size"),
        ("deck.table.distributeRows", "table/size"),
        ("deck.table.optimalColumnWidth", "table/size"),
        ("deck.table.distributeColumns", "table/size"),
        ("deck.table.style", "table/design"),
        ("deck.table.borders", "table/design"),
        ("deck.table.cellLayout", "table/size"),
        ("deck.table.merge", "table/size"),
        ("deck.table.split", "table/size"),
        ("deck.table.valignTop", "table/size"),
        ("deck.table.valignCenter", "table/size"),
        ("deck.table.valignBottom", "table/size"),
        ("deck.table.styleOptions", "table/design"),
        ("deck.table.edit", "table/data"),
        ("deck.table.sortAscending", "table/data"),
        ("deck.table.sortDescending", "table/data"),
        ("deck.table.sort", "table/data"),
        ("ledger.pivot.calculatedField", "pivot/pivot"),
        ("ledger.pivot.delete", "pivot/pivot"),
        ("ledger.database.refresh", "table/table"),
        ("ledger.chart.moveToNewSheet", "chart/chart"),
        ("ledger.chart.delete", "chart/chart"),
        ("ledger.image.resetCrop", "picture/adjust"),
        ("ledger.image.replace", "picture/adjust"),
        ("ledger.image.color", "picture/adjust"),
        ("ledger.image.tone", "picture/adjust"),
        ("ledger.image.colorReplacer", "picture/adjust"),
        ("ledger.image.compress", "picture/adjust"),
        ("ledger.object.format", "object/properties"),
        ("ledger.object.positionSize", "object/properties"),
        ("ledger.object.delete", "object/properties"),
    ];
}
