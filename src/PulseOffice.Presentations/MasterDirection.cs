using PulseOffice.Text.Rich.Bidi;

namespace PulseOffice.Presentations;

public interface IMasterDirection
{
    bool IsRightToLeft(SlideMaster master);

    SlideMaster RightToLeft(SlideMaster master, SlideSize size);

    SlideLayoutTemplate RightToLeft(SlideLayoutTemplate layout);
}

public sealed class MasterDirection(ISlideChromePlaces places) : IMasterDirection
{
    public MasterDirection() : this(new SlideChromePlaces())
    {
    }

    public bool IsRightToLeft(SlideMaster master)
    {
        ArgumentNullException.ThrowIfNull(master);
        var seeds = master.Layouts.SelectMany(layout => layout.Placeholders).Where(placeholder => !placeholder.IsChrome).Select(placeholder => placeholder.Seed).ToList();
        return seeds.Count > 0 && seeds.All(seed => seed.Direction == TextDirection.RightToLeft);
    }

    public SlideMaster RightToLeft(SlideMaster master, SlideSize size)
    {
        ArgumentNullException.ThrowIfNull(master);
        return master with { Layouts = [.. master.Layouts.Select(RightToLeft)], Chrome = places.Mirrored(master, size) };
    }

    public SlideLayoutTemplate RightToLeft(SlideLayoutTemplate layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return layout with
        {
            Placeholders = [.. layout.Placeholders.Select(placeholder => placeholder with { Seed = placeholder.Seed with { Direction = TextDirection.RightToLeft } })],
        };
    }
}
