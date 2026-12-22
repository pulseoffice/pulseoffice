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

    public TextParagraph Restyled(TextParagraph paragraph, TextParagraph before, TextParagraph after) =>
        restyle.Restyled(paragraph, before, after);

    private SlideMaster ReplaceLayout(
        SlideMaster master, string layoutId, Func<SlideLayoutTemplate, SlideLayoutTemplate> change) =>
        master with
        {
            Layouts = [.. master.Layouts.Select(layout => string.Equals(layout.Id, layoutId, StringComparison.Ordinal) ? change(layout) with { Stock = false } : layout)],
        };
}
