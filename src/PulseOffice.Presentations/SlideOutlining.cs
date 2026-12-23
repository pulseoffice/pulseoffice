using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public sealed record OutlineSlide(string Title, IReadOnlyList<TextParagraph> Body, bool TakesLayoutLists = false);

public interface ISlideOutlining
{
    OutlineSlide? Summary(IEnumerable<Slide> slides);

    IReadOnlyList<OutlineSlide> Expand(Slide slide);
}

public sealed class SlideOutlining : ISlideOutlining
{
    public OutlineSlide? Summary(IEnumerable<Slide> slides)
    {
        ArgumentNullException.ThrowIfNull(slides);
        var titles = slides
            .Where(slide => !slide.Hidden)
            .Select(slide => slide.Placeholder(PlaceholderRole.Title)?.Text.PlainText.Trim())
            .Where(title => !string.IsNullOrEmpty(title))
            .Select(title => new TextParagraph(title!) { Bullet = true })
            .ToList();

        return titles.Count == 0 ? null : new OutlineSlide(string.Empty, titles);
    }

    public IReadOnlyList<OutlineSlide> Expand(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        if (slide.Placeholder(PlaceholderRole.Body) is not { } body) return [];

        var result = new List<OutlineSlide>();
        string? title = null;
        var children = new List<TextParagraph>();

        foreach (var paragraph in body.Text.Paragraphs.Where(p => p.Text.Trim().Length > 0))
        {
            if (paragraph.BulletLevel == 0)
            {
                Flush();
                title = paragraph.Text.Trim();
            }
            else if (title is not null)
            {
                children.Add(paragraph with { BulletLevel = paragraph.BulletLevel - 1 });
            }
        }

        Flush();
        return result;

        void Flush()
        {
            if (title is not null) result.Add(new OutlineSlide(title, [.. children]));
            children.Clear();
        }
    }
}

public sealed record AlbumPage(IReadOnlyList<PulseOffice.Foundation.Units.DocumentRect> Frames);

public interface IPhotoAlbum
{
    IReadOnlyList<AlbumPage> Pages(SlideSize size, IReadOnlyList<double> aspects, int perSlide);

    PulseOffice.Foundation.Units.DocumentRect Area(SlideSize size, SlideLayoutTemplate? layout);

    IReadOnlyList<AlbumPage> Pages(PulseOffice.Foundation.Units.DocumentRect area, IReadOnlyList<double> aspects, int perSlide);
}

public sealed class PhotoAlbum : IPhotoAlbum
{
    public IReadOnlyList<AlbumPage> Pages(SlideSize size, IReadOnlyList<double> aspects, int perSlide)
    {
        var top = PulseOffice.Foundation.Units.Twip.FromCentimeters(2.2);
        return Pages(new PulseOffice.Foundation.Units.DocumentRect(PulseOffice.Foundation.Units.Twip.Zero, top, size.Width, new(Math.Max(1, size.Height.Value - top.Value))), aspects, perSlide);
    }

    public PulseOffice.Foundation.Units.DocumentRect Area(SlideSize size, SlideLayoutTemplate? layout)
    {
        var title = layout?.Placeholders.FirstOrDefault(placeholder => placeholder.Role == PulseOffice.Text.Rich.PlaceholderRole.Title);
        var top = title is null ? 0 : Math.Clamp(title.Bounds.Top.Value + title.Bounds.Height.Value, 0, size.Height.Value / 2);
        return new PulseOffice.Foundation.Units.DocumentRect(PulseOffice.Foundation.Units.Twip.Zero, new(top), size.Width, new(Math.Max(1, size.Height.Value - top)));
    }

    public IReadOnlyList<AlbumPage> Pages(PulseOffice.Foundation.Units.DocumentRect area, IReadOnlyList<double> aspects, int perSlide)
    {
        ArgumentNullException.ThrowIfNull(aspects);
        var photos = aspects.Count;
        perSlide = Math.Clamp(perSlide, 1, 4);
        var columns = perSlide == 1 ? 1 : 2;
        var rows = (perSlide + columns - 1) / columns;
        var margin = PulseOffice.Foundation.Units.Twip.FromCentimeters(1).Value;
        var top = area.Top.Value;
        var left = area.Left.Value;
        var cellWidth = Math.Max(1, (area.Width.Value - margin * (columns + 1)) / columns);
        var cellHeight = Math.Max(1, (area.Height.Value - margin * (rows + 1)) / rows);

        var pages = new List<AlbumPage>();
        for (var start = 0; start < photos; start += perSlide)
        {
            var frames = new List<PulseOffice.Foundation.Units.DocumentRect>();
            for (var slot = 0; slot < perSlide && start + slot < photos; slot++)
            {
                var column = slot % columns;
                var row = slot / columns;
                var aspect = aspects[start + slot] > 0 ? aspects[start + slot] : (double)cellWidth / cellHeight;
                var width = Math.Max(1, (int)Math.Min(cellWidth, Math.Round(cellHeight * aspect)));
                var height = Math.Max(1, (int)Math.Min(cellHeight, Math.Round(cellWidth / aspect)));
                frames.Add(new PulseOffice.Foundation.Units.DocumentRect(
                    new(left + margin + column * (cellWidth + margin) + (cellWidth - width) / 2),
                    new(top + margin + row * (cellHeight + margin) + (cellHeight - height) / 2),
                    new(width), new(height)));
            }
            pages.Add(new AlbumPage(frames));
        }
        return pages;
    }
}
