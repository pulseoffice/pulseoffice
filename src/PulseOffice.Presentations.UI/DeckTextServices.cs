using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Editing;
using PulseOffice.UI.Controls.Text.Rich;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckTextServices
{
    public DeckTextServices(
        ITextFrameComposer? composer,
        ITextCaretGeometry? caret,
        IPlainTextPositions? positions,
        InlineEditingServices? editing,
        ITextEditSplice? splice,
        ICaretWord word)
    {
        Composer = composer ?? new TextFrameComposer(new ListLabels());
        Caret = caret ?? new TextCaretGeometry();
        Positions = positions ?? new PlainTextPositions();
        Editing = editing ?? new InlineEditingServices(new CaretRowNavigation(), new PulseOffice.Text.Input.PreeditComposer(), null);
        Splice = splice ?? new TextEditSplice();
        Field = new RichTextFieldServices(Composer, new RichTextFramePainter(Composer), Caret, Positions, Editing, word, Splice);
    }

    public ITextFrameComposer Composer { get; }

    public ITextCaretGeometry Caret { get; }

    public IPlainTextPositions Positions { get; }

    public InlineEditingServices Editing { get; }

    public ITextEditSplice Splice { get; }

    public RichTextFieldServices Field { get; }
}
