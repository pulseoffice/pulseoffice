using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.UI.Canvas;
using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioRegionTagTests
{
    [Fact]
    public Task The_hover_tag_offers_to_add_a_header_or_names_the_existing_one() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var tags = scene.Services.GetRequiredService<IFolioRegionTags>();
        var texts = scene.Services.GetRequiredService<ITextCatalog>();
        var view = scene.Services.GetRequiredService<IFolioViewLayout>();
        var page = scene.Editor.DisplayLayout.Pages[0];
        PageSlot[] slots = [new(0, 0, 0, 10000, 10000)];
        var inHeader = new Point(page.Content.X + 5, page.Content.Y / 2);
        var inFooter = new Point(page.Content.X + 5, page.Content.Bottom + 5);

        var add = tags.Offer(scene.Editor, slots, 1, inHeader);
        Assert.NotNull(add);
        Assert.True(add.Header);
        Assert.False(add.Existing);
        Assert.Equal(texts["folio.region.addHeader"], add.Label);
        Assert.Equal(texts["folio.region.addFooter"], tags.Offer(scene.Editor, slots, 1, inFooter)?.Label);
        var touch = tags.Offer(scene.Editor, slots, 1, inHeader, PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Touch))!;
        Assert.True(touch.Button.Height >= 40 && touch.FontSize > add.FontSize);
        Assert.Null(tags.Offer(scene.Editor, slots, 1, new Point(page.Content.X + 5, page.Content.Y + 5)));

        scene.Document.Styles.Page.Find(page.StyleName)!.Header.Enabled = true;
        var existing = tags.Offer(scene.Editor, slots, 1, inHeader);
        Assert.True(existing?.Existing);
        Assert.EndsWith("▾", existing!.Label, StringComparison.Ordinal);

        view.HeaderFooterMenu = false;
        try
        {
            Assert.Null(tags.Offer(scene.Editor, slots, 1, inHeader));
        }
        finally
        {
            view.HeaderFooterMenu = true;
        }
    }, CancellationToken.None);
}
