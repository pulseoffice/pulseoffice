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

    public bool PickingAreas { get; set; }

    public bool TakesAreas => !PickingReference || PickingAreas;

    public bool DesignMode { get; set; }

    public ISheetSpelling? Spelling { get; set; }

    public SpellingMarkSpans SpellingSpans { get; } = new();

    public ShapeObject? LiveShape { get; set; }

    public NotePreview? NotePreview { get; set; }

    public PageBreakPreview? PageBreakPreview { get; set; }

    public string PageLabelFormat { get; set; } = "Page {0}";

    public PulseOffice.Sheets.Printing.SheetPageBreaks AutomaticPageBreaks { get; set; } = PulseOffice.Sheets.Printing.SheetPageBreaks.None;

    public ICellErrorTips ErrorTips { get; set; } = new NoCellErrorTips();

    public ICellLinkClicking CellLinks { get; set; } = new FixedCellLinkClicking(true);

    public ICellEnterMove EnterMove { get; set; } = new FixedCellEnterMove(EnterMoveDirection.Down);

    public Func<CellAddress, bool> ChoicesAvailable { get; set; } = _ => false;

    public Func<IEnumerable<CellAddress>> StandingChoices { get; set; } = () => [];
}

internal sealed record NotePreview(CellAddress Address, CommentBox Box);

internal sealed record PageBreakPreview(bool IsRow, int Index);
