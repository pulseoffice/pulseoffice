using PulseOffice.Document.Forms;

namespace PulseOffice.Documents.Objects;

public sealed class TextDocumentMacroReferences(TextDocument document) : IMacroReferences
{
    public Action? Rename(string from, string to)
    {
        var undo = new MacroReferenceUndo();
        foreach (var item in document.Objects.All.ToList())
        {
            if (item.Content is not EmbeddedContent { Value: FormControlObject control } content
                || MacroReferenceNames.Renamed(control.Properties, from, to) is not { } properties) continue;
            var replacement = item.CopyAs(item.Id, item.Anchor, content.With(control with { Properties = properties }));
            document.Objects.Exchange(replacement);
            undo.Add(() => document.Objects.Exchange(item));
        }
        return undo.Build();
    }
}
