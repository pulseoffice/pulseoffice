namespace PulseOffice.Document.Slicers;

public static class SlicerFallbackText
{
    private const int ShownItems = 12;

    public static IEnumerable<string> Lines(DataFilterObject content)
    {
        ArgumentNullException.ThrowIfNull(content);
        yield return content.Caption.Length > 0 ? content.Caption : content.Target.FieldName;
        switch (content)
        {
            case SlicerObject slicer:
                foreach (var item in slicer.Items.Where(item => item.Selected).Take(ShownItems)) yield return item.Label;
                break;
            case TimelineObject { SelectedFirst: { } first, SelectedLast: { } last }:
                yield return FormattableString.Invariant($"{first:yyyy-MM-dd} - {last:yyyy-MM-dd}");
                break;
        }
    }
}
