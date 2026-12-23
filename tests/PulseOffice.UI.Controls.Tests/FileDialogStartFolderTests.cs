using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class FileDialogStartFolderTests
{
    private static readonly string Root = PulseOffice.Testing.TestTemp.Root;

    private readonly string _documents = Path.Combine(Root, "Documents");
    private readonly string _work = Path.Combine(Root, "work");

    private FileDialogStartFolder Folders(params string[] existing) =>
        new(folder => existing.Contains(folder), () => [_documents, Root]);

    [Fact]
    public void Without_a_document_folder_the_chooser_starts_in_documents()
    {
        Assert.Equal(_documents, Folders(_documents, Root).Choose(null));
    }

    [Fact]
    public void The_last_used_folder_wins_over_documents_and_the_document_folder_over_both()
    {
        var folders = Folders(_documents, _work, Root);
        folders.Used(Path.Combine(_work, "deck.odp"));

        Assert.Equal(_work, folders.Choose(null));
        Assert.Equal(_documents, folders.Choose(_documents));
        Assert.Equal(Root, Folders(Root).Choose(Path.Combine(Root, "missing")));
    }
}
