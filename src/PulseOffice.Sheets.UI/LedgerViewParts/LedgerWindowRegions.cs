using Avalonia.Input;
using PulseOffice.UI.Controls.Navigation;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class LedgerWindowRegions(LedgerCellEditing editing, SheetGridView grid, LedgerShapeTextSession shapeText, SheetTabStrip sheetTabs)
{
    public IReadOnlyList<IWindowRegion> All =>
    [
        new DelegateWindowRegion(
            () => editing.NameBox.IsEffectivelyVisible,
            () => editing.NameBox.IsKeyboardFocusWithin || editing.FormulaBox.IsKeyboardFocusWithin,
            () =>
            {
                editing.FocusArea(SheetInputArea.NameBox);
                return true;
            }),
        new DelegateWindowRegion(
            () => grid.IsEffectivelyVisible,
            () => grid.IsKeyboardFocusWithin || editing.CellEditor.IsKeyboardFocusWithin || shapeText.Editor.IsKeyboardFocusWithin,
            () => grid.Focus(NavigationMethod.Tab)),
        new DelegateWindowRegion(
            () => sheetTabs.IsEffectivelyVisible, () => sheetTabs.IsKeyboardFocusWithin, sheetTabs.FocusFromKeyboard),
    ];
}
