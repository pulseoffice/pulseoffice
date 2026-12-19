namespace PulseOffice.Shell;

public interface IDocumentPrintFlow
{
    Task PrintAsync(OpenDocument document, CancellationToken ct);
}
