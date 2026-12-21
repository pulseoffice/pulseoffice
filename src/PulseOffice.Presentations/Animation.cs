namespace PulseOffice.Presentations;

public enum AnimationCategory
{
    Entrance,
    Emphasis,
    Exit,
    MotionPath,
    Media,
}

public enum AnimationRepeatEnd
{
    Count,
    NextClick,
    EndOfSlide,
}

public enum AnimationTrigger
{
    OnClick,
    WithPrevious,
    AfterPrevious,
}

public sealed record AnimationEffect
{
    public const int LongestTimingMs = 3_600_000;

    public required string Id { get; init; }

    public required string TargetId { get; init; }

    public int? Paragraph { get; init; }

    public AnimationCategory Category { get; init; } = AnimationCategory.Entrance;

    public string Preset { get; init; } = "fade";

    public AnimationTrigger Trigger { get; init; } = AnimationTrigger.OnClick;

    public int DelayMs { get; init; }

    public int DurationMs { get; init; } = 500;

    public int Repeat { get; init; } = 1;

    public AnimationRepeatEnd RepeatUntil { get; init; } = AnimationRepeatEnd.Count;

    public bool RepeatsIndefinitely => RepeatUntil != AnimationRepeatEnd.Count;

    public string? MotionPath { get; init; }

    public string? SoundPath { get; init; }

    public string? Subtype { get; init; }

    public string? TriggerShapeId { get; init; }

    public bool Rewind { get; init; }

    public TextIterationUnit? TextBy { get; init; }

    public bool IsTriggered => !string.IsNullOrEmpty(TriggerShapeId);

    public bool PlaysForUnknownTime => Category == AnimationCategory.Media && Preset == MediaPresets.Play && DurationMs <= 1;

    public NativeAnimation? Native { get; init; }

    public NativeAnimation? CurrentNative => Native is { } native && native.Describes(this) ? native : null;
}

public sealed record NativeAnimation(string Format, string Xml, AnimationCategory Category, string Preset, string? Subtype, int DurationMs, int Repeat, string? MotionPath, AnimationBehaviours? Behaviours = null, AnimationRepeatEnd RepeatUntil = AnimationRepeatEnd.Count)
{
    public const string Odf = "odf";

    public const string Ooxml = "ooxml";

    public bool Describes(AnimationEffect effect) =>
        effect.Category == Category && effect.Preset == Preset && effect.Subtype == Subtype
        && effect.DurationMs == DurationMs && effect.Repeat == Repeat && effect.RepeatUntil == RepeatUntil && effect.MotionPath == MotionPath
        && effect.TextBy is null;
}

public sealed record InteractiveAction
{
    public required string TargetId { get; init; }

    public InteractionKind Kind { get; init; } = InteractionKind.None;

    public string? Reference { get; init; }

    public string? SoundPath { get; init; }

    public string? Tip { get; init; }
}

public enum InteractionKind
{
    None,
    NextSlide,
    PreviousSlide,
    FirstSlide,
    LastSlide,
    GoToSlide,
    Hyperlink,
    RunMacro,
    PlaySound,
    StopShow,
}
