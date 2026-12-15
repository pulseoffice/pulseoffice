using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class EmbeddedReturnTests
{
    private static OpenDocument Document(string title) =>
        new(ModuleKind.Documents, title, new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());

    [Fact]
    public void Closing_an_embedded_document_returns_to_its_host()
    {
        var workspace = new DocumentWorkspace();
        var host = Document("host");
        var other = Document("other");
        var embedded = Document("embedded");
        workspace.Open(host);
        workspace.Open(other);
        workspace.Open(embedded);
        embedded.ReturnsTo = host;
        workspace.Activate(embedded);

        workspace.Close(embedded);

        Assert.Same(host, workspace.Active);
    }
}
