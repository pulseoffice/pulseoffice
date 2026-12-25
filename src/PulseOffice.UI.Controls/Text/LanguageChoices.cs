using System.Globalization;
using PulseOffice.Foundation.Languages;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Text;

public sealed record LanguageChoice(string? Tag, string Title);

public interface ILanguageChoices
{
    IReadOnlyList<LanguageChoice> For(string? current);
}

public sealed class LanguageChoices(ITextCatalog texts, ILanguageNames names, ILanguageTable languages) : ILanguageChoices
{
    public LanguageChoices(ITextCatalog texts, ILanguageNames names) : this(texts, names, LanguageTable.Shared)
    {
    }

    public const string NoLanguage = "zxx";

    private readonly IReadOnlyList<string> _common =
        [.. languages.All.Select(language => language.Region).Union(["en-GB", "de-CH", "ar-SA", "la"], StringComparer.OrdinalIgnoreCase)];

    public IReadOnlyList<LanguageChoice> For(string? current)
    {
        var tags = _common.ToList();
        if (current is { Length: > 0 } && current != NoLanguage && !tags.Contains(current, StringComparer.OrdinalIgnoreCase)) tags.Add(current);
        var named = tags.Select(tag => new LanguageChoice(tag, Title(tag))).OrderBy(choice => choice.Title, StringComparer.CurrentCulture);
        return [new LanguageChoice(null, texts["language.default"]), new LanguageChoice(NoLanguage, texts["language.none"]), .. named];
    }

    private string Title(string tag) =>
        names.Localized(tag) is { Length: > 0 } name ? HeadingCase.Sentence(name) : tag;
}
