using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round359FolioFormulaCaretTests
{
    [Fact]
    public Task Typing_after_inserting_an_inline_formula_keeps_the_formula() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Prova ");
        var size = new DocumentSize(Twip.FromCentimeters(1), Twip.FromCentimeters(0.5));
        var formula = new FormulaObject { Id = "emb1", Expression = "x^2", FontSize = 12 };
        Assert.True(scene.Services.GetRequiredService<IFolioObjectEditing>().Insert(scene.Editor, new ObjectInsertion(formula, size, ObjectAnchorKind.AsCharacter, WrapMode.None)));

        Assert.Null(scene.Editor.SelectedObjectId);
        scene.Type("fine");

        Assert.Single(scene.Document.Objects.All);
        Assert.Equal("Prova fine", scene.Paragraphs[0]);
    }, CancellationToken.None);
}
