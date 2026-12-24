using PulseOffice.Document.Commands;
using PulseOffice.Documents.Editing;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Fields;

public interface IFileNameFields
{
    void Name(TextDocument document, string? fileName);
}

public sealed class FileNameFields(IFieldUpdater fields) : IFileNameFields
{
    private readonly IReadOnlySet<TextFieldKind> _kinds = new HashSet<TextFieldKind> { TextFieldKind.FileName };

    public void Name(TextDocument document, string? fileName)
    {
        document.FileName = fileName;
        if (!fields.Present(document, _kinds)) return;
        var recorder = new EditRecorder(document, "file-name-fields");
        fields.Refresh(document, recorder, new FieldUpdate(new NoFieldLayoutFacts(), DateTime.MinValue) { Kinds = _kinds });
        recorder.Commit(new UndoStack());
    }
}
