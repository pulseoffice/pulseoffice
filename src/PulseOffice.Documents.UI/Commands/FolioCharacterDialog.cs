using PulseOffice.Documents.Styles;
using PulseOffice.Localization;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.TextFormat;

namespace PulseOffice.Documents.UI.Commands;

public sealed record HyperlinkChange(string Target, string? Tip);

public sealed record CharacterChange(CharacterProperties Set, bool ClearHighlight, bool AutomaticColor, bool DefaultLanguage = false)
{
    public HyperlinkChange? Link { get; init; }

    public bool IsEmpty => Set == CharacterProperties.None && !ClearHighlight && !AutomaticColor && !DefaultLanguage && Link is null;

    public TextRun Apply(IDirectFormatting direct, TextRun run)
    {
        var changed = direct.Set(run, Set);
        if (Link is { } link) changed = link.Target.Length == 0 ? changed with { Hyperlink = null, HyperlinkTip = null, HyperlinkFrame = null } : changed with { Hyperlink = link.Target, HyperlinkTip = link.Tip };
        if (ClearHighlight) changed = changed with { Highlight = null };
        if (AutomaticColor) changed = changed with { Color = null, ColorRole = null };
        if (DefaultLanguage) changed = changed with { Language = null };
        return changed;
    }

    public CharacterProperties Apply(CharacterProperties properties)
    {
        var changed = Set.Over(properties);
        if (ClearHighlight) changed = changed with { Highlight = null };
        if (AutomaticColor) changed = changed with { Color = null };
        if (DefaultLanguage) changed = changed with { Language = null };
        return changed;
    }
}

public interface IFolioCharacterTabs
{
    IReadOnlyList<FormTab> Tabs(TextRun current, string sample = "");

    CharacterChange Read(TextRun current, IReadOnlyDictionary<string, object> values);
}

public interface IFolioCharacterDialog
{
    Task<CharacterChange?> AskAsync(TextRun current, string sample, string titleKey, CancellationToken ct);
}

public sealed class FolioCharacterTabs(ICharacterFormatTabs shared) : IFolioCharacterTabs
{
    public IReadOnlyList<FormTab> Tabs(TextRun current, string sample = "") => shared.Tabs(Request(current, sample));

    public CharacterChange Read(TextRun current, IReadOnlyDictionary<string, object> values)
    {
        var before = State(current);
        var after = shared.Read(Request(current, string.Empty), values);
        var changes = new CharacterProperties();
        if (after.Font != before.Font && after.Font.Length > 0) changes = changes with { Font = after.Font };
        if (after.Size != before.Size) changes = changes with { FontSize = after.Size };
        if (after.Bold != before.Bold) changes = changes with { Bold = after.Bold };
        if (after.Italic != before.Italic) changes = changes with { Italic = after.Italic };
        if (!string.Equals(after.Language, before.Language, StringComparison.OrdinalIgnoreCase) && after.Language is not null) changes = changes with { Language = after.Language };
        if (after.Color is { } color && color != before.Color) changes = changes with { Color = color };
        if (after.Highlight is { } highlight && highlight != before.Highlight) changes = changes with { Highlight = highlight };
        if (after.Underline != before.Underline) changes = changes with { Underline = after.Underline == UnderlineKind.Single, DoubleUnderline = after.Underline == UnderlineKind.Double };
        if (after.Case != before.Case) changes = changes with { Case = after.Case };
        if (after.Relief != before.Relief) changes = changes with { Relief = after.Relief };
        if (after.Strikethrough != before.Strikethrough) changes = changes with { Strikethrough = after.Strikethrough };
        if (after.Overline != before.Overline) changes = changes with { Overline = after.Overline };
        if (after.SmallCaps != before.SmallCaps) changes = changes with { SmallCaps = after.SmallCaps };
        if (after.Shadow != before.Shadow) changes = changes with { Shadow = after.Shadow };
        if (after.Outline != before.Outline) changes = changes with { Outline = after.Outline };
        if (after.Hidden != before.Hidden) changes = changes with { Hidden = after.Hidden };
        if (after.Baseline != before.Baseline) changes = changes with { Baseline = after.Baseline };
        if (after.LetterSpacing != before.LetterSpacing) changes = changes with { LetterSpacing = after.LetterSpacing };
        if (after.Scale != before.Scale) changes = changes with { ScaleWidth = after.Scale };
        if (after.Kerning != before.Kerning) changes = changes with { Kerning = after.Kerning };
        return new CharacterChange(changes, after.Highlight is null && current.Highlight is not null, after.Color is null && current.Color is not null,
            after.Language is null && current.Language is not null);
    }

    private CharacterFormatRequest Request(TextRun current, string sample) => new(State(current), CharacterFeatures.All, sample);

    private CharacterFormatState State(TextRun run) => new()
    {
        Font = run.Font ?? string.Empty,
        Size = run.FontSize ?? 12,
        Bold = run.Bold,
        Italic = run.Italic,
        Underline = run.DoubleUnderline ? UnderlineKind.Double : run.Underline ? UnderlineKind.Single : UnderlineKind.None,
        Strikethrough = run.Strikethrough,
        Overline = run.Overline,
        SmallCaps = run.SmallCaps,
        Shadow = run.Shadow,
        Outline = run.Outline,
        Hidden = run.Hidden == true,
        Color = run.Color,
        Highlight = run.Highlight,
        Baseline = run.Baseline,
        LetterSpacing = run.LetterSpacing ?? 0,
        Scale = run.ScaleWidth ?? 100,
        Kerning = run.Kerning ?? true,
        Case = run.Case ?? TextCase.None,
        Relief = run.Relief ?? FontRelief.None,
        Language = run.Language,
    };
}

public sealed class FolioCharacterDialog(IFolioCharacterTabs tabs, ITabbedForms forms, ITextCatalog texts) : IFolioCharacterDialog
{
    private const int SampleLength = 40;

    private readonly ColorFieldValue _colors = new();

    private readonly (string Key, BorderLineStyle Style)[] _borderStyles =
        [("solid", BorderLineStyle.Solid), ("dotted", BorderLineStyle.Dotted), ("dashed", BorderLineStyle.Dashed), ("double", BorderLineStyle.Double)];

    private readonly int[] _rotations = [0, 90, 270];

    private CharacterProperties BorderAndRotation(TextRun current, IReadOnlyDictionary<string, object> values, CharacterProperties set)
    {
        if (!values.ContainsKey("borderStyle")) return set;
        var styleIndex = values.Choice("borderStyle", _borderStyles.Length + 1);
        var chosen = styleIndex == 0
            ? new CharacterBorder(null, values.Number("borderPadding", 0))
            : new CharacterBorder(new BorderLine(values.Number("borderWidth", 0.5), _colors.Argb(values.Text("borderColor")) ?? 0xFF000000) { Style = _borderStyles[styleIndex - 1].Style },
                values.Number("borderPadding", 0));
        var before = current.Border ?? new CharacterBorder(null);
        var sameBorder = chosen.IsVisible == before.IsVisible && (!chosen.IsVisible || chosen == before) && Math.Abs(chosen.Padding - before.Padding) < 0.001;
        if (!sameBorder) set = set with { Border = chosen };
        var rotation = _rotations[values.Choice("rotation", _rotations.Length)];
        if (rotation != (current.Rotation ?? 0)) set = set with { Rotation = rotation };
        return set;
    }

    public async Task<CharacterChange?> AskAsync(TextRun current, string sample, string titleKey, CancellationToken ct)
    {
        FormTab link = new(texts["textFormat.character.tab.hyperlink"], texts["textFormat.character.hyperlink.explanation"],
        [
            new TextField("hyperlink", texts["textFormat.character.hyperlink.target"], current.Hyperlink ?? string.Empty, "https://"),
            new TextField("hyperlinkTip", texts["textFormat.character.hyperlink.tip"], current.HyperlinkTip ?? string.Empty),
        ]);
        var edge = current.Border?.Line;
        FormTab border = new(texts["textFormat.character.tab.border"], texts["textFormat.character.border.explanation"],
        [
            new ChoiceField("borderStyle", texts["textFormat.character.border.style"], [texts["textFormat.character.border.none"], .. _borderStyles.Select(item => texts[$"textFormat.character.border.{item.Key}"])],
                edge is { Width: > 0 } ? Array.FindIndex(_borderStyles, item => item.Style == edge.Style) + 1 : 0),
            new NumberField("borderWidth", texts["textFormat.character.border.width"], edge?.Width ?? 0.5, 0.25, 6, 0.25) { Unit = "pt" },
            new ColorField("borderColor", texts["textFormat.character.border.color"], _colors.Hex(edge?.Color ?? 0xFF000000), AllowNone: false),
            new NumberField("borderPadding", texts["textFormat.character.border.padding"], current.Border?.Padding ?? 0, 0, 31) { Unit = "pt" },
            new ChoiceField("rotation", texts["textFormat.character.rotation"], [.. _rotations.Select(angle => $"{angle}°")], Math.Max(0, Array.IndexOf(_rotations, current.Rotation ?? 0))),
        ]);
        if (await forms.AskAsync(titleKey, [.. tabs.Tabs(current, Trim(sample)), border, link], ct).ConfigureAwait(true) is not { } values) return null;
        var change = tabs.Read(current, values);
        var answers = new FormAnswers(values);
        change = change with { Set = BorderAndRotation(current, values, change.Set) };
        var target = answers.Text("hyperlink").Trim();
        var tip = answers.Text("hyperlinkTip").Trim();
        return target == (current.Hyperlink ?? string.Empty) && tip == (current.HyperlinkTip ?? string.Empty)
            ? change
            : change with { Link = new HyperlinkChange(target, tip.Length == 0 ? null : tip) };
    }

    private string Trim(string sample)
    {
        var line = (sample ?? string.Empty).Split('\n', 2)[0].Trim();
        return line.Length > SampleLength ? line[..SampleLength] : line;
    }
}
