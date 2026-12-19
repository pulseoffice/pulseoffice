using PulseOffice.Shell;

namespace PulseOffice.Documents.UI.Shell;

public sealed class FolioBlankDocument(ITextDocumentFactory documents) : IBlankDocumentModel<TextDocument>
{
    public TextDocument Create() => documents.Create();
}
