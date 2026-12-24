namespace PulseOffice.Presentations.UI.Scripting;

public interface IDeckOverviewDescription
{
    List<Dictionary<string, object?>> Animations(Slide slide, List<SlideElement> shapes);

    List<Dictionary<string, object?>> Masters(Presentation deck);

    Dictionary<string, object?> ShowSettings(Presentation deck);
}

public sealed class DeckOverviewDescription(PulseOffice.Exchange.Description.IContentDescriber describer) : IDeckOverviewDescription
{
    public List<Dictionary<string, object?>> Animations(Slide slide, List<SlideElement> shapes)
    {
        return [.. slide.Animations.Select((effect, index) => new Dictionary<string, object?>
        {
            ["number"] = index + 1,
            ["id"] = effect.Id,
            ["shape"] = shapes.FindIndex(element => element.Id == effect.TargetId) + 1,
            ["paragraph"] = effect.Paragraph is { } paragraph ? paragraph + 1 : null,
            ["category"] = effect.Category.ToString(),
            ["preset"] = effect.Preset,
            ["subtype"] = effect.Subtype,
            ["trigger"] = effect.Trigger.ToString(),
            ["triggerShape"] = effect.TriggerShapeId is { } trigger ? shapes.FindIndex(element => element.Id == trigger) + 1 : null,
            ["delayMs"] = effect.DelayMs,
            ["durationMs"] = effect.DurationMs,
            ["repeat"] = effect.Repeat,
            ["repeatUntil"] = effect.RepeatUntil.ToString(),
            ["rewind"] = effect.Rewind,
            ["motionPath"] = effect.MotionPath,
            ["sound"] = effect.SoundPath,
            ["nativeFormat"] = effect.CurrentNative?.Format,
        })];
    }

    public List<Dictionary<string, object?>> Masters(Presentation deck) => deck.Masters.Select(master => new Dictionary<string, object?>
    {
        ["id"] = master.Id,
        ["name"] = master.Name,
        ["theme"] = master.Theme.Name,
        ["objects"] = master.Objects.Count,
        ["layouts"] = master.Layouts.Select(layout => new Dictionary<string, object?>
        {
            ["id"] = layout.Id,
            ["name"] = layout.Name,
            ["kind"] = layout.Kind.ToString(),
            ["placeholders"] = layout.Placeholders.Select(placeholder => new Dictionary<string, object?>
            {
                ["role"] = placeholder.Role.ToString(),
                ["xCm"] = describer.Centimeters(placeholder.Bounds.Left),
                ["yCm"] = describer.Centimeters(placeholder.Bounds.Top),
                ["widthCm"] = describer.Centimeters(placeholder.Bounds.Width),
                ["heightCm"] = describer.Centimeters(placeholder.Bounds.Height),
            }).ToList(),
        }).ToList(),
    }).ToList();

    public Dictionary<string, object?> ShowSettings(Presentation deck)
    {
        var setup = deck.Setup;
        var footer = deck.HeaderFooter;
        return new Dictionary<string, object?>
        {
            ["kind"] = setup.Kind.ToString(),
            ["loop"] = setup.Loops,
            ["fromSlide"] = setup.FromSlide,
            ["toSlide"] = setup.ToSlide,
            ["customShow"] = setup.CustomShowName,
            ["advance"] = setup.Advance.ToString(),
            ["withoutAnimation"] = setup.WithoutAnimation,
            ["penColor"] = setup.PenColor,
            ["firstSlideNumber"] = deck.FirstSlideNumber,
            ["slideWidthCm"] = describer.Centimeters(deck.Size.Width),
            ["slideHeightCm"] = describer.Centimeters(deck.Size.Height),
            ["customShows"] = deck.CustomShows.Select(show => new Dictionary<string, object?>
            {
                ["name"] = show.Name,
                ["slides"] = show.SlideIds.Select(id => deck.Slides.ToList().FindIndex(slide => slide.Id == id) + 1).ToList(),
            }).ToList(),
            ["headerFooter"] = new Dictionary<string, object?>
            {
                ["showDate"] = footer.ShowDate,
                ["dateIsFixed"] = footer.DateIsFixed,
                ["fixedDate"] = footer.FixedDate,
                ["showFooter"] = footer.ShowFooter,
                ["footerText"] = footer.FooterText,
                ["showSlideNumber"] = footer.ShowSlideNumber,
                ["showOnTitleSlide"] = footer.ShowOnTitleSlide,
            },
        };
    }
}
