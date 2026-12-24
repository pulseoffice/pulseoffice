using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerShapeMergeCommands(IActiveSheetContext context, ISheetShapeMerging merging, IObjectOrdering ordering, ITextCatalog texts) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Merge("ledger.object.merge.union", ShapeMerge.Union),
        Merge("ledger.object.merge.combine", ShapeMerge.Combine),
        Merge("ledger.object.merge.fragment", ShapeMerge.Fragment),
        Merge("ledger.object.merge.intersect", ShapeMerge.Intersect),
        Merge("ledger.object.merge.subtract", ShapeMerge.Subtract),
    ];

    private CommandDefinition Merge(string id, ShapeMerge operation) =>
        Prototype(id) with
        {
            ContextPaths = ["sheetobject/object"],
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen | DocumentState.ManyObjectsSelected,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => ObjectsEditable && merging.Merges([.. Context.SelectedObjects]),
            Execute = (_, _) =>
            {
                Run(id, operation);
                return Task.CompletedTask;
            },
        };

    private void Run(string id, ShapeMerge operation)
    {
        if (Context.Workbook is not { } workbook || !ObjectsEditable) return;
        var sheet = workbook.Sheets[Context.SheetIndex];
        var selected = Context.SelectedObjects.ToList();
        var first = selected[0];
        var ordered = ordering.Drawn(sheet).Where(selected.Contains).ToList();
        ordered.Remove(first);
        ordered.Insert(0, first);
        var merged = merging.Merge(sheet, ordered, operation, () => Guid.NewGuid().ToString("N"));
        if (merged.Count == 0) return;

        var remaining = ordering.Drawn(sheet).Where(placed => !selected.Contains(placed)).ToList();
        var position = ordering.Drawn(sheet).TakeWhile(placed => !selected.Contains(placed)).Count();
        remaining.InsertRange(Math.Min(position, remaining.Count), merged);
        var previous = sheet.Objects.ToList();
        var next = remaining.Select((placed, index) => placed with { ZOrder = index }).ToList();

        void Apply(IReadOnlyList<PlacedObject> objects)
        {
            sheet.Objects.Clear();
            sheet.Objects.AddRange(objects);
        }

        Apply(next);
        Context.History?.Push(new Document.Commands.DelegateAction(texts[$"command.{id}.title"], redo: () => Apply(next), undo: () => Apply(previous)));
        var ids = merged.Select(placed => placed.Id).ToHashSet(StringComparer.Ordinal);
        Context.SelectObjects(next.Where(placed => ids.Contains(placed.Id)));
        Context.RequestRefresh();
    }
}
