using PulseOffice.Document.Forms;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class MacroRenameInteractionsTests
{
    [Fact]
    public void Renaming_rebinds_run_macro_interactions_and_undo_restores_them()
    {
        var deck = new Presentation();
        var slide = new Slide("s1", SlideLayout.Blank);
        deck.AddExisting(slide);
        slide.SetInteraction(new InteractiveAction { TargetId = "a", Kind = InteractionKind.RunMacro, Reference = "Greet" });
        slide.SetInteraction(new InteractiveAction { TargetId = "b", Kind = InteractionKind.Hyperlink, Reference = "Greet" });

        var undo = new PresentationMacroReferences(deck).Rename("Greet", "Hello");

        Assert.Equal("Hello", slide.Interaction("a")!.Reference);
        Assert.Equal("Greet", slide.Interaction("b")!.Reference);
        undo!();
        Assert.Equal("Greet", slide.Interaction("a")!.Reference);
    }
}
