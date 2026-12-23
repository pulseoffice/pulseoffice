using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Protection;

namespace PulseOffice.Documents.UI.Editing;

public sealed class FolioEditGate(FolioEditor editor, FolioEditingServices services)
{
    public event EventHandler<EditVerdict>? Refused;

    public bool Locked() => editor.ReadOnly() || Generated(editor.Anchor.ParagraphId) || Generated(editor.Caret.ParagraphId);

    public bool RefusesEdit() => editor.ReadOnly() ? RefuseReadOnly() : Refuses(Verdict());

    public bool RefusesEdit(string paragraphId) =>
        editor.ReadOnly() ? RefuseReadOnly() : Refuses(services.Guard.Check(editor.Document, paragraphId));

    public bool ContentLocked() => editor.ReadOnly() || editor.Document.Protection.Restriction is DocumentRestriction.ReadOnly or DocumentRestriction.Comments
        && Verdict() == EditVerdict.ProtectedDocument || FormBlocks();

    public bool FormsOnly() => services.Controls.Forms.Restricts(editor.Document);

    public bool FormBlocks() => FormsOnly() && !FillsForm();

    public bool ParagraphLocked() => ContentLocked() || FormsOnly() && !services.Controls.Forms.Fills(editor.Document, WholeParagraphs());

    private DocumentRange WholeParagraphs()
    {
        var selection = editor.Selection;
        var last = services.Stories.Find(editor.Document, selection.End.ParagraphId).Paragraph;
        return new DocumentRange(new DocumentPosition(selection.Start.ParagraphId, 0), new DocumentPosition(last.Id, last.Text.Length));
    }

    public bool CanComment() => !editor.ReadOnly() && services.Guard.CanComment(editor.Document);

    public bool RefusesComment() =>
        editor.ReadOnly() ? RefuseReadOnly() : !services.Guard.CanComment(editor.Document) && Refuses(EditVerdict.ProtectedDocument);

    public bool RefusesShielded(DocumentRange range) =>
        editor.Shielded(range) && Refuses(FormRefuses(range) || services.Controls.Guard.Protects(editor.Document, range) ? EditVerdict.ProtectedDocument : EditVerdict.ProtectedMarks);

    public bool DocumentLocked() => editor.ReadOnly() || editor.Document.Protection.Restriction is DocumentRestriction.ReadOnly
        or DocumentRestriction.Comments or DocumentRestriction.Forms;

    public bool RefusesRange(DocumentRange range)
    {
        if (editor.ReadOnly()) return RefuseReadOnly();
        var verdict = services.Order.Between(editor.Document, range.Start, range.End)
            .Select(paragraph => services.Guard.Check(editor.Document, paragraph.Id))
            .FirstOrDefault(candidate => candidate != EditVerdict.Allowed);
        return Refuses(verdict == EditVerdict.Allowed ? services.Guard.Check(editor.Document, range) : verdict);
    }

    public bool RefusesFormat(DocumentRange range)
    {
        if (editor.ReadOnly()) return RefuseReadOnly();
        var verdict = new[] { editor.Anchor.ParagraphId, editor.Caret.ParagraphId }
            .Concat(services.Order.Between(editor.Document, range.Start, range.End).Select(paragraph => paragraph.Id))
            .Select(id => services.Guard.Check(editor.Document, id))
            .FirstOrDefault(candidate => candidate is not (EditVerdict.Allowed or EditVerdict.Generated));
        return Refuses(verdict);
    }

    public bool RefusesDocumentEdit()
    {
        if (editor.ReadOnly()) return RefuseReadOnly();
        return DocumentLocked() && Refuses(EditVerdict.ProtectedDocument);
    }

    public EditVerdict Verdict() => services.Guard.Check(editor.Document, editor.Selection);

    public bool FillsForm() =>
        !editor.ReadOnly() && services.Controls.Forms.Fills(editor.Document, editor.HasSelection ? editor.Selection : DocumentRange.At(editor.Caret));

    public bool RefusesFilling() => !FillsForm() && RefusesEdit();

    public bool FormRefuses(DocumentRange range) =>
        services.Controls.Forms.Restricts(editor.Document) && !services.Controls.Forms.Fills(editor.Document, range);

    private bool Refuses(EditVerdict verdict)
    {
        if (verdict == EditVerdict.Allowed) return false;
        Refused?.Invoke(this, verdict);
        return true;
    }

    private bool RefuseReadOnly() => Refuses(EditVerdict.ReadOnlyDocument);

    public bool Generated(string paragraphId) => services.Guard.Check(editor.Document, paragraphId) != EditVerdict.Allowed;
}
