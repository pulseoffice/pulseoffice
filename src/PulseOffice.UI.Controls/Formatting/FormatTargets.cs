using Avalonia.Controls;
using PulseOffice.Document.Embedding;

namespace PulseOffice.UI.Controls.Formatting;

public sealed record ObjectFrame(double X, double Y, double Width, double Height, bool LockAspect, double? Rotation);

public sealed record ObjectFrameLimits(string XKey, string YKey, double MinimumPosition, double MaximumPosition, double MaximumSize);

public sealed record ObjectLabels(string? Name, string? Title, string? Description);

public sealed record FormatChoice(string Key, string LabelKey, IReadOnlyList<string> OptionKeys, int Selected);

public sealed record MediaPlaybackOptions
{
    public IReadOnlyList<string> StartKeys { get; init; } = [];

    public int Start { get; init; }

    public TimeSpan Delay { get; init; }

    public bool ShowsPicture { get; init; }

    public int StopAfterSlides { get; init; } = 1;

    public bool Loop { get; init; }

    public bool HideWhenStopped { get; init; }

    public bool RewindWhenFinished { get; init; }

    public bool FullScreen { get; init; }

    public bool Muted { get; init; }

    public double Volume { get; init; } = 1;

    public TimeSpan TrimStart { get; init; }

    public TimeSpan TrimEnd { get; init; }

    public TimeSpan FadeIn { get; init; }

    public TimeSpan FadeOut { get; init; }
}

public interface IFormatTarget
{
    string Identity { get; }

    object State { get; }

    EmbeddedObject? Content { get; }

    void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change);
}

public interface IProtectedFormatTarget : IFormatTarget
{
    bool Protected { get; }

    string ProtectedNoticeKey => "format.protectedObject";
}

public interface IBackdropFormatTarget : IFormatTarget
{
}

public interface IFramedFormatTarget : IFormatTarget
{
    ObjectFrame Frame { get; }

    ObjectFrameLimits Limits { get; }

    void ChangeFrame(string field, ObjectFrame frame);
}

public interface ILabelledFormatTarget : IFormatTarget
{
    bool HasName { get; }

    ObjectLabels Labels { get; }

    void ChangeLabels(string field, ObjectLabels labels);
}

public interface IPlacedFormatTarget : IFormatTarget
{
    IReadOnlyList<FormatChoice> Placement { get; }

    void ChoosePlacement(string key, int index);
}

public interface IMediaFormatTarget : IFormatTarget
{
    MediaPlaybackOptions Media { get; }

    void ChangeMedia(string field, MediaPlaybackOptions options);
}

public interface IFormatTargetSource
{
    IFormatTarget? Current { get; }
}

public interface IObservableFormatTargetSource : IFormatTargetSource
{
    event EventHandler? Changed;
}

public interface IFormatSelection
{
    IFormatTarget? Current { get; }

    bool ReadOnly { get; }

    event EventHandler? Changed;
}

public sealed record FormatSection(string Key, Func<Control> Build, bool OpenUnderProtection = false);

public interface IFormatSectionProvider
{
    IEnumerable<FormatSection> Sections(IFormatTarget target);
}
