using PulseOffice.Foundation.Review;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Review;

namespace PulseOffice.Presentations.UI;

public sealed class DeckReviewSource : IReviewSource
{
    private readonly IActiveDeckContext _context;
    private readonly IAuthorPalette _palette;
    private readonly ITextCatalog _texts;
    private readonly PulseOffice.Foundation.Identity.IUserIdentity _identity;

    public DeckReviewSource(IActiveDeckContext context, IAuthorPalette palette, ITextCatalog texts, PulseOffice.Foundation.Identity.IUserIdentity identity)
    {
        _identity = identity;
        _context = context;
        _palette = palette;
        _texts = texts;
        context.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Changed;

    public ReviewAbilities Abilities => _context.Target is null ? ReviewAbilities.None : new ReviewAbilities(false, true, true, true) { Edit = true };

    public IReadOnlyList<ReviewItem> Changes => [];

    public IReadOnlyList<string> People => _context.Target is { } target
        ? [.. target.Deck.Slides.SelectMany(Threaded).Select(entry => entry.Comment.Author).Append(_identity.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.Ordinal)]
        : [];

    public IReadOnlyList<ReviewItem> Comments
    {
        get
        {
            if (_context.Target is not { } target) return [];
            var all = target.Deck.Slides.SelectMany((slide, index) => Threaded(slide).Select(entry => (Index: index, entry.Comment, entry.Depth))).ToList();
            var colors = _palette.For(all.Select(item => item.Comment.Author));
            return [.. all.Select(item => new ReviewItem(item.Comment.Id, ReviewItemKind.Comment, item.Comment.Author, item.Comment.CreatedAt, item.Comment.Text, colors[item.Comment.Author])
            {
                Place = _texts.Format("deck.review.slide", item.Index + 1),
                Depth = item.Depth,
                Resolved = item.Comment.Resolved,
            })];
        }
    }

    private static IEnumerable<(SlideComment Comment, int Depth)> Threaded(Slide slide)
    {
        var roots = slide.Comments.Where(comment => RootOf(slide, comment) == comment.Id);
        foreach (var root in roots)
        {
            yield return (root, 0);
            foreach (var reply in slide.Comments.Where(comment => comment.Id != root.Id && RootOf(slide, comment) == root.Id))
                yield return (reply, 1);
        }
    }

    private static string RootOf(Slide slide, SlideComment comment)
    {
        var current = comment;
        var seen = new HashSet<string>(StringComparer.Ordinal) { current.Id };
        while (current.ParentId is { } parent && slide.Comments.FirstOrDefault(candidate => candidate.Id == parent) is { } up && seen.Add(up.Id))
            current = up;
        return current.Id;
    }

    private (Slide Slide, SlideComment Comment)? Find(string id)
    {
        foreach (var slide in _context.Target?.Deck.Slides ?? [])
            if (slide.Comments.FirstOrDefault(comment => comment.Id == id) is { } comment) return (slide, comment);
        return null;
    }

    public string? Current => _context.Target is { } target && target.CurrentSlide() is { } slide ? slide.Comments.FirstOrDefault()?.Id : null;

    public void Go(string id)
    {
        if (_context.Target is not { } target) return;
        for (var index = 0; index < target.Deck.Slides.Count; index++)
        {
            if (target.Deck.Slides[index].Comments.Any(comment => comment.Id == id)) target.GoToSlide(index);
        }
    }

    public void Accept(IReadOnlyList<string> ids)
    {
    }

    public void Reject(IReadOnlyList<string> ids)
    {
    }

    public void Reply(string id, string text)
    {
        if (_context.Target is not { } target || text.Trim().Length == 0 || Find(id) is not { } found) return;
        var root = RootOf(found.Slide, found.Comment);
        var anchor = found.Slide.Comments.First(comment => comment.Id == root);
        target.Actions.AddComment(found.Slide, new SlideComment
        {
            Id = Guid.NewGuid().ToString("N"),
            Author = _identity.Name,
            Text = text.Trim(),
            X = anchor.X,
            Y = anchor.Y,
            ParentId = root,
        });
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Edit(string id, string text)
    {
        if (_context.Target is not { } target) return;
        foreach (var slide in target.Deck.Slides)
        {
            if (slide.Comments.FirstOrDefault(comment => comment.Id == id) is not { } comment) continue;
            target.Actions.EditComment(slide, comment, text);
            Changed?.Invoke(this, EventArgs.Empty);
            return;
        }
    }

    public void ToggleResolved(IReadOnlyList<string> ids)
    {
        if (_context.Target is not { } target) return;
        var roots = ids.Select(Find).OfType<(Slide Slide, SlideComment Comment)>()
            .Select(found => (found.Slide, Root: RootOf(found.Slide, found.Comment))).Distinct().ToList();
        if (roots.Count == 0) return;
        var resolved = !roots.All(root => root.Slide.Comments.First(comment => comment.Id == root.Root).Resolved);
        var threads = roots.SelectMany(root => root.Slide.Comments.Where(comment => RootOf(root.Slide, comment) == root.Root).Select(comment => (root.Slide, comment))).ToList();
        target.Actions.ResolveComments(threads, resolved);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Delete(IReadOnlyList<string> ids)
    {
        if (_context.Target is not { } target) return;
        var wanted = ids.ToHashSet(StringComparer.Ordinal);
        var removed = target.Deck.Slides.SelectMany(slide => slide.Comments.Where(comment => wanted.Contains(comment.Id) || wanted.Contains(RootOf(slide, comment))).Select(comment => (slide, comment))).ToList();
        target.Actions.RemoveComments(removed);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
