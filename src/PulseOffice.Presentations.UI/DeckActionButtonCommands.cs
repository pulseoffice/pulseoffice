using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Commands;

namespace PulseOffice.Presentations.UI;

public sealed class DeckActionButtonCommands(IActiveDeckContext context, IActionButtonActions actions, PulseOffice.Localization.ITextCatalog texts) : DeckCommandSet(context)
{
    private static readonly Twip Side = Twip.FromCentimeters(1.5);

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        .. actions.Kinds.Select(kind => Prototype(CommandId(kind)) with
        {
            Surface = CommandSurface.Palette,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } slide) Insert(t, slide, kind);
                return Task.CompletedTask;
            },
        }),
    ];

    public IEnumerable<PulseOffice.UI.Controls.Shapes.ShapeTool> ShapeTools() =>
        actions.Kinds.Select(kind => new PulseOffice.UI.Controls.Shapes.ShapeTool(CommandId(kind), $"command.{CommandId(kind)}.title", CommandId(kind), () =>
        {
            if (Context.Target is { } t && t.CurrentSlide() is { } slide) Insert(t, slide, kind);
        }));

    private static string CommandId(ShapeKind kind) => $"deck.insert.shape.{char.ToLowerInvariant(kind.ToString()[0])}{kind.ToString()[1..]}";

    public ObjectElement Insert(DeckTarget target, Slide slide, ShapeKind kind)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(slide);
        var id = Guid.NewGuid().ToString("N");
        var margin = Twip.FromCentimeters(0.8);
        var element = new ObjectElement
        {
            Id = id,
            Bounds = new DocumentRect(
                new Twip(Math.Max(0, target.Deck.Size.Width.Value - Side.Value - margin.Value)),
                new Twip(Math.Max(0, target.Deck.Size.Height.Value - Side.Value - margin.Value)),
                Side, Side),
            ZOrder = slide.Elements.Count,
            Content = new ShapeObject { Id = id, Shape = kind },
        };
        using (target.Actions.History.BeginTransaction(texts["deck.action.insertObject"]))
        {
            target.Actions.InsertObject(slide, element);
            if (actions.ActionOf(kind) is var action and not InteractionKind.None)
                target.Actions.SetInteraction(slide, id, new InteractiveAction { TargetId = id, Kind = action });
        }
        target.Select([element]);
        return element;
    }
}
