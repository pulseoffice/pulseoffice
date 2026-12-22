using PulseOffice.Documents;
using PulseOffice.Localization;
using PulseOffice.Shell;

namespace PulseOffice.Documents.UI.Commands;

public interface IFolioMergeNaming
{
    string Stem(TextDocument template);
}

public sealed class FolioMergeNaming(IDocumentWorkspace workspace, ITextCatalog texts) : IFolioMergeNaming
{
    public string Stem(TextDocument template)
    {
        ArgumentNullException.ThrowIfNull(template);
        if (!string.IsNullOrWhiteSpace(template.FileName)) return Path.GetFileNameWithoutExtension(template.FileName);
        return workspace.Documents.FirstOrDefault(open => ReferenceEquals(open.Model, template))?.Title is { Length: > 0 } title ? title : texts["document.defaultName"];
    }
}
