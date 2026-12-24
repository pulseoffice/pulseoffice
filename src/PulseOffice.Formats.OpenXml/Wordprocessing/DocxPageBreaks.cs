using DocumentFormat.OpenXml;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public enum DocxBreakPlace
{
    None,
    Before,
    After,
}

public enum DocxPendingBreak
{
    None,
    Page,
    Column,
}

public sealed class DocxPageBreaks
{
    public DocxBreakPlace Place(W.Paragraph paragraph, W.BreakValues kind)
    {
        var content = false;
        var place = DocxBreakPlace.None;
        foreach (var element in paragraph.Descendants())
        {
            if (element is W.Break { Type.Value: var type } && type == kind)
            {
                place = content ? DocxBreakPlace.After : DocxBreakPlace.Before;
                continue;
            }
            if (!Content(element)) continue;
            content = true;
            if (place == DocxBreakPlace.After) place = DocxBreakPlace.None;
        }
        return place == DocxBreakPlace.Before && !content ? DocxBreakPlace.After : place;
    }

    public IReadOnlyList<OpenXmlElement> Split(IEnumerable<OpenXmlElement> elements)
    {
        var result = new List<OpenXmlElement>();
        foreach (var element in elements.ToList())
        {
            if (element is not W.Paragraph paragraph || Parts(paragraph) is not { Count: > 1 } parts)
            {
                result.Add(element);
                continue;
            }
            if (paragraph.Parent is { } parent)
            {
                foreach (var part in parts) parent.InsertBefore(part, paragraph);
                paragraph.Remove();
            }
            result.AddRange(parts);
        }
        return result;
    }

    private List<W.Paragraph>? Parts(W.Paragraph paragraph)
    {
        var children = paragraph.ChildElements.Where(child => child is not W.ParagraphProperties).ToList();
        var cuts = new List<(int Child, int Inner, W.BreakValues Kind)>();
        var depth = 0;
        var seen = false;
        for (var i = 0; i < children.Count; i++)
        {
            if (children[i] is not W.Run run)
            {
                depth = Depth(children[i], depth);
                seen |= children[i].Descendants().Any(Content);
                continue;
            }
            var inner = run.ChildElements.ToList();
            for (var j = 0; j < inner.Count; j++)
            {
                if (inner[j] is W.Break { Type.Value: var type } && depth == 0 && seen
                    && (type == W.BreakValues.Page || type == W.BreakValues.Column) && After(children, i, inner, j))
                {
                    cuts.Add((i, j, type));
                    seen = false;
                    continue;
                }
                depth = Depth(inner[j], depth);
                seen |= Content(inner[j]) || inner[j].Descendants().Any(Content);
            }
        }
        if (cuts.Count == 0) return null;
        var parts = new List<W.Paragraph>();
        var current = Part(paragraph, first: true, null);
        var cut = 0;
        for (var i = 0; i < children.Count; i++)
        {
            if (cut >= cuts.Count || cuts[cut].Child != i)
            {
                current.Append(children[i].CloneNode(true));
                continue;
            }
            var run = (W.Run)children[i];
            var inner = run.ChildElements.ToList();
            var piece = Piece(run);
            for (var j = 0; j < inner.Count; j++)
            {
                if (inner[j] is W.RunProperties) continue;
                if (cut < cuts.Count && cuts[cut].Child == i && cuts[cut].Inner == j)
                {
                    if (piece.ChildElements.Any(child => child is not W.RunProperties)) current.Append(piece);
                    parts.Add(current);
                    current = Part(paragraph, first: false, cuts[cut].Kind);
                    piece = Piece(run);
                    cut++;
                    continue;
                }
                piece.Append(inner[j].CloneNode(true));
            }
            if (piece.ChildElements.Any(child => child is not W.RunProperties)) current.Append(piece);
        }
        parts.Add(current);
        if (paragraph.ParagraphProperties?.SectionProperties is not null)
            foreach (var part in parts.Take(parts.Count - 1)) part.ParagraphProperties?.SectionProperties?.Remove();
        return parts;
    }

    private bool After(List<OpenXmlElement> children, int child, List<OpenXmlElement> inner, int at) =>
        inner.Skip(at + 1).Any(element => Content(element) || element.Descendants().Any(Content))
        || children.Skip(child + 1).Any(element => element.Descendants().Any(Content));

    private int Depth(OpenXmlElement element, int depth)
    {
        foreach (var field in element.Descendants<W.FieldChar>().Prepend(element as W.FieldChar))
        {
            if (field?.FieldCharType?.Value is not { } type) continue;
            if (type == W.FieldCharValues.Begin) depth++;
            else if (type == W.FieldCharValues.End && depth > 0) depth--;
        }
        return depth;
    }

    private W.Run Piece(W.Run run)
    {
        var piece = new W.Run();
        if (run.RunProperties is { } properties) piece.Append(properties.CloneNode(true));
        return piece;
    }

    private W.Paragraph Part(W.Paragraph paragraph, bool first, W.BreakValues? kind)
    {
        var part = new W.Paragraph();
        if (paragraph.ParagraphProperties?.CloneNode(true) is W.ParagraphProperties properties)
        {
            if (!first)
            {
                properties.PageBreakBefore?.Remove();
                if (properties.NumberingProperties is { } numbering)
                    numbering.NumberingId = new W.NumberingId { Val = 0 };
            }
            part.Append(properties);
        }
        if (kind is { } type) part.Append(new W.Run(new W.Break { Type = type }));
        return part;
    }

    private bool Content(OpenXmlElement element) => element switch
    {
        W.Text text => text.Text.Length > 0,
        W.TabChar or W.Drawing or W.EmbeddedObject or W.SymbolChar or W.FieldChar or W.NoBreakHyphen => true,
        W.Break { Type: null } => true,
        _ => false,
    };
}
