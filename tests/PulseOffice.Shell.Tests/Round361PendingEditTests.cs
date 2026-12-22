using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round361PendingEditTests
{
    private sealed class TypingView : Avalonia.Controls.Panel, ILivePendingEdits
    {
        public bool HasPendingEdits { get; private set; }

        public event EventHandler? PendingEdited;

        public void Type()
        {
            HasPendingEdits = true;
            PendingEdited?.Invoke(this, EventArgs.Empty);
        }
    }

    [Fact]
    public void Text_being_typed_marks_the_document_modified_and_announces_it()
    {
        var view = new TypingView();
        var document = new OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Presentations, "d1", view, new PulseOffice.Document.Commands.UndoStack());
        var announced = 0;
        document.PendingEdited += (_, _) => announced++;

        view.Type();

        Assert.True(document.IsModified);
        Assert.Equal(1, announced);
        Assert.EndsWith("•", document.DisplayName);
    }
}
