namespace PulseOffice.Sheets.Pivot;

public interface IPivotLevels
{
    PivotDefinition? Group(PivotDefinition definition, PivotField field, IReadOnlyList<string> keys, string groupPrefix);

    PivotDefinition? Ungroup(PivotDefinition definition, PivotField field, IReadOnlyList<string> keys);

    PivotDefinition? GroupDates(PivotDefinition definition, PivotField field, IReadOnlyCollection<DateGrouping> levels, Func<DateGrouping, string> nameOf);

    PivotDefinition? ShowDetail(PivotDefinition definition, PivotField field, IReadOnlyCollection<string> keys, bool shown);
}

public sealed class PivotLevels : IPivotLevels
{
    public PivotDefinition? Group(PivotDefinition definition, PivotField field, IReadOnlyList<string> keys, string groupPrefix)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0 || field.DateGrouping != DateGrouping.None || field.NumericGroupInterval is not null) return null;

        var members = keys.SelectMany(key => MembersOf(field, key)).Distinct(StringComparer.Ordinal).ToList();
        var chain = Chain(definition, field);
        var position = chain.IndexOf(field);
        var singles = keys.All(key => GroupNamed(field, key) is null);
        var target = field.ManualGroups.Count > 0 && singles ? field : chain.Take(position).LastOrDefault(outer => outer.ManualGroups.Count > 0);
        var taken = chain.SelectMany(level => level.ManualGroups).Select(group => group.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var index = 1;
        while (taken.Contains(groupPrefix + index)) index++;
        var added = new PivotItemGroup(groupPrefix + index, members);

        if (target is null)
        {
            var outer = new PivotField
            {
                SourceName = field.SourceName,
                SourceColumnIndex = field.SourceColumnIndex,
                Area = field.Area,
                AreaOrder = field.AreaOrder,
                DisplayName = LevelName(definition, field),
                ShowSubtotals = field.ShowSubtotals,
                ManualGroups = [added],
            };
            return definition with
            {
                Fields = [.. definition.Fields.SelectMany(known => ReferenceEquals(known, field)
                    ? new[] { outer, known with { AreaOrder = known.AreaOrder + 1 } }
                    : [known.Area == field.Area && known.AreaOrder >= field.AreaOrder ? known with { AreaOrder = known.AreaOrder + 1 } : known])],
            };
        }

        var coarser = chain.Take(chain.IndexOf(target)).ToHashSet(ReferenceEqualityComparer.Instance);
        return definition with
        {
            Fields = [.. definition.Fields.Select(known =>
                ReferenceEquals(known, target) ? known with { ManualGroups = [.. Without(known.ManualGroups, members), added] }
                : coarser.Contains(known) ? Gathered(known, members)
                : known)],
        };
    }

    public PivotDefinition? Ungroup(PivotDefinition definition, PivotField field, IReadOnlyList<string> keys)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(keys);

        if (field.DateGrouping != DateGrouping.None) return Regrouped(definition, field, [field with { DateGrouping = DateGrouping.None, DatePartOnly = false, DisplayName = null, ExcludedValues = [], CollapsedItems = [] }]);

        var kept = field.ManualGroups.Where(group => !keys.Contains(PivotValues.TextKeyOf(group.Name), StringComparer.Ordinal)).ToList();
        if (kept.Count == field.ManualGroups.Count) return null;
        if (kept.Count > 0) return Replace(definition, field, [field with { ManualGroups = kept }]);

        var alone = Chain(definition, field).Count == 1;
        return Replace(definition, field, alone
            ? [field with { ManualGroups = [], DisplayName = null, ExcludedValues = [], CollapsedItems = [] }]
            : []);
    }

    public PivotDefinition? GroupDates(PivotDefinition definition, PivotField field, IReadOnlyCollection<DateGrouping> levels, Func<DateGrouping, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(nameOf);
        if (field.ManualGroups.Count > 0 || field.NumericGroupInterval is not null) return null;

        var wanted = levels.Where(level => level != DateGrouping.None).Distinct().OrderDescending().ToList();
        if (wanted.Count == 0) return Ungroup(definition, field, []);

        var known = Chain(definition, field).Where(level => level.DateGrouping != DateGrouping.None).ToDictionary(level => level.DateGrouping);
        return Regrouped(definition, field, [.. wanted.Select((level, at) => known.TryGetValue(level, out var present)
            ? present with { DatePartOnly = true }
            : field with
            {
                DateGrouping = level,
                DatePartOnly = true,
                DisplayName = at == wanted.Count - 1 ? null : nameOf(level),
                ExcludedValues = [],
                CollapsedItems = [],
                TopFilter = null,
                LabelFilter = null,
                ValueFilter = null,
            })]);
    }

    public PivotDefinition? ShowDetail(PivotDefinition definition, PivotField field, IReadOnlyCollection<string> keys, bool shown)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(keys);
        var collapsed = shown
            ? field.CollapsedItems.Except(keys, StringComparer.Ordinal).ToList()
            : field.CollapsedItems.Union(keys, StringComparer.Ordinal).ToList();
        return collapsed.Count == field.CollapsedItems.Count
            ? null
            : Replace(definition, field, [field with { CollapsedItems = collapsed }]);
    }

    private PivotDefinition Regrouped(PivotDefinition definition, PivotField field, IReadOnlyList<PivotField> replacement)
    {
        var levels = Chain(definition, field).Where(level => level.DateGrouping != DateGrouping.None || ReferenceEquals(level, field)).ToHashSet(ReferenceEqualityComparer.Instance);
        var first = definition.Fields.Where(levels.Contains).OrderBy(level => level.AreaOrder).First();
        return Replace(definition with { Fields = [.. definition.Fields.Where(known => ReferenceEquals(known, first) || !levels.Contains(known))] }, first, replacement);
    }

    private PivotDefinition Replace(PivotDefinition definition, PivotField field, IReadOnlyList<PivotField> replacement)
    {
        var ordered = definition.In(field.Area)
            .SelectMany(known => ReferenceEquals(known, field) ? replacement.Select(added => added with { Area = field.Area }) : [known])
            .Select((known, order) => known.AreaOrder == order ? known : known with { AreaOrder = order })
            .ToList();
        var at = definition.Fields.TakeWhile(known => known.Area != field.Area).Count();
        var others = definition.Fields.Where(known => known.Area != field.Area).ToList();
        others.InsertRange(at, ordered);
        return definition with { Fields = others };
    }

    private List<PivotField> Chain(PivotDefinition definition, PivotField field) =>
        [.. definition.In(field.Area).Where(known => !known.IsCalculated && known.SourceColumnIndex == field.SourceColumnIndex)];

    private IReadOnlyList<string> MembersOf(PivotField field, string key) => GroupNamed(field, key)?.Items ?? [key];

    private PivotItemGroup? GroupNamed(PivotField field, string key) =>
        field.ManualGroups.FirstOrDefault(group => string.Equals(PivotValues.TextKeyOf(group.Name), key, StringComparison.Ordinal));

    private List<PivotItemGroup> Without(IReadOnlyList<PivotItemGroup> groups, List<string> members) =>
        [.. groups.Select(group => new PivotItemGroup(group.Name, [.. group.Items.Except(members, StringComparer.Ordinal)])).Where(group => group.Items.Count > 0)];

    private PivotField Gathered(PivotField level, List<string> members)
    {
        var home = level.ManualGroups.FirstOrDefault(group => group.Items.Contains(members[0], StringComparer.Ordinal))?.Name;
        var kept = Without(level.ManualGroups, members);
        if (home is null) return level with { ManualGroups = kept };
        var at = kept.FindIndex(group => group.Name == home);
        if (at < 0) kept.Add(new PivotItemGroup(home, members));
        else kept[at] = new PivotItemGroup(home, [.. kept[at].Items, .. members]);
        return level with { ManualGroups = kept };
    }

    private string LevelName(PivotDefinition definition, PivotField field)
    {
        var taken = definition.Fields.Select(known => known.Label).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var number = 2;
        while (taken.Contains(field.SourceName + number)) number++;
        return field.SourceName + number;
    }
}
