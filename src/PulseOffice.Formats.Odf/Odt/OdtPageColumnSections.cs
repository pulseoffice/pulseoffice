using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;

namespace PulseOffice.Formats.Odf.Odt;

internal sealed record OdtPageColumnProjection(TextDocument Document, IReadOnlyDictionary<string, string> Sections);

internal sealed class OdtPageColumnSections
{
    private const string SectionPrefix = "PageColumns";

    public OdtPageColumnProjection Project(TextDocument document)
    {
        var balanced = document.Styles.Page.All.Where(style => style.Columns.Count > 1 && style.Columns.BalancedBeforeSection)
            .ToDictionary(style => style.Name, style => style.Columns, StringComparer.Ordinal);
        var spans = Spans(document.Body.Blocks, document.InitialPageStyle);
        var wrapped = spans.Where(span => balanced.ContainsKey(span.Style) && span.Blocks.Any(block => block is SectionBlock)).ToList();
        if (wrapped.Count == 0) return new OdtPageColumnProjection(document, new Dictionary<string, string>());
        var copy = document.Clone();
        var sections = new Dictionary<string, string>(StringComparer.Ordinal);
        var body = new List<Block>();
        var copied = copy.Body.Blocks;
        var position = 0;
        foreach (var span in spans)
        {
            var blocks = copied.Skip(position).Take(span.Blocks.Count).ToList();
            position += span.Blocks.Count;
            if (!wrapped.Contains(span))
            {
                body.AddRange(blocks);
                continue;
            }
            var run = new List<Block>();
            void Close()
            {
                if (run.Count == 0) return;
                var section = new SectionBlock(copy.NextId("sec"), SectionPrefix + copy.NextId("n"), new BlockContainer(run)) { Columns = balanced[span.Style] };
                sections[section.Id] = span.Style;
                body.Add(section);
                run = [];
            }
            foreach (var block in blocks)
            {
                if (block is SectionBlock)
                {
                    Close();
                    body.Add(block);
                }
                else run.Add(block);
            }
            Close();
        }
        copy.Body.Replace(body);
        foreach (var name in wrapped.Select(span => span.Style).Distinct(StringComparer.Ordinal))
            copy.Styles.Page.Find(name)!.Columns = SectionColumns.Single;
        return new OdtPageColumnProjection(copy, sections);
    }

    private List<(string Style, List<Block> Blocks)> Spans(IReadOnlyList<Block> blocks, string initial)
    {
        var spans = new List<(string Style, List<Block> Blocks)> { (initial, []) };
        foreach (var block in blocks)
        {
            var starts = block switch
            {
                ParagraphBlock paragraph => paragraph.Content.PageStyleName,
                TableBlock table => table.PageStyleName,
                _ => null,
            };
            if (starts is not null && spans[^1].Blocks.Count > 0) spans.Add((starts, []));
            else if (starts is not null) spans[^1] = (starts, spans[^1].Blocks);
            spans[^1].Blocks.Add(block);
        }
        return spans;
    }
}
