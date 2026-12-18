using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Layout.Tree;

namespace PulseOffice.Documents.UI.Editing;

public sealed record FolioPreparation(TextDocument Document, IDocumentLayoutEngine Engine, DocumentLayout Layout, IFolioProgressiveLayout? Pending = null);
