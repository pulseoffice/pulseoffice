using PulseOffice.Documents.Editing;

namespace PulseOffice.Documents.Styles;

public interface IDefaultStyleProvision
{
    void Ensure(TextDocument document, EditRecorder recorder, IEnumerable<string> paragraphStyles, IEnumerable<string> characterStyles);
}

public sealed class DefaultStyleProvision(IDefaultStyleSheetFactory factory) : IDefaultStyleProvision
{
    private readonly Lazy<StyleSheet> _defaults = new(factory.Create);

    public void Ensure(TextDocument document, EditRecorder recorder, IEnumerable<string> paragraphStyles, IEnumerable<string> characterStyles)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(recorder);
        Supply(document.Styles.Paragraph, _defaults.Value.Paragraph, recorder, paragraphStyles);
        Supply(document.Styles.Character, _defaults.Value.Character, recorder, characterStyles);
    }

    private void Supply<TStyle>(StyleCollection<TStyle> target, StyleCollection<TStyle> defaults, EditRecorder recorder, IEnumerable<string> names)
        where TStyle : DocumentStyle
    {
        var missing = new List<TStyle>();
        foreach (var name in names.Distinct(StringComparer.Ordinal))
        {
            for (var style = defaults.Find(name); style is not null && !target.Contains(style.Name) && missing.All(added => added.Name != style.Name); style = defaults.Find(style.ParentName))
                missing.Add((TStyle)style.Clone());
        }
        if (missing.Count == 0) return;
        recorder.Touch(target, () => target.All, target.ReplaceAll);
        foreach (var style in missing) target.Add(style);
    }
}
