using PulseOffice.Shell;

namespace PulseOffice.Documents.UI.Shell;

public sealed class FolioBlankDocument(ITextDocumentFactory documents, PulseOffice.Localization.ITextCatalog texts) : IBlankDocumentModel<TextDocument>
{
    public TextDocument Create()
    {
        var document = documents.Create();
        if (texts.IsRightToLeft && document.Styles.Paragraph.Find(PulseOffice.Documents.Styles.DefaultStyleNames.Standard) is { } standard)
            standard.Paragraph = standard.Paragraph with { Direction = PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft };
        return document;
    }
}
