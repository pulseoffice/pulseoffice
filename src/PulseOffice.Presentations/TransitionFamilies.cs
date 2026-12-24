namespace PulseOffice.Presentations;

public sealed record TransitionForm(TransitionDirection Direction, string Ooxml, string Smil)
{
    public string Element => Ooxml.Split(' ')[0];

    public IReadOnlyList<(string Name, string Value)> Attributes =>
        [.. Ooxml.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1)
            .Select(pair => pair.Split('=', 2))
            .Select(parts => (parts[0], parts.Length > 1 ? parts[1] : string.Empty))];
}

public sealed record TransitionFamily(TransitionKind Kind, TransitionGroup Group, IReadOnlyList<TransitionForm> Forms)
{
    public IReadOnlyList<TransitionDirection> Directions =>
        [.. Forms.Select(form => form.Direction).Where(direction => direction != TransitionDirection.None).Distinct()];

    public TransitionForm Form(TransitionDirection direction) =>
        Forms.FirstOrDefault(form => form.Direction == direction) ?? Forms[0];

    public string Token => Kind.ToString().ToLowerInvariant();
}

public interface ITransitionFamilies
{
    IReadOnlyList<TransitionFamily> All { get; }

    TransitionFamily? Find(TransitionKind kind);
}

public sealed class TransitionFamilies : ITransitionFamilies
{
    private const string Fade = "p:fade";

    public IReadOnlyList<TransitionFamily> All { get; } =
    [
        new(TransitionKind.None, TransitionGroup.Subtle, [new(TransitionDirection.None, string.Empty, "fade crossfade")]),
        new(TransitionKind.Morph, TransitionGroup.Subtle, [new(TransitionDirection.None, "p159:morph option=byObject", "fade crossfade")]),
        new(TransitionKind.Fade, TransitionGroup.Subtle, [new(TransitionDirection.None, Fade, "fade crossfade")]),
        new(TransitionKind.Push, TransitionGroup.Subtle, Sliding("p:push", "pushWipe", reverse: false)),
        new(TransitionKind.Wipe, TransitionGroup.Subtle,
        [
            new(TransitionDirection.Left, "p:wipe dir=l", "barWipe leftToRight reverse"),
            new(TransitionDirection.Right, "p:wipe dir=r", "barWipe leftToRight"),
            new(TransitionDirection.Up, "p:wipe dir=u", "barWipe topToBottom reverse"),
            new(TransitionDirection.Down, "p:wipe dir=d", "barWipe topToBottom"),
            new(TransitionDirection.Left, "p:wipe dir=l", "barWipe rightToLeft"),
            new(TransitionDirection.Up, "p:wipe dir=u", "barWipe bottomToTop"),
        ]),
        new(TransitionKind.Split, TransitionGroup.Subtle,
        [
            new(TransitionDirection.VerticalOut, "p:split orient=vert dir=out", "barnDoorWipe vertical"),
            new(TransitionDirection.VerticalIn, "p:split orient=vert dir=in", "barnDoorWipe vertical reverse"),
            new(TransitionDirection.HorizontalOut, "p:split orient=horz dir=out", "barnDoorWipe horizontal"),
            new(TransitionDirection.HorizontalIn, "p:split orient=horz dir=in", "barnDoorWipe horizontal reverse"),
        ]),
        new(TransitionKind.Reveal, TransitionGroup.Subtle,
        [
            new(TransitionDirection.Right, "p14:reveal dir=r", "fade fadeOverColor"),
            new(TransitionDirection.Left, "p14:reveal dir=l", "fade fadeOverColor reverse"),
        ]),
        new(TransitionKind.Cut, TransitionGroup.Subtle, [new(TransitionDirection.None, "p:cut", "fade crossfade")]),
        new(TransitionKind.RandomBars, TransitionGroup.Subtle, Oriented("p:randomBar", "randomBarWipe horizontal", "randomBarWipe vertical")),
        new(TransitionKind.Circle, TransitionGroup.Subtle, [new(TransitionDirection.None, "p:circle", "ellipseWipe circle")]),
        new(TransitionKind.Diamond, TransitionGroup.Subtle, [new(TransitionDirection.None, "p:diamond", "irisWipe diamond")]),
        new(TransitionKind.Plus, TransitionGroup.Subtle, [new(TransitionDirection.None, "p:plus", "fourBoxWipe cornersOut")]),
        new(TransitionKind.Zoom, TransitionGroup.Subtle,
        [
            new(TransitionDirection.In, "p:zoom dir=in", "irisWipe rectangle reverse"),
            new(TransitionDirection.Out, "p:zoom dir=out", "irisWipe rectangle"),
        ]),
        new(TransitionKind.Cover, TransitionGroup.Subtle, Sliding("p:cover", "slideWipe", reverse: false, diagonal: true)),
        new(TransitionKind.Uncover, TransitionGroup.Subtle, Sliding("p:pull", "slideWipe", reverse: true, diagonal: true)),
        new(TransitionKind.Flash, TransitionGroup.Subtle,
        [
            new(TransitionDirection.None, "p14:flash", "fade fadeOverColor fadeColor=#ffffff"),
            new(TransitionDirection.None, "p14:flash", "fade fadeFromColor"),
        ]),
        new(TransitionKind.Strips, TransitionGroup.Subtle,
        [
            new(TransitionDirection.LeftDown, "p:strips dir=ld", "waterfallWipe horizontalRight"),
            new(TransitionDirection.LeftUp, "p:strips dir=lu", "waterfallWipe horizontalLeft reverse"),
            new(TransitionDirection.RightDown, "p:strips dir=rd", "waterfallWipe horizontalLeft"),
            new(TransitionDirection.RightUp, "p:strips dir=ru", "waterfallWipe horizontalRight reverse"),
            new(TransitionDirection.LeftDown, "p:strips dir=ld", "waterfallWipe verticalLeft"),
            new(TransitionDirection.LeftUp, "p:strips dir=lu", "waterfallWipe verticalLeft reverse"),
            new(TransitionDirection.RightDown, "p:strips dir=rd", "waterfallWipe verticalRight"),
            new(TransitionDirection.RightUp, "p:strips dir=ru", "waterfallWipe verticalRight reverse"),
        ]),
        new(TransitionKind.FallOver, TransitionGroup.Exciting, Preset("fallOver", "miscShapeWipe leftToRight")),
        new(TransitionKind.Drape, TransitionGroup.Exciting, Preset("drape", "barnDoorWipe vertical")),
        new(TransitionKind.Curtains, TransitionGroup.Exciting, Preset("curtains", "barnDoorWipe vertical")),
        new(TransitionKind.Wind, TransitionGroup.Exciting, Preset("wind", "pushWipe fromRight")),
        new(TransitionKind.Prestige, TransitionGroup.Exciting, Preset("prestige", "zoom rotateIn")),
        new(TransitionKind.Fracture, TransitionGroup.Exciting, Preset("fracture", "dissolve")),
        new(TransitionKind.Crush, TransitionGroup.Exciting, Preset("crush", "zoom rotateIn")),
        new(TransitionKind.PeelOff, TransitionGroup.Exciting, Preset("peelOff", "slideWipe fromRight")),
        new(TransitionKind.PageCurlDouble, TransitionGroup.Exciting, Preset("pageCurlDouble", "slideWipe fromRight")),
        new(TransitionKind.PageCurlSingle, TransitionGroup.Exciting, Preset("pageCurlSingle", "slideWipe fromRight")),
        new(TransitionKind.Airplane, TransitionGroup.Exciting, Preset("airplane", "pushWipe fromRight")),
        new(TransitionKind.Origami, TransitionGroup.Exciting, Preset("origami", "miscShapeWipe leftToRight")),
        new(TransitionKind.Dissolve, TransitionGroup.Exciting, [new(TransitionDirection.None, "p:dissolve", "dissolve dissolve")]),
        new(TransitionKind.Checkerboard, TransitionGroup.Exciting, Oriented("p:checker", "checkerBoardWipe across", "checkerBoardWipe down")),
        new(TransitionKind.Blinds, TransitionGroup.Exciting, Oriented("p:blinds", "blindsWipe horizontal", "blindsWipe vertical")),
        new(TransitionKind.Clock, TransitionGroup.Exciting,
        [
            new(TransitionDirection.Clockwise, "p:wheel spokes=1", "pinWheelWipe oneBlade"),
            new(TransitionDirection.CounterClockwise, "p14:wheelReverse spokes=1", "pinWheelWipe oneBlade reverse"),
        ]),
        new(TransitionKind.Wedge, TransitionGroup.Exciting, [new(TransitionDirection.None, "p:wedge", "fanWipe centerTop")]),
        new(TransitionKind.Wheel, TransitionGroup.Exciting, [new(TransitionDirection.None, "p:wheel spokes=4", "pinWheelWipe fourBlade")]),
        new(TransitionKind.Ripple, TransitionGroup.Exciting,
        [
            new(TransitionDirection.Center, "p14:ripple dir=center", "miscShapeWipe horizontal"),
            new(TransitionDirection.LeftUp, "p14:ripple dir=lu", "miscShapeWipe horizontal"),
            new(TransitionDirection.RightUp, "p14:ripple dir=ru", "miscShapeWipe horizontal"),
            new(TransitionDirection.LeftDown, "p14:ripple dir=ld", "miscShapeWipe horizontal"),
            new(TransitionDirection.RightDown, "p14:ripple dir=rd", "miscShapeWipe horizontal"),
        ]),
        new(TransitionKind.Honeycomb, TransitionGroup.Exciting, [new(TransitionDirection.None, "p14:honeycomb", "miscShapeWipe heart")]),
        new(TransitionKind.Glitter, TransitionGroup.Exciting, Sides("p14:glitter", "miscShapeWipe diamond", extra: " pattern=diamond")),
        new(TransitionKind.Vortex, TransitionGroup.Exciting, Sides("p14:vortex", "miscShapeWipe vertical")),
        new(TransitionKind.Shred, TransitionGroup.Exciting,
        [
            new(TransitionDirection.In, "p14:shred pattern=strip dir=in", "dissolve dissolve"),
            new(TransitionDirection.Out, "p14:shred pattern=strip dir=out", "dissolve dissolve reverse"),
        ]),
        new(TransitionKind.Switch, TransitionGroup.Exciting, Lateral("p14:switch", "miscShapeWipe bottomRight")),
        new(TransitionKind.Flip, TransitionGroup.Exciting,
        [
            new(TransitionDirection.Left, "p14:flip dir=l", "miscShapeWipe topToBottom"),
            new(TransitionDirection.Right, "p14:flip dir=r", "miscShapeWipe topToBottom reverse"),
        ]),
        new(TransitionKind.Gallery, TransitionGroup.Exciting, Lateral("p14:gallery", "pushWipe")),
        new(TransitionKind.Cube, TransitionGroup.Exciting, Sides("p14:prism", "miscShapeWipe cornersOut")),
        new(TransitionKind.Doors, TransitionGroup.Exciting, Oriented("p14:doors", "barnDoorWipe horizontal", "barnDoorWipe vertical")),
        new(TransitionKind.Box, TransitionGroup.Exciting, Sides("p14:prism", "miscShapeWipe cornersIn", extra: " isInverted=1")),
        new(TransitionKind.Comb, TransitionGroup.Exciting, Oriented("p:comb", "pushWipe combHorizontal", "pushWipe combVertical")),
        new(TransitionKind.Newsflash, TransitionGroup.Exciting, [new(TransitionDirection.None, "p:newsflash", "zoom rotateIn")]),
        new(TransitionKind.Warp, TransitionGroup.Exciting,
        [
            new(TransitionDirection.In, "p14:warp dir=in", "zoom rotateIn"),
            new(TransitionDirection.Out, "p14:warp dir=out", "zoom rotateOut"),
        ]),
        new(TransitionKind.Random, TransitionGroup.Exciting, [new(TransitionDirection.None, "p:random", "random default")]),
        new(TransitionKind.Pan, TransitionGroup.Dynamic, Sides("p14:pan", "pushWipe")),
        new(TransitionKind.FerrisWheel, TransitionGroup.Dynamic, Lateral("p14:ferris", "clockWipe clockwiseTwelve")),
        new(TransitionKind.Conveyor, TransitionGroup.Dynamic, Lateral("p14:conveyor", "pushWipe")),
        new(TransitionKind.Rotate, TransitionGroup.Dynamic, Sides("p14:prism", "miscShapeWipe cornersOut", extra: " isContent=1")),
        new(TransitionKind.Window, TransitionGroup.Dynamic, Oriented("p14:window", "barnDoorWipe horizontal", "barnDoorWipe vertical")),
        new(TransitionKind.Orbit, TransitionGroup.Dynamic, Sides("p14:prism", "miscShapeWipe cornersIn", extra: " isContent=1 isInverted=1")),
        new(TransitionKind.FlyThrough, TransitionGroup.Dynamic,
        [
            new(TransitionDirection.In, "p14:flythrough dir=in", "zoom rotateIn"),
            new(TransitionDirection.Out, "p14:flythrough dir=out", "zoom rotateOut"),
        ]),
    ];

    public TransitionFamily? Find(TransitionKind kind) => All.FirstOrDefault(family => family.Kind == kind);

    private static TransitionForm[] Sliding(string element, string smil, bool reverse, bool diagonal = false)
    {
        var suffix = reverse ? " reverse" : string.Empty;
        TransitionForm[] sides =
        [
            new(TransitionDirection.Left, $"{element} dir=l", $"{smil} fromRight{suffix}"),
            new(TransitionDirection.Right, $"{element} dir=r", $"{smil} fromLeft{suffix}"),
            new(TransitionDirection.Up, $"{element} dir=u", $"{smil} fromBottom{suffix}"),
            new(TransitionDirection.Down, $"{element} dir=d", $"{smil} fromTop{suffix}"),
        ];
        return diagonal
            ?
            [
                .. sides,
                new(TransitionDirection.LeftUp, $"{element} dir=lu", $"{smil} fromBottomRight{suffix}"),
                new(TransitionDirection.RightUp, $"{element} dir=ru", $"{smil} fromBottomLeft{suffix}"),
                new(TransitionDirection.LeftDown, $"{element} dir=ld", $"{smil} fromTopRight{suffix}"),
                new(TransitionDirection.RightDown, $"{element} dir=rd", $"{smil} fromTopLeft{suffix}"),
            ]
            : sides;
    }

    private static TransitionForm[] Oriented(string element, string horizontal, string vertical) =>
    [
        new(TransitionDirection.Horizontal, $"{element} dir=horz", horizontal),
        new(TransitionDirection.Vertical, $"{element} dir=vert", vertical),
    ];

    private static TransitionForm[] Sides(string element, string smil, string extra = "") =>
    [
        new(TransitionDirection.Left, $"{element} dir=l{extra}", smil.Contains(' ') ? smil : $"{smil} fromRight"),
        new(TransitionDirection.Right, $"{element} dir=r{extra}", smil.Contains(' ') ? $"{smil} reverse" : $"{smil} fromLeft"),
        new(TransitionDirection.Up, $"{element} dir=u{extra}", smil.Contains(' ') ? smil : $"{smil} fromBottom"),
        new(TransitionDirection.Down, $"{element} dir=d{extra}", smil.Contains(' ') ? $"{smil} reverse" : $"{smil} fromTop"),
    ];

    private static TransitionForm[] Lateral(string element, string smil) =>
    [
        new(TransitionDirection.Right, $"{element} dir=r", smil == "pushWipe" ? "pushWipe fromLeft" : smil.Contains(' ') ? smil : $"{smil} vertical"),
        new(TransitionDirection.Left, $"{element} dir=l", smil == "pushWipe" ? "pushWipe fromRight" : smil.Contains(' ') ? $"{smil} reverse" : $"{smil} vertical reverse"),
    ];

    private static TransitionForm[] Preset(string preset, string smil) =>
    [
        new(TransitionDirection.Right, $"p15:prstTrans prst={preset}", Fallback(smil)),
        new(TransitionDirection.Left, $"p15:prstTrans prst={preset} invX=1", $"{Fallback(smil)} reverse"),
    ];

    private static string Fallback(string smil) =>
        smil.Contains(' ') ? smil : $"{smil} {(smil == "dissolve" ? "dissolve" : "vertical")}";
}
