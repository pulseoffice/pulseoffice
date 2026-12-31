using System.Globalization;
using PulseOffice.Formats;
using PulseOffice.Formats.Interchange;
using PulseOffice.Formats.Interchange.Text.Plain;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI.Dialogs;

public interface ICsvExportDefaults
{
    CsvOptions For(SpreadsheetFormat format);
}

public sealed class CsvExportDefaults(ISpreadsheetLocale locale) : ICsvExportDefaults
{
    public CsvOptions For(SpreadsheetFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        var culture = locale.Culture;
        var separator = format == CsvFormats.Text ? DelimitedFormat.Tab
            : culture.NumberFormat.NumberDecimalSeparator == "," ? DelimitedFormat.Semicolon
            : DelimitedFormat.Comma;
        return CsvOptions.Default with { Delimiter = separator, Culture = culture };
    }
}

public interface ICsvExportPrompt
{
    Task<CsvOptions?> AskAsync(string fileName, CsvOptions initial, CancellationToken ct);
}

public sealed class CsvExportPrompt(IDialogService dialogs, ITextCatalog texts, ICsvChoiceLists choices, ICodePages codePages) : ICsvExportPrompt
{
    private readonly IReadOnlyList<(string Key, char Separator)> _separators =
    [
        ("csvExport.separator.comma", ','),
        ("csvExport.separator.semicolon", ';'),
        ("csvExport.separator.tab", '\t'),
        ("csvExport.separator.space", ' '),
    ];

    public async Task<CsvOptions?> AskAsync(string fileName, CsvOptions initial, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(initial);
        var encodings = choices.EncodingChoices(initial.Encoding);
        var languages = choices.LanguageChoices(initial.Culture);
        var separator = Math.Max(0, _separators.ToList().FindIndex(choice => choice.Separator == initial.Delimiter.Separator));
        var encoding = Math.Max(0, encodings.ToList().FindIndex(choice => choice.CodePage == initial.Encoding.CodePage));
        var language = Math.Max(0, languages.ToList().FindIndex(choice => string.Equals(choice.Culture, initial.Culture.Name, StringComparison.OrdinalIgnoreCase)));

        FormField[] fields =
        [
            new ChoiceField("separator", texts["csvExport.separator"], [.. _separators.Select(choice => texts[choice.Key])], separator),
            new ChoiceField("language", texts["csvExport.language"], [.. languages.Select(choice => choice.Label)], language),
            new ChoiceField("quoting", texts["csvExport.quoting"], [texts["csvExport.quoting.needed"], texts["csvExport.quoting.all"]], initial.Delimiter.AlwaysQuote ? 1 : 0),
            new ChoiceField("encoding", texts["csvImport.encoding"], [.. encodings.Select(choice => choice.Label)], encoding),
            new CheckField("guard", texts["csvExport.guard"], initial.GuardFormulas),
        ];

        var view = new FormPromptView(texts.Format("csvExport.explanation", fileName), fields, texts);
        var answers = await dialogs.ShowAsync<Dictionary<string, object>>(
            view, new DialogOptions { TitleKey = "csvExport.title", PreferredWidth = 520 }, ct).ConfigureAwait(true);
        return answers is null ? null : Chosen(initial, answers, encodings, languages);
    }

    public CsvOptions Chosen(CsvOptions initial, IReadOnlyDictionary<string, object> answers, IReadOnlyList<CsvEncodingChoice> encodings, IReadOnlyList<CsvLanguageChoice> languages)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(answers);
        ArgumentNullException.ThrowIfNull(encodings);
        ArgumentNullException.ThrowIfNull(languages);
        return initial with
        {
            Delimiter = initial.Delimiter with
            {
                Separator = _separators[Index(answers, "separator", _separators.Count)].Separator,
                OtherSeparators = string.Empty,
                AlwaysQuote = Index(answers, "quoting", 2) == 1,
            },
            Culture = new PlainCultures().Of(CultureInfo.GetCultureInfo(languages[Index(answers, "language", languages.Count)].Culture)),
            Encoding = codePages.Get(encodings[Index(answers, "encoding", encodings.Count)].CodePage),
            QuotesTexts = false,
            GuardFormulas = answers.GetValueOrDefault("guard") is true,
        };
    }

    private static int Index(IReadOnlyDictionary<string, object> answers, string key, int count) =>
        answers.TryGetValue(key, out var value) && value is int index && index >= 0 && index < count ? index : 0;
}
