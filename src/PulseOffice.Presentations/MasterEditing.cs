using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public sealed class MasterEditing(IPlaceholderRestyle restyle)
{
    public MasterEditing() : this(new PlaceholderRestyle())
    {
    }

    public SlideMaster WithBackground(SlideMaster master, ColorRole background) =>
        master with { Background = background };

    public SlideMaster WithLayoutBackground(SlideMaster master, SlideLayout kind, ColorRole? background) =>
        WithLayoutBackground(master, master.Template(kind).Id, background);

    public SlideMaster WithLayoutBackground(SlideMaster master, string layoutId, ColorRole? background) =>
        ReplaceLayout(master, layoutId, template => template with { Background = background });

    public SlideMaster WithPlaceholderBounds(
        SlideMaster master, SlideLayout kind, PlaceholderRole role, DocumentRect bounds) =>
        WithPlaceholderBounds(master, master.Template(kind).Id, role, bounds);

    public SlideMaster WithPlaceholderBounds(
        SlideMaster master, string layoutId, PlaceholderRole role, DocumentRect bounds) =>
        ReplaceLayout(master, layoutId, template => template with
        {
            Placeholders = [.. template.Placeholders.Select(p => p.Role == role ? p with { Bounds = bounds } : p)],
        });

    public SlideMaster WithPlaceholderBoundsAt(SlideMaster master, string layoutId, int index, DocumentRect bounds) =>
        ReplaceLayout(master, layoutId, template => template with
        {
            Placeholders = [.. template.Placeholders.Select((p, at) => at == index ? p with { Bounds = bounds } : p)],
        });

    public SlideMaster WithName(SlideMaster master, string name) =>
        string.IsNullOrWhiteSpace(name) ? master : master with { Name = name.Trim() };

    public SlideMaster WithPlaceholderSeed(
        SlideMaster master, SlideLayout kind, PlaceholderRole role, TextParagraph seed) =>
        ReplaceLayout(master, master.Template(kind).Id, template => template with
        {
            Placeholders = [.. template.Placeholders.Select(p => p.Role == role ? p with { Seed = seed } : p)],
        });

    public SlideMaster WithPlaceholderSeedAt(SlideMaster master, string layoutId, int index, TextParagraph seed) =>
        ReplaceLayout(master, layoutId, template => template with
        {
            Placeholders = [.. template.Placeholders.Select((p, at) => at == index ? p with { Seed = seed } : p)],
        });

    public PlaceholderTemplate NewPlaceholder(SlideMaster master, PlaceholderRole role, SlideSize size)
    {
        ArgumentNullException.ThrowIfNull(master);
        var model = master.Layouts.SelectMany(layout => layout.Placeholders).FirstOrDefault(placeholder => placeholder.Role == role && !placeholder.IsChrome)
            ?? master.Template(SlideLayout.TitleAndContent).Placeholders.FirstOrDefault(placeholder => placeholder.Role == PlaceholderRole.Body);
        var seed = model?.Seed ?? new TextParagraph(string.Empty) { FontSize = 20 };
        if (role == PlaceholderRole.Picture) seed = seed with { Bullet = false };
        var width = new Twip(size.Width.Value * 2 / 5);
        var height = new Twip(role is PlaceholderRole.Title or PlaceholderRole.Subtitle ? size.Height.Value / 6 : size.Height.Value * 2 / 5);
        var bounds = new DocumentRect(new Twip((size.Width.Value - width.Value) / 2), new Twip((size.Height.Value - height.Value) / 2), width, height);
        return new PlaceholderTemplate(role, bounds, seed) { Frame = model?.Frame ?? TextFrame.Default };
    }

    public SlideMaster WithPlaceholderAdded(SlideMaster master, string layoutId, PlaceholderTemplate placeholder) =>
        ReplaceLayout(master, layoutId, template => template with { Placeholders = [.. template.Placeholders, placeholder] });

    public SlideMaster WithPlaceholderRemovedAt(SlideMaster master, string layoutId, int index) =>
        ReplaceLayout(master, layoutId, template => template with { Placeholders = [.. template.Placeholders.Where((_, at) => at != index)] });

    public SlideMaster WithHideMasterObjects(SlideMaster master, string layoutId, bool hide) =>
        ReplaceLayout(master, layoutId, template => template with { HideMasterObjects = hide });

    public SlideMaster WithLayoutObjects(SlideMaster master, string layoutId, IReadOnlyList<SlideElement> objects) =>
        ReplaceLayout(master, layoutId, template => template with { Objects = objects });

    public SlideMaster WithObjects(SlideMaster master, IReadOnlyList<SlideElement> objects) =>
        master with { Objects = objects };

    public TextParagraph Restyled(TextParagraph paragraph, TextParagraph before, TextParagraph after) =>
        restyle.Restyled(paragraph, before, after);

    private SlideMaster ReplaceLayout(
        SlideMaster master, string layoutId, Func<SlideLayoutTemplate, SlideLayoutTemplate> change) =>
        master with
        {
            Layouts = [.. master.Layouts.Select(layout => string.Equals(layout.Id, layoutId, StringComparison.Ordinal) ? change(layout) with { Stock = false } : layout)],
        };
}
