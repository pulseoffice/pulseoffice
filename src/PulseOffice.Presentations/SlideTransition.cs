namespace PulseOffice.Presentations;

public enum TransitionKind
{
    None,
    Fade,
    Push,
    Wipe,
    Split,
    Reveal,
    Cover,
    Uncover,
    Cut,
    Dissolve,
    Morph,
    Zoom,
    RandomBars,
    Circle,
    Diamond,
    Plus,
    Flash,
    Strips,
    FallOver,
    Drape,
    Curtains,
    Wind,
    Prestige,
    Fracture,
    Crush,
    PeelOff,
    PageCurlDouble,
    PageCurlSingle,
    Airplane,
    Origami,
    Checkerboard,
    Blinds,
    Clock,
    Wedge,
    Wheel,
    Ripple,
    Honeycomb,
    Glitter,
    Vortex,
    Shred,
    Switch,
    Flip,
    Gallery,
    Cube,
    Doors,
    Box,
    Comb,
    Newsflash,
    Warp,
    Random,
    Pan,
    FerrisWheel,
    Conveyor,
    Rotate,
    Window,
    Orbit,
    FlyThrough,
}

public enum TransitionDirection
{
    None,
    Left,
    Right,
    Up,
    Down,
    LeftDown,
    LeftUp,
    RightDown,
    RightUp,
    In,
    Out,
    Horizontal,
    Vertical,
    Clockwise,
    CounterClockwise,
    HorizontalIn,
    HorizontalOut,
    VerticalIn,
    VerticalOut,
    Center,
}

public enum AdvanceMode
{
    OnClick,
    AfterTime,
    OnClickOrAfterTime,
    TriggerOnly,
}

public sealed record SlideTransition
{
    public static readonly SlideTransition None = new();

    public TransitionKind Kind { get; init; } = TransitionKind.None;

    public TransitionDirection Direction { get; init; } = TransitionDirection.None;

    public int DurationMs { get; init; } = 500;

    public AdvanceMode Advance { get; init; } = AdvanceMode.OnClick;

    public int AdvanceAfterMs { get; init; }

    public string? SoundPath { get; init; }

    public bool LoopSoundUntilNext { get; init; }

    public bool StopPreviousSound { get; init; }

    public bool SoundPlaysToEnd { get; init; } = true;

    public NativeTransition? Native { get; init; }

    public NativeTransition? CurrentNative => Native is { } native && native.Describes(this) ? native : null;

    public bool AdvancesAfterTime => Advance is AdvanceMode.AfterTime or AdvanceMode.OnClickOrAfterTime;

    public bool AdvancesOnClick => Advance is AdvanceMode.OnClick or AdvanceMode.OnClickOrAfterTime;

    public SlideTransition WithRehearsedTime(int milliseconds) => this with
    {
        Advance = AdvancesOnClick ? AdvanceMode.OnClickOrAfterTime : AdvanceMode.AfterTime,
        AdvanceAfterMs = milliseconds,
    };

    public bool IsNone => Kind == TransitionKind.None;

    public bool IsEmpty => IsNone && Advance == AdvanceMode.OnClick && string.IsNullOrEmpty(SoundPath) && !StopPreviousSound;
}

public sealed record NativeTransition(string Format, string Payload, TransitionKind Kind, TransitionDirection Direction)
{
    public const string Odf = "odf";

    public const string Ooxml = "ooxml";

    public bool Describes(SlideTransition transition) => transition.Kind == Kind && transition.Direction == Direction;
}

public sealed record SmilTransition(string Type, string Subtype, bool Reverse)
{
    public const string Black = "#000000";

    public string? FadeColor { get; init; }

    public bool PassesThroughColor => Subtype.Contains("Color", StringComparison.OrdinalIgnoreCase);
}
