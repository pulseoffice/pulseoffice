namespace PulseOffice.UI.Controls.Search;

public sealed record FindOption(string Key, string LabelKey, bool Initial = false);

public sealed record FindSpecialForm(string Option, string Code);

public sealed record FindSpecial(string LabelKey, string Code, bool InQuery = true, bool InReplacement = true, FindSpecialForm? QueryForm = null)
{
    public string QueryCode(IReadOnlySet<string> options) => QueryForm is { } form && options.Contains(form.Option) ? form.Code : Code;

    public string Label(string name, string inserted) => $"{name} ({inserted})";
}

public sealed record FindChoiceValue(string Value, string Label);

public sealed record FindChoice(string Key, string LabelKey, IReadOnlyList<FindChoiceValue> Values, bool ForReplacement = false);

public sealed record FindRequest(string Query, string Replacement, IReadOnlySet<string> Options)
{
    public IReadOnlyDictionary<string, string> Choices { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public bool Has(string option) => Options.Contains(option);

    public string? Choice(string key) => Choices.TryGetValue(key, out var value) && value.Length > 0 ? value : null;
}

public sealed record FoundItem(string Place, string Value, object Key);

public interface IFindReplaceTarget
{
    IReadOnlyList<FindOption> Options { get; }

    string InitialQuery { get; }

    bool IsReadOnly { get; }

    bool SupportsFindNext { get; }

    string? Summarize(FindRequest request);

    string FindNext(FindRequest request);

    string ReplaceAll(FindRequest request);

    bool SupportsReplace => false;

    string Replace(FindRequest request) => FindNext(request);

    IReadOnlyList<FindChoice> Choices => [];

    IReadOnlyList<FindSpecial> Specials => [];

    bool SupportsFindPrevious => false;

    string FindPrevious(FindRequest request) => FindNext(request);

    bool SupportsFindAll => false;

    IReadOnlyList<FoundItem> FindAll(FindRequest request) => [];

    void Reveal(FoundItem item)
    {
    }
}
