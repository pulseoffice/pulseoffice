using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Commands;

namespace PulseOffice.Presentations.UI;

public sealed class DeckMergeCommands(IActiveDeckContext context, IShapeMerging merging) : DeckCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Merge("deck.object.merge.union", ShapeMerge.Union),
        Merge("deck.object.merge.combine", ShapeMerge.Combine),
        Merge("deck.object.merge.fragment", ShapeMerge.Fragment),
        Merge("deck.object.merge.intersect", ShapeMerge.Intersect),
        Merge("deck.object.merge.subtract", ShapeMerge.Subtract),
    ];

    private CommandDefinition Merge(string id, ShapeMerge operation) =>
        Prototype(id) with
        {
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Sources() is { Count: >= 2 },
            Execute = (_, _) =>
            {
                Run(id, operation);
                return Task.CompletedTask;
            },
        };

    private IReadOnlyList<ObjectElement>? Sources()
    {
        if (Context.Target is not { } target) return null;
        var selected = target.SelectedMany();
        var placed = selected.OfType<ObjectElement>().Where(element => merging.Merges(element.Content)).ToList();
        return placed.Count == selected.Count ? placed : null;
    }

    private void Run(string id, ShapeMerge operation)
    {
        if (Context.Target is not { } target || target.CurrentSlide() is not { } slide || Sources() is not { Count: >= 2 } sources) return;
        var ordered = sources.OrderBy(element => element.ZOrder).ToList();
        var first = target.SelectedMany().OfType<ObjectElement>().First();
        ordered.Remove(first);
        ordered.Insert(0, first);
        var merged = merging.Merge(operation,
            [.. ordered.Select(element => new MergeSource(element.Content, element.Bounds.Left.Value, element.Bounds.Top.Value, element.Bounds.Width.Value, element.Bounds.Height.Value)
            {
                RotationDegrees = element.RotationDegrees,
            })],
            target.Deck.NextId);
        if (merged.Count == 0) return;
        var z = sources.Min(element => element.ZOrder);
        IReadOnlyList<SlideElement> added = [.. merged.Select((piece, index) => new ObjectElement
        {
            Id = piece.Shape.Id,
            Bounds = new DocumentRect(Twip(piece.X), Twip(piece.Y), Twip(piece.Width), Twip(piece.Height)),
            ZOrder = z + index,
            Content = piece.Shape,
        })];
        target.Actions.ReplaceElementsWith(slide, [.. sources.Select(element => element.Id)], added, $"command.{id}.title");
        target.Select(added);
    }

    private Twip Twip(double value) => new((int)Math.Round(value));
}
