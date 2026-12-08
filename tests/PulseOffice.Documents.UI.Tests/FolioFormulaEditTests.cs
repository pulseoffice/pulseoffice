using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioFormulaEditTests
{
    private sealed class AnsweringFormula(string answer) : PulseOffice.Formulas.Editor.IFormulaPrompt
    {
        public string? Seen { get; private set; }

        public Task<string?> AskAsync(string existing, string titleKey, CancellationToken ct)
        {
            Seen = existing;
            return Task.FromResult<string?>(answer);
        }
    }

    [Fact]
    public Task AnInsertedFormulaReopensWithItsSourceAndIsReplacedInOneUndoStep() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("x");
        var objects = scene.Services.GetRequiredService<IFolioObjectEditing>();
        objects.Insert(scene.Editor, new ObjectInsertion(new FormulaObject { Id = "f1", Expression = "a over b", NaturalSize = FormulaObject.StandardSize },
            FormulaObject.StandardSize, ObjectAnchorKind.AsCharacter, WrapMode.None));
        var placed = scene.Document.Objects.All.Single(item => item.Content is EmbeddedContent { Value: FormulaObject });
        scene.Editor.SelectObject(placed.Id);
        var prompt = new AnsweringFormula("sqrt{2}");
        var activation = new FolioObjectActivation(objects, prompt);

        Assert.True(activation.CanEditFormula(scene.Editor));
        Assert.True(activation.EditFormulaAsync(scene.Editor, CancellationToken.None).GetAwaiter().GetResult());

        Assert.Equal("a over b", prompt.Seen);
        Assert.Equal("sqrt{2}", Expression(scene));
        scene.History.Undo();
        Assert.Equal("a over b", Expression(scene));
    }, CancellationToken.None);

    private static string Expression(FolioScene scene) =>
        scene.Document.Objects.All.Select(item => item.Content).OfType<EmbeddedContent>().Select(content => content.Value).OfType<FormulaObject>().Single().Expression;
}
