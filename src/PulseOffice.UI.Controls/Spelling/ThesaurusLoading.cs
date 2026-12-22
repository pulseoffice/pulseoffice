using PulseOffice.Localization;
using PulseOffice.Text.Spelling;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Spelling;

public interface IThesaurusLoading
{
    Task<IThesaurus?> LoadAsync(LanguageTag language, CancellationToken ct);
}

public sealed class ThesaurusLoading(IThesaurusProvider thesauri, ISpellDictionaryProvider dictionaries, IStatusBarService status, ITextCatalog texts) : IThesaurusLoading
{
    private static readonly TimeSpan ShowAfter = TimeSpan.FromMilliseconds(200);

    public async Task<IThesaurus?> LoadAsync(LanguageTag language, CancellationToken ct) =>
        await LoadBookAsync(language, ct).ConfigureAwait(true) is { } book ? new StemmingThesaurus(book, dictionaries) : null;

    private async Task<IThesaurus?> LoadBookAsync(LanguageTag language, CancellationToken ct)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var loading = thesauri.ForAsync(language, cancellation.Token);
        if (await Task.WhenAny(loading, Task.Delay(ShowAfter, cancellation.Token)).ConfigureAwait(true) == loading) return await loading.ConfigureAwait(true);
        var activity = status.BeginActivity(texts["thesaurus.loading"], cancellation, texts["dialog.cancel"]);
        try
        {
            return await loading.ConfigureAwait(true);
        }
        finally
        {
            status.EndActivity(activity);
        }
    }
}
