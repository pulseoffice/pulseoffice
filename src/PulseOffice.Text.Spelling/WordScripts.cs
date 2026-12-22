namespace PulseOffice.Text.Spelling;

public enum WritingScript
{
    Latin,
    Greek,
    Cyrillic,
    Armenian,
    Hebrew,
    Arabic,
    Devanagari,
    Thai,
    Georgian,
    Hangul,
    Han,
    Kana,
    Other,
}

public interface IWordScripts
{
    bool Covers(LanguageTag language, string word);
}

public sealed class WordScripts : IWordScripts
{
    private static readonly Dictionary<string, WritingScript> LanguageScripts = new(StringComparer.Ordinal)
    {
        ["el"] = WritingScript.Greek,
        ["ru"] = WritingScript.Cyrillic, ["uk"] = WritingScript.Cyrillic, ["be"] = WritingScript.Cyrillic, ["bg"] = WritingScript.Cyrillic,
        ["mk"] = WritingScript.Cyrillic, ["sr"] = WritingScript.Cyrillic, ["kk"] = WritingScript.Cyrillic, ["mn"] = WritingScript.Cyrillic,
        ["hy"] = WritingScript.Armenian,
        ["he"] = WritingScript.Hebrew, ["yi"] = WritingScript.Hebrew,
        ["ar"] = WritingScript.Arabic, ["fa"] = WritingScript.Arabic, ["ur"] = WritingScript.Arabic, ["ps"] = WritingScript.Arabic,
        ["hi"] = WritingScript.Devanagari, ["mr"] = WritingScript.Devanagari, ["ne"] = WritingScript.Devanagari,
        ["th"] = WritingScript.Thai,
        ["ka"] = WritingScript.Georgian,
        ["ko"] = WritingScript.Hangul,
        ["zh"] = WritingScript.Han,
        ["ja"] = WritingScript.Kana,
    };

    public bool Covers(LanguageTag language, string word)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(word);
        var expected = LanguageScripts.GetValueOrDefault(language.Language, WritingScript.Latin);
        var letters = word.Where(char.IsLetter).Select(ScriptOf).ToList();
        return letters.Count == 0 || letters.Any(script => script == expected || expected == WritingScript.Kana && script == WritingScript.Han);
    }

    private static WritingScript ScriptOf(char letter) => letter switch
    {
        <= '\u024F' or >= '\u1E00' and <= '\u1EFF' => WritingScript.Latin,
        >= '\u0370' and <= '\u03FF' or >= '\u1F00' and <= '\u1FFF' => WritingScript.Greek,
        >= '\u0400' and <= '\u052F' => WritingScript.Cyrillic,
        >= '\u0530' and <= '\u058F' => WritingScript.Armenian,
        >= '\u0590' and <= '\u05FF' => WritingScript.Hebrew,
        >= '\u0600' and <= '\u06FF' or >= '\u0750' and <= '\u077F' or >= '\u08A0' and <= '\u08FF' or >= '\uFB50' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFF' => WritingScript.Arabic,
        >= '\u0900' and <= '\u097F' => WritingScript.Devanagari,
        >= '\u0E00' and <= '\u0E7F' => WritingScript.Thai,
        >= '\u10A0' and <= '\u10FF' => WritingScript.Georgian,
        >= '\uAC00' and <= '\uD7AF' or >= '\u1100' and <= '\u11FF' => WritingScript.Hangul,
        >= '\u3040' and <= '\u30FF' => WritingScript.Kana,
        >= '\u4E00' and <= '\u9FFF' => WritingScript.Han,
        _ => WritingScript.Other,
    };
}
