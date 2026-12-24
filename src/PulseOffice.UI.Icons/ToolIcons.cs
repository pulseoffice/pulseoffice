namespace PulseOffice.UI.Icons;

public sealed class ToolIcons() : DictionaryIconCatalog(Shapes)
{
    private static readonly (string, string)[] Shapes =
    [
        ("shell.tools.fonts", "M4 19l5-14 5 14 M6 14h6 M15 19l3-8 3 8 M16 16h4"),
        ("shell.tools.recordMacro", "M12 5a7 7 0 1 0 0 14 7 7 0 0 0 0-14z M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z"),
        ("shell.tools.macroSignature", "M8 4l-4 4 4 4 M16 4l4 4-4 4 M4 19c3-4 5 1 7-2s3 2 5 0 M18 19h2"),
        ("ledger.macro.editor", "M8 8l-4 4 4 4 M16 8l4 4-4 4 M13 5l-2 14"),
        ("deck.macro.editor", "M8 8l-4 4 4 4 M16 8l4 4-4 4 M13 5l-2 14"),
        ("ledger.macro.run", "M7 5l12 7-12 7z"),
        ("deck.macro.run", "M7 5l12 7-12 7z"),
        ("ledger.sheet.events", "M6 9a6 6 0 1 1 12 0c0 5 2 6 2 6H4s2-1 2-6z M10 19a2 2 0 0 0 4 0"),
        ("ledger.form.tabOrder", "M4 5h6v6H4z M14 5h6v6h-6z M4 13h6v6H4z M14 13h6v6h-6z M10 8h4 M17 11v2 M14 16h-4"),
        ("shell.form.automaticFocus", "M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8z M4 8V4h4 M20 8V4h-4 M4 16v4h4 M20 16v4h-4"),
        ("shell.form.designMode", "M4 20l4-1 10-10-3-3L5 16z M14 6l3 3 3-3-3-3z"),
        ("ledger.form.properties", "M5 4h14v16H5z M9 9h6 M9 13h6 M9 17h3"),
        ("ledger.form.insert.textBox", "M3 7h18v10H3z M7 10h8"),
        ("ledger.form.insert.checkBox", "M4 4h16v16H4z M8 12l3 3 5-6"),
        ("ledger.form.insert.optionButton", "M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16z M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z"),
        ("ledger.form.insert.listBox", "M4 4h16v16H4z M7 8h10 M7 12h10 M7 16h6"),
        ("ledger.form.insert.comboBox", "M3 7h18v10H3z M16 7v10 M17.5 11l1.5 2 1.5-2"),
        ("ledger.form.insert.pushButton", "M3 8h18v8H3z M8 12h8"),
        ("ledger.form.insert.label", "M3 8h14l4 4-4 4H3z"),
        ("ledger.form.insert.imageButton", "M3 6h18v12H3z M6 15l4-4 3 3 2-2 3 3 M15 9h.01"),
        ("ledger.form.insert.formattedField", "M3 7h18v10H3z M6 12h3 M11 10v4 M13 10h4 M15 10v4"),
        ("ledger.form.insert.dateField", "M3 7h18v10H3z M6 10h6v5H6z M6 12h6 M15 11l1.5 2 1.5-2"),
        ("ledger.form.insert.timeField", "M3 7h18v10H3z M9 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z M9 10.5V12l1 1 M15 11l1.5 2 1.5-2"),
        ("ledger.form.insert.numericField", "M3 7h18v10H3z M7 10l1-1v6 M11 10h2l-2 5h2 M17 9v2 M17 13v2"),
        ("ledger.form.insert.currencyField", "M3 7h18v10H3z M11 9.5a2 2 0 0 0-2-.5c-1.5.4-1.5 2 0 2.4s1.5 2-0 2.4a2 2 0 0 1-2-.5 M9 8v1 M9 14v1 M14 12h4"),
        ("ledger.form.insert.patternField", "M3 7h18v10H3z M6 12h1 M9 12h1 M12 12h1 M15 12h1 M18 12h.01"),
        ("ledger.form.insert.groupBox", "M3 6h3 M12 6h9v14H3V6 M7 4h4v4H7z"),
        ("ledger.form.insert.imageControl", "M4 4h16v16H4z M7 16l4-5 3 3 2-2 2 4 M15 8h.01"),
        ("ledger.form.insert.fileSelection", "M3 7h13v10H3z M16 7h5v10h-5 M17.5 12h.01 M19.5 12h.01 M6 12h6"),
        ("ledger.form.insert.tableControl", "M3 5h18v14H3z M3 9h18 M3 13h18 M9 5v14 M15 5v14"),
        ("ledger.form.insert.navigationBar", "M3 8h18v8H3z M7 12l2-2v4z M17 12l-2-2v4z M11 12h2"),
        ("ledger.form.insert.spinButton", "M7 3h10v18H7z M7 12h10 M10 8l2-2 2 2 M10 16l2 2 2-2"),
        ("ledger.form.insert.scrollBar", "M9 3h6v18H9z M10.5 6L12 4.5 13.5 6 M10.5 18l1.5 1.5 1.5-1.5 M10 9h4v5h-4z"),
        ("shell.tools.autocorrectWhileTyping", "M4 18l3-12 3 12 M5 14h4 M13 14l3 3 5-7"),
        ("shell.tools.customize", "M4 6h10 M18 6h2 M4 12h4 M12 12h8 M4 18h10 M18 18h2 M16 4v4 M10 10v4 M16 16v4"),
    ];
}
