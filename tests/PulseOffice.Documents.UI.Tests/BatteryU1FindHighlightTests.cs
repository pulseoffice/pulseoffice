using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class BatteryU1FindHighlightTests
{
    [Fact]
    public Task Highlights_leave_the_document_they_were_drawn_in_when_another_becomes_active() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("alfa beta alfa");
        var context = scene.Services.GetRequiredService<IActiveFolioContext>();
        var highlights = scene.Services.GetRequiredService<IFolioFindHighlights>();
        var commands = new FolioFindCommandsFactory().Create(scene.Services);
        commands.Highlight(new SearchQuery("alfa"));
        Assert.NotEmpty(highlights.Of(scene.Editor));

        context.Detach(context.Target!);
        commands.Highlight(null);

        Assert.Empty(highlights.Of(scene.Editor));
    }, CancellationToken.None);
}
