using PulseOffice.Foundation.Loading;

namespace PulseOffice.Text.Spelling;

public sealed class SpellingPreload(ISpellChecker checker, ITextLanguageResolver languages, IAutoSpellSettings settings) : ILanguageResourcesPreload
{
    public void Preload(string? language)
    {
        if (settings.Enabled) checker.HasDictionary(languages.Resolve(language));
    }
}
