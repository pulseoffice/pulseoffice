using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Presentations;

public interface IActionButtonActions
{
    IReadOnlyList<ShapeKind> Kinds { get; }

    InteractionKind ActionOf(ShapeKind kind);
}

public sealed class ActionButtonActions : IActionButtonActions
{
    private readonly IReadOnlyDictionary<ShapeKind, InteractionKind> _actions = new Dictionary<ShapeKind, InteractionKind>
    {
        [ShapeKind.ActionButtonBackPrevious] = InteractionKind.PreviousSlide,
        [ShapeKind.ActionButtonForwardNext] = InteractionKind.NextSlide,
        [ShapeKind.ActionButtonBeginning] = InteractionKind.FirstSlide,
        [ShapeKind.ActionButtonEnd] = InteractionKind.LastSlide,
        [ShapeKind.ActionButtonHome] = InteractionKind.FirstSlide,
        [ShapeKind.ActionButtonReturn] = InteractionKind.PreviousSlide,
        [ShapeKind.ActionButtonBlank] = InteractionKind.None,
    };

    public IReadOnlyList<ShapeKind> Kinds => ShapeFamilies.ActionButtons;

    public InteractionKind ActionOf(ShapeKind kind) => _actions.GetValueOrDefault(kind);
}
