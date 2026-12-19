using PulseOffice.Drawing.Shapes;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.GridParts;

internal sealed class GridDisplayOptions
{
    public bool ShowFormulas { get; set; }

    public Func<string, string> FormulaText { get; set; } = formula => formula;

    public bool ShowGridLines { get; set; } = true;

    public bool HighlightValues { get; set; }

    public bool HighlightRowAndColumn { get; set; }

    public bool ShowHiddenMarkers { get; set; }

    public bool ShowPageBreaks { get; set; }

    public bool PickingReference { get; set; }

    public bool DesignMode { get; set; }

    public ISheetSpelling? Spelling { get; set; }

    public ShapeObject? LiveShape { get; set; }

    public NotePreview? NotePreview { get; set; }

    public PageBreakPreview? PageBreakPreview { get; set; }

    public ICellErrorTips ErrorTips { get; set; } = new NoCellErrorTips();

    public ICellLinkClicking CellLinks { get; set; } = new FixedCellLinkClicking(true);

    public ICellEnterMove EnterMove { get; set; } = new FixedCellEnterMove(EnterMoveDirection.Down);

    public Func<CellAddress, bool> ChoicesAvailable { get; set; } = _ => false;
}

internal sealed record NotePreview(CellAddress Address, CommentBox Box);

internal sealed record PageBreakPreview(bool IsRow, int Index);
