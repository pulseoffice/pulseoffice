using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Formatting;

public sealed class ObjectFormatSections(ITextCatalog texts, IFormatFields? fields = null) : IFormatSectionProvider
{
    private readonly IFormatFields _fields = fields ?? new FormatFields(texts);

    public IEnumerable<FormatSection> Sections(IFormatTarget target)
    {
        if (target is IFramedFormatTarget framed) yield return new FormatSection("size", () => Size(framed));
        if (target is IPlacedFormatTarget { Placement.Count: > 0 } placed) yield return new FormatSection("placement", () => Placement(placed));
        if (target is IMediaFormatTarget media) yield return new FormatSection("media", () => Media(media));
        if (target is ILabelledFormatTarget labelled) yield return new FormatSection("properties", () => Labels(labelled), OpenUnderProtection: true);
    }

    private Avalonia.Controls.Control Size(IFramedFormatTarget target)
    {
        var panel = _fields.Section();
        var frame = target.Frame;
        var limits = target.Limits;
        void Set(string field, Func<ObjectFrame, ObjectFrame> change) => target.ChangeFrame(field, change(target.Frame));

        NumberBox? widthBox = null;
        NumberBox? heightBox = null;
        void Follow()
        {
            if (widthBox is not null) widthBox.Value = Math.Round(target.Frame.Width, 2);
            if (heightBox is not null) heightBox.Value = Math.Round(target.Frame.Height, 2);
        }

        panel.Children.Add(_fields.Number("format.size.width", Math.Round(frame.Width, 2), 0.05, limits.MaximumSize, value =>
        {
            Set("width", current => current with { Width = value, Height = current.LockAspect && current.Width > 0 ? Math.Round(current.Height * value / current.Width, 2) : current.Height });
            Follow();
        }, "cm", box => widthBox = box));
        panel.Children.Add(_fields.Number("format.size.height", Math.Round(frame.Height, 2), 0.05, limits.MaximumSize, value =>
        {
            Set("height", current => current with { Height = value, Width = current.LockAspect && current.Height > 0 ? Math.Round(current.Width * value / current.Height, 2) : current.Width });
            Follow();
        }, "cm", box => heightBox = box));
        panel.Children.Add(_fields.Check("format.size.lockAspect", frame.LockAspect, value => Set("lockAspect", current => current with { LockAspect = value })));
        panel.Children.Add(_fields.Number(limits.XKey, Math.Round(frame.X, 2), limits.MinimumPosition, limits.MaximumPosition, value => Set("x", current => current with { X = value }), "cm"));
        panel.Children.Add(_fields.Number(limits.YKey, Math.Round(frame.Y, 2), limits.MinimumPosition, limits.MaximumPosition, value => Set("y", current => current with { Y = value }), "cm"));
        if (frame.Rotation is { } rotation)
            panel.Children.Add(_fields.Number("format.size.rotation", Math.Round(rotation, 1), -360, 360, value => Set("rotation", current => current with { Rotation = value }), "°"));
        return panel;
    }

    private Avalonia.Controls.Control Placement(IPlacedFormatTarget target)
    {
        var panel = _fields.Section();
        foreach (var choice in target.Placement)
            panel.Children.Add(_fields.Choice(choice.LabelKey, choice.OptionKeys, choice.Selected, index => target.ChoosePlacement(choice.Key, index)));
        return panel;
    }

    private Avalonia.Controls.Control Media(IMediaFormatTarget target)
    {
        var panel = _fields.Section();
        var media = target.Media;
        void Set(string field, Func<MediaPlaybackOptions, MediaPlaybackOptions> change) => target.ChangeMedia(field, change(target.Media));
        const double Longest = 86400;
        const double LongestDelay = 3600;
        const int MostSlides = 999;

        if (media.StartKeys.Count > 0)
        {
            panel.Children.Add(_fields.Choice("deck.media.options.start", media.StartKeys, media.Start, index => Set("start", current => current with { Start = index })));
            panel.Children.Add(_fields.Number("deck.media.options.delay", Seconds(media.Delay), 0, LongestDelay, value => Set("delay", current => current with { Delay = Duration(value, LongestDelay) }), "s"));
        }
        panel.Children.Add(_fields.Number("deck.media.options.stopAfterSlides", media.StopAfterSlides, 1, MostSlides, value => Set("stopAfterSlides", current => current with { StopAfterSlides = (int)Math.Round(value) })));
        panel.Children.Add(_fields.Check("deck.media.options.loop", media.Loop, value => Set("loop", current => current with { Loop = value })));
        panel.Children.Add(_fields.Check("deck.media.options.hideWhenStopped", media.HideWhenStopped, value => Set("hideWhenStopped", current => current with { HideWhenStopped = value })));
        panel.Children.Add(_fields.Check("deck.media.options.rewind", media.RewindWhenFinished, value => Set("rewind", current => current with { RewindWhenFinished = value })));
        if (media.ShowsPicture)
            panel.Children.Add(_fields.Check("deck.media.options.fullScreen", media.FullScreen, value => Set("fullScreen", current => current with { FullScreen = value })));
        Avalonia.Controls.Control? volume = null;
        panel.Children.Add(_fields.Check("deck.media.options.mute", media.Muted, value =>
        {
            Set("mute", current => current with { Muted = value });
            if (volume is not null) volume.IsEnabled = !value;
        }));
        volume = _fields.Number("deck.media.options.volume", Math.Round(media.Volume * 100), 0, 100, value => Set("volume", current => current with { Volume = Math.Clamp(value / 100, 0, 1) }), "%");
        volume.IsEnabled = !media.Muted;
        panel.Children.Add(volume);
        panel.Children.Add(_fields.Number("deck.media.options.trimStart", Seconds(media.TrimStart), 0, Longest, value => Set("trimStart", current => current with { TrimStart = Duration(value, Longest) }), "s"));
        panel.Children.Add(_fields.Number("deck.media.options.trimEnd", Seconds(media.TrimEnd), 0, Longest, value => Set("trimEnd", current => current with { TrimEnd = Duration(value, Longest) }), "s"));
        panel.Children.Add(_fields.Number("deck.media.options.fadeIn", Seconds(media.FadeIn), 0, Longest, value => Set("fadeIn", current => current with { FadeIn = Duration(value, Longest) }), "s"));
        panel.Children.Add(_fields.Number("deck.media.options.fadeOut", Seconds(media.FadeOut), 0, Longest, value => Set("fadeOut", current => current with { FadeOut = Duration(value, Longest) }), "s"));
        return panel;
    }

    private Avalonia.Controls.Control Labels(ILabelledFormatTarget target)
    {
        var panel = _fields.Section();
        var labels = target.Labels;
        void Set(string field, Func<ObjectLabels, ObjectLabels> change) => target.ChangeLabels(field, change(target.Labels));

        if (target.HasName) panel.Children.Add(_fields.Text("format.properties.name", labels.Name, value => Set("name", current => current with { Name = Cleaned(value) })));
        panel.Children.Add(_fields.Text("dialog.altText.title", labels.Title, value => Set("title", current => current with { Title = Cleaned(value) })));
        panel.Children.Add(_fields.Text("dialog.altText.description", labels.Description, value => Set("description", current => current with { Description = Cleaned(value) }), multiline: true));
        return panel;
    }

    private static double Seconds(TimeSpan value) => Math.Round(value.TotalSeconds, 2);

    private static TimeSpan Duration(double seconds, double longest) => TimeSpan.FromMilliseconds(Math.Round(Math.Clamp(seconds, 0, longest) * 1000));

    private static string? Cleaned(string value) => value.Trim() is { Length: > 0 } trimmed ? trimmed : null;
}
