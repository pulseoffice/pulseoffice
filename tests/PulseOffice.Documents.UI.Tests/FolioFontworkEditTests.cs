using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Fontwork;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioFontworkEditTests
{
    private sealed class AnsweringFontwork : IFontworkPrompt
    {
        public FontworkObject? Seen { get; private set; }

        public Task<FontworkObject?> CreateAsync(string titleKey, CancellationToken ct = default) => Task.FromResult<FontworkObject?>(null);

        public Task<FontworkWarp?> ChooseWarpAsync(string titleKey, FontworkObject current, CancellationToken ct = default) => Task.FromResult<FontworkWarp?>(null);

        public Task<FontworkObject?> EditAsync(string titleKey, FontworkObject current, CancellationToken ct = default)
        {
            Seen = current;
            return Task.FromResult<FontworkObject?>(current with { Text = "After", Warp = FontworkWarp.Wave });
        }
    }

    [Fact]
    public Task AnInsertedFontworkReopensWithItsTextAndIsReplacedInOneUndoStep() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("x");
        var objects = scene.Services.GetRequiredService<IFolioObjectEditing>();
        var size = FormulaObject.StandardSize;
        objects.Insert(scene.Editor, new ObjectInsertion(new FontworkObject { Id = "w1", Text = "Before" }, size, ObjectAnchorKind.Paragraph, WrapMode.None));
        var placed = scene.Document.Objects.All.Single(item => item.Content is EmbeddedContent { Value: FontworkObject });
        scene.Editor.SelectObject(placed.Id);
        var prompt = new AnsweringFontwork();
        var activation = new FolioObjectActivation(objects, null, prompt);

        Assert.True(activation.CanEditFontwork(scene.Editor));
        Assert.False(activation.CanEditFormula(scene.Editor));
        Assert.True(activation.ActivateAsync(scene.Editor, CancellationToken.None).GetAwaiter().GetResult());

        Assert.Equal("Before", prompt.Seen?.Text);
        Assert.Equal(("After", FontworkWarp.Wave), Art(scene));
        scene.History.Undo();
        Assert.Equal(("Before", FontworkWarp.ArchUp), Art(scene));
    }, CancellationToken.None);

    private static (string, FontworkWarp) Art(FolioScene scene)
    {
        var art = scene.Document.Objects.All.Select(item => item.Content).OfType<EmbeddedContent>().Select(content => content.Value).OfType<FontworkObject>().Single();
        return (art.Text, art.Warp);
    }
}
