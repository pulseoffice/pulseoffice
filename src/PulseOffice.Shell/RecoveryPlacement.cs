namespace PulseOffice.Shell;

public sealed record RecoveryPlace(int TabOrder, bool Active);

public interface IRecoveryPlacement
{
    RecoveryPlace? PlaceOf(OpenDocument document);
}

public sealed class WorkspaceRecoveryPlacement(IDocumentWorkspace workspace) : IRecoveryPlacement
{
    public RecoveryPlace? PlaceOf(OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var index = workspace.Documents.ToList().FindIndex(open => ReferenceEquals(open.History, document.History));
        return index < 0 ? null : new RecoveryPlace(index, ReferenceEquals(workspace.Active?.History, document.History));
    }
}
