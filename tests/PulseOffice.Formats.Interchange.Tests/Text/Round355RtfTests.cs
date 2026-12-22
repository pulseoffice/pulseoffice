using System.Text;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Interchange.Tests.Text;

public sealed class Round355RtfTests
{
    private const string Png = "89504e470d0a1a0a0000000d4948445200000001000000010802000000907753de0000000c49444154789c63f8cfc0000003010100c9fe92ef0000000049454e44ae426082";

    private readonly TextInterchange _interchange = new();

    private TextDocument Read(string rtf) => TextInterchange.Read(Encoding.ASCII.GetBytes(rtf), _interchange.RtfReader);

    private static ParagraphBlock First(TextDocument document, string text) =>
        document.Body.Blocks.OfType<ParagraphBlock>().First(block => block.Text.StartsWith(text, StringComparison.Ordinal));

    [Fact]
    public void A_right_tab_with_a_dot_leader_is_read()
    {
        var document = Read(@"{\rtf1\ansi{\fonttbl{\f0 Serif;}}\pard\tldot\tqr\tx9921\li283 Uno\tab 3\par}");

        var stop = Assert.Single(First(document, "Uno").Content.TabStops!);
        Assert.Equal(new TabStop(9921 / 20.0) { Alignment = TabAlignment.Right, Leader = TabLeader.Dots }, stop);
    }

    [Fact]
    public void Tab_stops_are_written_and_read_back()
    {
        var document = Read(@"{\rtf1\ansi{\fonttbl{\f0 Serif;}}\pard\tqc\tlhyph\tx2880 Due\tab x\par}");

        var again = TextInterchange.Read(TextInterchange.Bytes(document, _interchange.RtfWriter), _interchange.RtfReader);

        Assert.Equal(First(document, "Due").Content.TabStops, First(again, "Due").Content.TabStops);
    }

    [Fact]
    public void A_style_without_a_counterpart_keeps_its_stylesheet_font()
    {
        var document = Read(@"{\rtf1\ansi{\fonttbl{\f0 Serif;}{\f2 Liberation Sans;}}{\stylesheet{\s0 Normal;}{\s104\f2\fs32\b Odd Heading;}}\pard\plain\s104\fs32\b Sommario\par}");

        Assert.Contains(First(document, "Sommario").Content.Runs, run => run.Font == "Liberation Sans");
    }

    [Fact]
    public void A_shape_picture_with_square_wrap_becomes_a_floating_object()
    {
        var document = Read(@"{\rtf1\ansi\pard Testo{\shp{\*\shpinst\shpleft1134\shptop0\shpright3402\shpbottom1701\shpbxcolumn\shpbypara\shpwr2{\sp{\sn pib}{\sv {\pict\pngblip\picw1\pich1 " + Png + @"}}}}}\par}");

        var item = Assert.Single(document.Objects.All);
        Assert.IsType<ParagraphAnchor>(item.Anchor);
        Assert.Equal(WrapMode.Parallel, item.Wrap);
    }
}
