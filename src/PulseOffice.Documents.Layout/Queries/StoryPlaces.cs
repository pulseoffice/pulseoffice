using PulseOffice.Documents.Layout.Tree;

namespace PulseOffice.Documents.Layout.Queries;

public sealed record StoryPlace(LineBox Line, IReadOnlyList<ITurnedFrame> Turns)
{
    public bool Contained => Line.Story is StoryKind.Cell or StoryKind.Frame or StoryKind.Footnote;

    public LayoutRect Local(LayoutRect rect)
    {
        foreach (var turn in Turns)
        {
            var (sin, cos) = Math.SinCos(-turn.RotationDegrees * Math.PI / 180);
            var (centerX, centerY) = (turn.Bounds.X + turn.Bounds.Width / 2, turn.Bounds.Y + turn.Bounds.Height / 2);
            var (dx, dy) = (rect.X + rect.Width / 2 - centerX, rect.Y + rect.Height / 2 - centerY);
            rect = rect with { X = centerX + dx * cos - dy * sin - rect.Width / 2, Y = centerY + dx * sin + dy * cos - rect.Height / 2 };
        }
        return rect;
    }
}

public interface IStoryPlaces
{
    StoryPlace? Find(DocumentLayout layout, int page, string paragraphId);

    LayoutRect? Room(DocumentLayout layout, string paragraphId, int? preferredPage = null);
}

public sealed class StoryPlaces : IStoryPlaces
{
    public StoryPlace? Find(DocumentLayout layout, int page, string paragraphId)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (page < 0 || page >= layout.Pages.Count) return null;
        var sheet = layout.Pages[page];
        return sheet.AllLines.FirstOrDefault(line => line.ParagraphId == paragraphId && line.Line.IsFirst) is { } first
            ? new StoryPlace(first, sheet.TurnsOf(line => ReferenceEquals(line, first)))
            : null;
    }

    public LayoutRect? Room(DocumentLayout layout, string paragraphId, int? preferredPage = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var pages = preferredPage is { } preferred && preferred >= 0 && preferred < layout.Pages.Count ? layout.Pages.Skip(preferred).Take(1).Concat(layout.Pages) : layout.Pages;
        foreach (var page in pages)
        {
            if (page.AllLines.FirstOrDefault(line => line.ParagraphId == paragraphId) is not { } line) continue;
            return new LayoutRect(line.ColumnLeft, page.Body.Body.Y, line.ColumnWidth, page.Body.Body.Height);
        }
        return null;
    }
}
