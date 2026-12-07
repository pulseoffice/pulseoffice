using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class OdpTableNumberFormatTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();

    [Fact]
    public void A_formatted_number_comes_back_as_the_same_number_format_and_text()
    {
        var theme = _themes.Find("Light")!;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = _slides.Create(deck.NextId(), master, SlideLayout.Blank);
        deck.AddExisting(slide);
        var number = new TableCellNumber(0, 0, 1234.5, "#,##0.00 \"€\"", "1.234,50 €");
        slide.Add(new ObjectElement
        {
            Id = "t1",
            Bounds = new DocumentRect(new Twip(500), new Twip(500), new Twip(6000), new Twip(3000)),
            Content = new DataTableObject
            {
                Id = "t1",
                Query = new DataQuerySource { ConnectionId = "", Sql = "" },
                Snapshot = new DataSnapshot { Columns = [new DataColumn("Amount", DataValueKind.Number)], Rows = [[1234.5], [null]] },
                CellNumbers = [number],
            },
        });

        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        var back = new OdpReader(_themes, _masters).Read(buffer).Value!.Slides[0].Elements.OfType<ObjectElement>().Select(o => o.Content).OfType<DataTableObject>().Single();

        Assert.Equal(DataValueKind.Number, back.Snapshot.Columns[0].Kind);
        Assert.Equal(1234.5, back.Snapshot.Rows[0][0]);
        Assert.Equal([number], back.CellNumbers);
    }
}
