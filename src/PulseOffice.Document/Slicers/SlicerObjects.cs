using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Document.Slicers;

public sealed record SlicerTarget
{
    public required string FieldName { get; init; }

    public string Level { get; init; } = string.Empty;

    public IReadOnlyList<string> PivotIds { get; init; } = [];

    public string? TableName { get; init; }

    public bool Equals(SlicerTarget? other) =>
        other is not null && FieldName == other.FieldName && Level == other.Level && TableName == other.TableName && PivotIds.SequenceEqual(other.PivotIds);

    public override int GetHashCode() => HashCode.Combine(FieldName, Level, TableName, PivotIds.Count);
}

public sealed record SlicerItem(string Key, string Label, bool Selected, bool HasData);

public abstract record DataFilterObject : EmbeddedObject
{
    public override EmbeddedObjectKind Kind => EmbeddedObjectKind.Slicer;

    public required SlicerTarget Target { get; init; }

    public string Caption { get; init; } = string.Empty;

    public bool ShowCaption { get; init; } = true;

    public required string StyleName { get; init; }

    public string? ForeignSettings { get; init; }

    public abstract bool IsFiltering { get; }

    public override IReadOnlyCollection<ModuleKind> EditableIn => [ModuleKind.Sheets];
}

public sealed record SlicerObject : DataFilterObject
{
    public const string DefaultStyle = "SlicerStyleLight1";

    public static readonly DocumentSize StandardSize = new(Twip.FromCentimeters(5.08), Twip.FromCentimeters(7.01));

    public static readonly Twip StandardButtonHeight = Twip.FromCentimeters(0.67);

    public int Columns { get; init; } = 1;

    public Twip ButtonHeight { get; init; } = StandardButtonHeight;

    public bool SortDescending { get; init; }

    public bool DimItemsWithoutData { get; init; } = true;

    public bool ItemsWithoutDataLast { get; init; } = true;

    public bool HideItemsWithoutData { get; init; }

    public bool MultiSelect { get; init; }

    public int FirstLine { get; init; }

    public IReadOnlyList<SlicerItem> Items { get; init; } = [];

    public override bool IsFiltering => Items.Any(item => !item.Selected);

    public bool Equals(SlicerObject? other) =>
        other is not null && base.Equals(other) && Columns == other.Columns && ButtonHeight == other.ButtonHeight
        && SortDescending == other.SortDescending && DimItemsWithoutData == other.DimItemsWithoutData
        && ItemsWithoutDataLast == other.ItemsWithoutDataLast && HideItemsWithoutData == other.HideItemsWithoutData
        && MultiSelect == other.MultiSelect && FirstLine == other.FirstLine && Items.SequenceEqual(other.Items);

    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Columns, Items.Count);
}

public enum TimelineLevel { Years, Quarters, Months, Days }

public sealed record TimelineObject : DataFilterObject
{
    public const string DefaultStyle = "TimeSlicerStyleLight1";

    public static readonly DocumentSize StandardSize = new(Twip.FromCentimeters(9.26), Twip.FromCentimeters(3.81));

    public TimelineLevel Level { get; init; } = TimelineLevel.Months;

    public bool ShowSelection { get; init; } = true;

    public bool ShowLevels { get; init; } = true;

    public bool ShowScrollbar { get; init; } = true;

    public DateOnly First { get; init; } = new(2000, 1, 1);

    public DateOnly Last { get; init; } = new(2000, 12, 31);

    public DateOnly? SelectedFirst { get; init; }

    public DateOnly? SelectedLast { get; init; }

    public DateOnly? Scroll { get; init; }

    public override bool IsFiltering => SelectedFirst is not null && SelectedLast is not null;
}
