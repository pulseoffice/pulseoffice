using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioShapeCascadeTests
{
    [Fact]
    public Task Shapes_inserted_one_after_another_at_the_same_place_cascade() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var objects = scene.Services.GetRequiredService<IFolioObjectEditing>();
        var size = new DocumentSize(Twip.FromCentimeters(4), Twip.FromCentimeters(3));
        for (var index = 0; index < 3; index++)
        {
            scene.Editor.SelectObject(null);
            Assert.True(objects.Insert(scene.Editor, new ObjectInsertion(new ShapeObject { Id = $"s{index}", Shape = ShapeKind.Rectangle }, size, ObjectAnchorKind.Paragraph, WrapMode.Parallel)));
        }
        var places = scene.Document.Objects.All.Select(item => (item.Placement.X, item.Placement.Y)).ToList();
        Assert.Equal(3, places.Distinct().Count());
    }, CancellationToken.None);
}
