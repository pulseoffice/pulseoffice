using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class Round339SymbolBulletLabelTests
{
    private readonly IListLabeling _labeling = new ServiceCollection().AddDocumentsModel().AddDocumentsLayout().BuildServiceProvider().GetRequiredService<IListLabeling>();

    [Fact]
    public void A_private_use_Symbol_bullet_is_shown_as_a_round_bullet()
    {
        var sheet = new StyleSheet();
        sheet.List.Add(new ListStyle("L", [new ListLevel(NumberFormat.Bullet) { Bullet = "\uF0B7", BulletFont = "Symbol" }, new ListLevel(NumberFormat.Bullet) { Bullet = "o", BulletFont = "Courier New" }]));

        var labels = _labeling.Place(sheet, [new TextParagraph("x") { ListStyleName = "L", Numbered = true }, new TextParagraph("y") { ListStyleName = "L", Numbered = true, BulletLevel = 1 }]);

        Assert.Equal(["•", "o"], labels.Select(label => label!.Label));
    }
}
