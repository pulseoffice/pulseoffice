using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.VisualTree;
using PulseOffice.UI.Controls.Text.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round353FolioAutomationTests
{
    [Fact]
    public Task The_typing_surface_tells_screen_readers_the_paragraph_at_the_caret() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var sink = scene.View.GetVisualDescendants().OfType<TextInputSink>().Single();
        var peer = ControlAutomationPeer.CreatePeerForElement(sink);

        scene.Editor.Type("Round 353");

        Assert.Equal(AutomationControlType.Document, peer.GetAutomationControlType());
        Assert.Equal("Round 353", Assert.IsAssignableFrom<IValueProvider>(peer).Value);
        Assert.False(string.IsNullOrEmpty(peer.GetName()));
    }, TestContext.Current.CancellationToken);
}
