using PulseOffice.Documents.Fields;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round359ReferencePreviewTests
{
    private readonly Fixture _f = new();

    private sealed class ChapterLabels(string first, string second) : IFieldLayoutFacts
    {
        public string? PageOf(string paragraphId) => "1";

        public string? NoteCitation(string noteId) => null;

        public string? ListLabel(string paragraphId) => paragraphId == first ? "2" : paragraphId == second ? "2.1" : null;

        public int? PageCount => 1;
    }

    [Theory]
    [InlineData(ReferenceFormats.NumberNoContext, "1")]
    [InlineData(ReferenceFormats.NumberFullContext, "2.1")]
    [InlineData(ReferenceFormats.Chapter, "2")]
    [InlineData(ReferenceFormats.Text, "Disposizioni")]
    public void The_reference_preview_shows_what_the_field_will_show(string format, string expected)
    {
        _f.Type("Articolo", "Disposizioni", "fine");
        _f.Paragraph(0).Content = _f.Paragraph(0).Content with { OutlineLevel = 1 };
        _f.Paragraph(1).Content = _f.Paragraph(1).Content with { OutlineLevel = 2 };
        var request = new FieldUpdate(new ChapterLabels(_f.Paragraph(0).Id, _f.Paragraph(1).Id), new DateTime(2026, 12, 22));

        Assert.Equal(expected, _f.FieldUpdater.PreviewReference(_f.Document, _f.Paragraph(1), format, request, _f.At(2, 0)));
    }
}
